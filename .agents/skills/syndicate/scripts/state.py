#!/usr/bin/env python3
"""Local, transactional state and cleanup manifest for Syndicate."""

from __future__ import annotations

import argparse
import json
import math
import os
import re
import shutil
import sqlite3
import subprocess
import sys
import time
import uuid
from pathlib import Path
from typing import Any


STATE_DIR = Path(".agent-local/syndicate")
DB_NAME = "state.sqlite3"
SCHEMA_VERSION = 1
RUN_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]{0,99}$")
TASK_ID = RUN_ID
SCRATCH_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]{0,79}$")
ROLES = {"supervisor", "orchestrator", "explorer", "executor", "advanced_executor", "reviewer", "external_researcher", "verifier"}
PROVIDERS = {"codex", "claude", "antigravity", "gemini", "other", "unknown"}
EFFORTS = {"low", "medium", "high", "max", "xhigh", "minimal", "unknown"}
RUN_STATUSES = {"active", "paused", "completed"}
TASK_STATUSES = {"planned", "ready", "in_progress", "review", "verified", "partial", "blocked", "failed", "cancelled"}
EVENT_TYPES = {
    "assignment_started", "assignment_completed", "assignment_failed", "assignment_retried",
    "execution_observed", "provider_switched", "quota_observed", "review_completed", "verification_completed",
    "run_paused", "run_resumed", "run_completed", "cleanup_completed", "note",
}
METRIC_KEYS = {
    "duration_ms", "input_tokens", "output_tokens", "cached_input_tokens", "reasoning_tokens",
    "quota_session_before_pct", "quota_session_after_pct", "quota_week_before_pct", "quota_week_after_pct",
    "quota_month_before_pct", "quota_month_after_pct", "quota_month_reset_seconds",
    "quota_session_reset_seconds", "quota_week_reset_seconds", "review_findings", "confirmed_findings",
    "rejected_findings", "checks_passed", "checks_failed", "retry_number", "context_chars",
}
METRIC_AGGREGATES = {"duration_ms", "input_tokens", "output_tokens", "cached_input_tokens", "reasoning_tokens",
                     "review_findings", "confirmed_findings", "rejected_findings", "checks_passed", "checks_failed"}


class StateError(Exception):
    pass


def now() -> float:
    return time.time()


def validate_id(value: str, pattern: re.Pattern[str], label: str) -> str:
    if not pattern.fullmatch(value):
        raise StateError(f"Invalid {label}. Use 1–100 ASCII letters, digits, dot, underscore or hyphen, starting with a letter or digit.")
    return value


def project_root(value: str) -> Path:
    path = Path(value).expanduser().resolve()
    if not path.is_dir():
        raise StateError(f"Project root is not a directory: {path}")
    return path


def database_path(root: Path) -> Path:
    return root / STATE_DIR / DB_NAME


def is_link_or_reparse(path: Path) -> bool:
    import stat
    try:
        value = path.lstat()
    except FileNotFoundError:
        return False
    return path.is_symlink() or bool(getattr(value, "st_file_attributes", 0) & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400))


def ensure_private_state_dir(root: Path) -> Path:
    return ensure_private_dir(root, (".agent-local", "syndicate"))


def ensure_private_dir(root: Path, parts: tuple[str, ...]) -> Path:
    current = root
    for part in parts:
        current = current / part
        if is_link_or_reparse(current):
            raise StateError(f"State path cannot contain a symbolic link or junction: {current}")
        current.mkdir(exist_ok=True)
    return current


def connect(root: Path) -> sqlite3.Connection:
    state_dir = ensure_private_state_dir(root)
    path = state_dir / DB_NAME
    if is_link_or_reparse(path):
        raise StateError(f"State database cannot be a symbolic link or junction: {path}")
    db = sqlite3.connect(path, timeout=30, isolation_level="IMMEDIATE")
    db.row_factory = sqlite3.Row
    db.execute("PRAGMA foreign_keys = ON")
    db.execute("PRAGMA busy_timeout = 30000")
    db.execute("PRAGMA journal_mode = WAL")
    db.execute("PRAGMA synchronous = FULL")
    db.execute("""
        CREATE TABLE IF NOT EXISTS runs (
            run_id TEXT PRIMARY KEY,
            status TEXT NOT NULL CHECK (status IN ('active','paused','completed')),
            summary TEXT NOT NULL DEFAULT '',
            verified_summary TEXT NOT NULL DEFAULT '',
            next_action TEXT NOT NULL DEFAULT '',
            created_at REAL NOT NULL,
            updated_at REAL NOT NULL,
            completed_at REAL
        )
    """)
    db.execute("""
        CREATE TABLE IF NOT EXISTS tasks (
            run_id TEXT NOT NULL REFERENCES runs(run_id) ON DELETE CASCADE,
            task_id TEXT NOT NULL,
            parent_task_id TEXT,
            summary TEXT NOT NULL DEFAULT '',
            status TEXT NOT NULL CHECK (status IN ('planned','ready','in_progress','review','verified','partial','blocked','failed','cancelled')),
            role TEXT NOT NULL DEFAULT '',
            provider TEXT NOT NULL DEFAULT '',
            model TEXT NOT NULL DEFAULT '',
            effort TEXT NOT NULL DEFAULT '',
            owner TEXT NOT NULL DEFAULT '',
            verified INTEGER NOT NULL DEFAULT 0 CHECK (verified IN (0,1)),
            created_at REAL NOT NULL,
            updated_at REAL NOT NULL,
            PRIMARY KEY (run_id, task_id)
        )
    """)
    db.execute("""
        CREATE TABLE IF NOT EXISTS events (
            event_id INTEGER PRIMARY KEY AUTOINCREMENT,
            run_id TEXT NOT NULL REFERENCES runs(run_id) ON DELETE CASCADE,
            task_id TEXT,
            occurred_at REAL NOT NULL,
            actor_role TEXT NOT NULL,
            event_type TEXT NOT NULL,
            task_category TEXT NOT NULL DEFAULT '',
            complexity TEXT NOT NULL DEFAULT '',
            role TEXT NOT NULL DEFAULT '',
            provider TEXT NOT NULL DEFAULT '',
            model TEXT NOT NULL DEFAULT '',
            effort TEXT NOT NULL DEFAULT '',
            outcome TEXT NOT NULL DEFAULT '',
            metrics_json TEXT NOT NULL DEFAULT '{}'
        )
    """)
    db.execute("""
        CREATE TABLE IF NOT EXISTS scratch (
            run_id TEXT NOT NULL REFERENCES runs(run_id) ON DELETE CASCADE,
            scratch_id TEXT NOT NULL,
            relative_path TEXT NOT NULL UNIQUE,
            created_at REAL NOT NULL,
            PRIMARY KEY (run_id, scratch_id)
        )
    """)
    db.execute("""
        CREATE TABLE IF NOT EXISTS worktrees (
            worktree_id TEXT PRIMARY KEY,
            run_id TEXT NOT NULL REFERENCES runs(run_id) ON DELETE CASCADE,
            path TEXT NOT NULL UNIQUE,
            branch TEXT NOT NULL,
            target_ref TEXT NOT NULL,
            created_by_syndicate INTEGER NOT NULL CHECK (created_by_syndicate = 1),
            creation_receipt TEXT NOT NULL,
            registered_at REAL NOT NULL
        )
    """)
    db.execute("CREATE INDEX IF NOT EXISTS events_by_run_time ON events(run_id, occurred_at)")
    db.execute("CREATE INDEX IF NOT EXISTS tasks_by_run_status ON tasks(run_id, status)")
    version = db.execute("PRAGMA user_version").fetchone()[0]
    if version not in (0, SCHEMA_VERSION):
        db.close()
        raise StateError(f"State database schema {version} is not supported by this version (expected {SCHEMA_VERSION}).")
    db.execute(f"PRAGMA user_version = {SCHEMA_VERSION}")
    db.commit()
    return db


def assert_run(db: sqlite3.Connection, run_id: str) -> sqlite3.Row:
    row = db.execute("SELECT * FROM runs WHERE run_id = ?", (run_id,)).fetchone()
    if row is None:
        raise StateError(f"Unknown run {run_id!r}")
    return row


def event(db: sqlite3.Connection, run_id: str, event_type: str, *, task_id: str | None = None,
          actor_role: str = "orchestrator", task_category: str = "", complexity: str = "",
          role: str = "", provider: str = "", model: str = "", effort: str = "",
          outcome: str = "", metrics: dict[str, int | float] | None = None,
          occurred_at: float | None = None) -> None:
    if event_type not in EVENT_TYPES:
        raise StateError(f"Unsupported event type {event_type!r}")
    if event_type == "execution_observed" and (
        not task_id or not model or outcome not in {"client", "provider", "runtime"}
    ):
        raise StateError("Execution evidence requires a task, model and client/provider/runtime source")
    if actor_role not in ROLES:
        raise StateError(f"Unsupported actor role {actor_role!r}")
    if role and role not in ROLES:
        raise StateError(f"Unsupported task role {role!r}")
    if provider and provider not in PROVIDERS:
        raise StateError(f"Unsupported provider {provider!r}")
    if effort and effort not in EFFORTS:
        raise StateError(f"Unsupported effort {effort!r}")
    if len(model) > 160 or len(outcome) > 300 or len(task_category) > 100 or len(complexity) > 40:
        raise StateError("Event labels are too long")
    metrics = metrics or {}
    if set(metrics) - METRIC_KEYS:
        raise StateError(f"Unsupported metric fields: {sorted(set(metrics) - METRIC_KEYS)}")
    for key, value in metrics.items():
        if isinstance(value, bool) or not isinstance(value, (int, float)):
            raise StateError(f"Metric {key!r} must be numeric")
        if isinstance(value, float) and not math.isfinite(value):
            raise StateError(f"Metric {key!r} must be finite")
        if value < 0 and not key.endswith("_pct"):
            raise StateError(f"Metric {key!r} cannot be negative")
        if key.endswith("_pct") and not 0 <= value <= 100:
            raise StateError(f"Metric {key!r} must be between 0 and 100")
    if task_id:
        validate_id(task_id, TASK_ID, "task ID")
        task = db.execute("SELECT role,provider,model,effort FROM tasks WHERE run_id=? AND task_id=?", (run_id, task_id)).fetchone()
        if task is None:
            raise StateError(f"Unknown task {task_id!r} in run {run_id!r}")
        role = role or task["role"]
        if event_type != "execution_observed":
            provider = provider or task["provider"]
            model = model or task["model"]
            effort = effort or task["effort"]
    db.execute("""INSERT INTO events(run_id,task_id,occurred_at,actor_role,event_type,task_category,complexity,role,provider,model,effort,outcome,metrics_json)
                  VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?)""",
               (run_id, task_id, occurred_at or now(), actor_role, event_type, task_category, complexity,
                role, provider, model, effort, outcome, json.dumps(metrics, sort_keys=True, separators=(",", ":"))))
    db.execute("UPDATE runs SET updated_at=? WHERE run_id=?", (now(), run_id))


def rows_dict(rows: list[sqlite3.Row]) -> list[dict[str, Any]]:
    return [dict(row) for row in rows]


def run_start(root: Path, run_id: str, summary: str) -> dict[str, Any]:
    validate_id(run_id, RUN_ID, "run ID")
    if len(summary) > 2000:
        raise StateError("Run summary exceeds 2000 characters")
    db = connect(root)
    try:
        db.execute("BEGIN IMMEDIATE")
        stamp = now()
        db.execute("INSERT INTO runs(run_id,status,summary,created_at,updated_at) VALUES(?, 'active', ?, ?, ?)",
                   (run_id, summary.strip(), stamp, stamp))
        event(db, run_id, "note", actor_role="supervisor", outcome="run started")
        db.commit()
        return {"run_id": run_id, "status": "active", "database": str(database_path(root))}
    finally:
        db.close()


def task_set(root: Path, run_id: str, task_id: str, status: str, args: argparse.Namespace) -> dict[str, Any]:
    validate_id(run_id, RUN_ID, "run ID")
    validate_id(task_id, TASK_ID, "task ID")
    if status not in TASK_STATUSES:
        raise StateError(f"Unsupported task status {status!r}")
    for key, value, allowed in (("role", args.role, ROLES), ("provider", args.provider, PROVIDERS), ("effort", args.effort, EFFORTS)):
        if value and value not in allowed:
            raise StateError(f"Unsupported {key} {value!r}")
    if len(args.summary) > 2000 or len(args.owner) > 160 or len(args.model) > 160:
        raise StateError("Task metadata is too long")
    db = connect(root)
    try:
        db.execute("BEGIN IMMEDIATE")
        run = assert_run(db, run_id)
        if run["status"] == "completed":
            raise StateError("Cannot change tasks in a completed run")
        if args.parent_task_id:
            validate_id(args.parent_task_id, TASK_ID, "parent task ID")
            if db.execute("SELECT 1 FROM tasks WHERE run_id=? AND task_id=?", (run_id, args.parent_task_id)).fetchone() is None:
                raise StateError("Parent task must be a different existing task in this run")
            cursor = args.parent_task_id
            while cursor:
                if cursor == task_id:
                    raise StateError("Parent assignment would create a task cycle")
                ancestor = db.execute("SELECT parent_task_id FROM tasks WHERE run_id=? AND task_id=?", (run_id, cursor)).fetchone()
                cursor = ancestor["parent_task_id"] if ancestor else None
        before = db.execute("SELECT * FROM tasks WHERE run_id=? AND task_id=?", (run_id, task_id)).fetchone()
        stamp = now()
        verified = status == "verified"
        if before:
            db.execute("""UPDATE tasks SET parent_task_id=COALESCE(?,parent_task_id), summary=COALESCE(NULLIF(?,''),summary),
                          status=?, role=COALESCE(NULLIF(?,''),role), provider=COALESCE(NULLIF(?,''),provider),
                        model=COALESCE(NULLIF(?,''),model), effort=COALESCE(NULLIF(?,''),effort),
                        owner=COALESCE(NULLIF(?,''),owner), verified=?, updated_at=? WHERE run_id=? AND task_id=?""",
                       (args.parent_task_id or before["parent_task_id"], args.summary.strip(), status, args.role, args.provider, args.model,
                        args.effort, args.owner, int(verified), stamp if status != before["status"] else before["updated_at"], run_id, task_id))
        else:
            db.execute("""INSERT INTO tasks(run_id,task_id,parent_task_id,summary,status,role,provider,model,effort,owner,verified,created_at,updated_at)
                          VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?)""",
                       (run_id, task_id, args.parent_task_id, args.summary.strip(), status, args.role, args.provider,
                        args.model, args.effort, args.owner, int(verified), stamp, stamp))
        current = db.execute("SELECT * FROM tasks WHERE run_id=? AND task_id=?", (run_id, task_id)).fetchone()
        if verified:
            event_type = "verification_completed" if before and before["status"] == "review" else "assignment_completed"
        elif status in {"failed", "blocked"}:
            event_type = "assignment_failed"
        elif status == "review":
            event_type = "assignment_completed"
        elif status == "in_progress" and before and before["status"] in {"failed", "blocked", "partial"}:
            event_type = "assignment_retried"
        elif status == "in_progress" and (before is None or before["status"] != "in_progress"):
            event_type = "assignment_started"
        else:
            event_type = "note"
        metrics = {}
        if before and before["status"] == "in_progress" and status in {"review", "verified", "failed", "blocked", "partial"}:
            started_at = db.execute("SELECT MAX(occurred_at) FROM events WHERE run_id=? AND task_id=? AND event_type IN ('assignment_started','assignment_retried')", (run_id, task_id)).fetchone()[0]
            if started_at is not None:
                metrics["duration_ms"] = max(0, round((stamp - started_at) * 1000))
        event(db, run_id, event_type, task_id=task_id, actor_role=args.actor_role, role=current["role"],
              provider=current["provider"], model=current["model"], effort=current["effort"], outcome=status, metrics=metrics)
        result = dict(current)
        db.commit()
        return result
    finally:
        db.close()


def add_event(root: Path, run_id: str, args: argparse.Namespace) -> dict[str, Any]:
    validate_id(run_id, RUN_ID, "run ID")
    metrics = json.loads(args.metrics)
    if not isinstance(metrics, dict):
        raise StateError("--metrics must be a JSON object")
    db = connect(root)
    try:
        db.execute("BEGIN IMMEDIATE")
        assert_run(db, run_id)
        event(db, run_id, args.type, task_id=args.task_id, actor_role=args.actor_role,
              task_category=args.task_category, complexity=args.complexity, role=args.role,
              provider=args.provider, model=args.model, effort=args.effort,
              outcome=args.outcome, metrics=metrics, occurred_at=args.at)
        event_id = db.execute("SELECT last_insert_rowid()").fetchone()[0]
        db.commit()
        return {"event_id": event_id, "run_id": run_id, "type": args.type}
    finally:
        db.close()


def snapshot(root: Path, run_id: str) -> dict[str, Any]:
    db = connect(root)
    try:
        run = assert_run(db, run_id)
        return {"run": dict(run),
                "tasks": rows_dict(db.execute("SELECT task_id,parent_task_id,summary,status,role,provider,model,effort,owner,verified,updated_at FROM tasks WHERE run_id=? ORDER BY created_at,task_id", (run_id,)).fetchall()),
                "recent_events": rows_dict(db.execute("SELECT event_id,task_id,occurred_at,actor_role,event_type,role,provider,model,effort,outcome,metrics_json FROM events WHERE run_id=? ORDER BY event_id DESC LIMIT 25", (run_id,)).fetchall()),
                "scratch": rows_dict(db.execute("SELECT scratch_id,relative_path,created_at FROM scratch WHERE run_id=? ORDER BY scratch_id", (run_id,)).fetchall()),
                "worktrees": rows_dict(db.execute("SELECT worktree_id,path,branch,target_ref,registered_at FROM worktrees WHERE run_id=? ORDER BY worktree_id", (run_id,)).fetchall()),
                "next_action": run["next_action"]}
    finally:
        db.close()


def stats(root: Path, run_id: str | None) -> dict[str, Any]:
    db = connect(root)
    try:
        if run_id:
            assert_run(db, run_id)
        where, values = ("WHERE run_id=?", (run_id,)) if run_id else ("", ())
        rows = db.execute(f"SELECT event_type,role,provider,model,effort,metrics_json FROM events {where}", values).fetchall()
        keys = sorted(METRIC_AGGREGATES | {"run_elapsed_ms"})
        aggregate = {"events": len(rows), "by_event": {}, "by_provider": {}, "by_model": {},
                     "by_effort": {}, "by_role": {}, "observed_models": {}, "observed_providers": {}, "observed_efforts": {},
                     "metrics": dict.fromkeys(keys), "samples": dict.fromkeys(keys, 0)}
        for row in rows:
            observed = row["event_type"] == "execution_observed"
            for field in ("event_type", "role", "provider", "model", "effort"):
                if observed and field in ("provider", "model", "effort"):
                    group = aggregate["observed_" + field + "s"]
                else:
                    group = aggregate["by_event" if field == "event_type" else "by_" + field]
                key = row[field] or "unspecified"
                group[key] = group.get(key, 0) + 1
            for key, value in json.loads(row["metrics_json"]).items():
                if key not in METRIC_AGGREGATES:
                    continue
                if key == "duration_ms" and row["event_type"] == "run_completed":
                    key = "run_elapsed_ms"
                aggregate["metrics"][key] = (aggregate["metrics"][key] or 0) + value
                aggregate["samples"][key] += 1
        aggregate["runs"] = [dict(row) for row in db.execute(f"SELECT run_id,status,created_at,updated_at,completed_at FROM runs {where} ORDER BY created_at", values).fetchall()]
        return aggregate
    finally:
        db.close()


def run_status(root: Path, run_id: str, status: str, next_action: str = "") -> dict[str, Any]:
    validate_id(run_id, RUN_ID, "run ID")
    if status not in {"active", "paused"}:
        raise StateError("Status must be active or paused")
    if len(next_action) > 2000:
        raise StateError("Next action exceeds 2000 characters")
    db = connect(root)
    try:
        db.execute("BEGIN IMMEDIATE")
        run = assert_run(db, run_id)
        if run["status"] == "completed":
            raise StateError("A completed run cannot be resumed or paused")
        db.execute("UPDATE runs SET status=?, next_action=?, updated_at=? WHERE run_id=?", (status, next_action.strip(), now(), run_id))
        event(db, run_id, "run_paused" if status == "paused" else "run_resumed", actor_role="supervisor", outcome=status)
        db.commit()
        return {"run_id": run_id, "status": status, "next_action": next_action.strip()}
    finally:
        db.close()


def run_complete(root: Path, run_id: str, result: str, next_action: str = "") -> dict[str, Any]:
    validate_id(run_id, RUN_ID, "run ID")
    result = result.strip()
    if not result:
        raise StateError("Verified results must not be empty")
    if len(result) > 100_000:
        raise StateError("Verified results exceed 100000 characters")
    db = connect(root)
    try:
        db.execute("BEGIN IMMEDIATE")
        run = assert_run(db, run_id)
        if run["status"] == "completed":
            raise StateError("Run is already completed")
        incomplete = db.execute("SELECT task_id,status FROM tasks WHERE run_id=? AND status NOT IN ('verified','cancelled')", (run_id,)).fetchall()
        if incomplete:
            raise StateError("Cannot complete while tasks remain unverified: " + ", ".join(f"{row['task_id']}={row['status']}" for row in incomplete))
        stamp = now()
        db.execute("UPDATE runs SET status='completed',verified_summary=?,next_action=?,updated_at=?,completed_at=? WHERE run_id=?",
                   (result, next_action.strip(), stamp, stamp, run_id))
        event(db, run_id, "run_completed", actor_role="supervisor", outcome="verified results saved")
        started = db.execute("SELECT created_at FROM runs WHERE run_id=?", (run_id,)).fetchone()[0]
        db.execute("UPDATE events SET metrics_json=? WHERE event_id=last_insert_rowid()",
                   (json.dumps({"duration_ms": max(0, round((stamp - started) * 1000))}, sort_keys=True, separators=(",", ":")),))
        db.commit()
        return {"run_id": run_id, "status": "completed", "verified_summary_chars": len(result), "completed_at": stamp}
    finally:
        db.close()


def create_scratch(root: Path, run_id: str, scratch_id: str) -> dict[str, Any]:
    validate_id(run_id, RUN_ID, "run ID")
    validate_id(scratch_id, SCRATCH_ID, "scratch ID")
    db = connect(root)
    try:
        db.execute("BEGIN IMMEDIATE")
        run = assert_run(db, run_id)
        if run["status"] == "completed":
            raise StateError("Cannot create scratch for a completed run")
        base = ensure_private_dir(root, (".agent-local", "syndicate", "scratch", run_id))
        path = base / scratch_id
        if path.exists() or path.is_symlink():
            raise StateError(f"Scratch path already exists: {scratch_id}")
        path.mkdir()
        marker = {"managed_by": "syndicate", "run_id": run_id, "scratch_id": scratch_id}
        (path / ".syndicate-owned.json").write_text(json.dumps(marker, sort_keys=True), encoding="utf-8")
        rel = path.relative_to(root).as_posix()
        db.execute("INSERT INTO scratch(run_id,scratch_id,relative_path,created_at) VALUES(?,?,?,?)", (run_id, scratch_id, rel, now()))
        db.commit()
        return {"run_id": run_id, "scratch_id": scratch_id, "path": str(path)}
    finally:
        db.close()


def git(root: Path, path: Path, *args: str) -> subprocess.CompletedProcess[str]:
    try:
        return subprocess.run(["git", "-C", str(path), *args], text=True, capture_output=True, timeout=15, check=False)
    except (OSError, subprocess.TimeoutExpired) as exc:
        raise StateError(f"Git check could not run for {path}: {exc}") from exc


def inspect_worktree(root: Path, record: sqlite3.Row) -> dict[str, Any]:
    registered = Path(record["path"]).resolve()
    root = root.resolve()
    result = {"worktree_id": record["worktree_id"], "path": str(registered), "branch": record["branch"],
              "target_ref": record["target_ref"], "ownership_receipt": record["creation_receipt"],
              "registered_as_system_created": bool(record["created_by_syndicate"]), "checks": {},
              "action": "keep_for_supervisor_review"}
    if registered == root or not registered.is_dir():
        result["checks"]["separate_existing_worktree"] = False
        result["blockers"] = ["not a separate existing worktree"]
        return result
    listings = git(root, root, "worktree", "list", "--porcelain")
    entries = []
    if listings.returncode == 0:
        current: dict[str, str] = {}
        for line in listings.stdout.splitlines() + [""]:
            if not line:
                if current:
                    entries.append(current)
                    current = {}
            else:
                key, _, value = line.partition(" ")
                current[key] = value
    matched = [entry for entry in entries if Path(entry.get("worktree", "")).resolve() == registered]
    result["checks"]["registered_git_worktree"] = listings.returncode == 0 and len(matched) == 1
    entry = matched[0] if matched else {}
    branch_ok = entry.get("branch") == record["branch"]
    result["checks"]["registered_branch_matches"] = branch_ok
    status = git(root, registered, "status", "--porcelain", "--untracked-files=all")
    result["checks"]["clean"] = status.returncode == 0 and status.stdout == ""
    target = git(root, root, "rev-parse", "--verify", record["target_ref"] + "^{commit}")
    result["checks"]["target_ref_exists"] = target.returncode == 0
    integrated = False
    if target.returncode == 0 and branch_ok:
        merged = git(root, registered, "merge-base", "--is-ancestor", "HEAD", record["target_ref"])
        integrated = merged.returncode == 0
    result["checks"]["head_integrated_in_target"] = integrated
    main_checkout = Path(entries[0].get("worktree", "")).resolve() if entries else root
    result["checks"]["not_main_checkout"] = registered != main_checkout
    result["checks"]["orca_inactive_and_no_live_agents"] = None
    result["blockers"] = [key for key, ok in result["checks"].items() if ok is False]
    result["blockers"].append("Orca current-worktree and active-worker status must be checked by the supervisor")
    return result


def register_worktree(root: Path, args: argparse.Namespace) -> dict[str, Any]:
    validate_id(args.run_id, RUN_ID, "run ID")
    receipt_path = Path(args.creation_receipt_file).resolve(strict=True)
    try:
        receipt_path.relative_to(root)
    except ValueError as exc:
        raise StateError("Orca creation receipt must be inside the project, preferably .agent-local") from exc
    receipt = json.loads(receipt_path.read_text(encoding="utf-8"))
    worktree = receipt.get("result", {}).get("worktree", {})
    provenance = worktree.get("cliProvenance", {})
    path = Path(args.path).resolve(strict=True)
    branch = args.branch.strip()
    target_ref = args.target_ref.strip()
    if receipt.get("ok") is not True or provenance.get("kind") != "created-by-cli":
        raise StateError("Orca receipt does not prove a successful CLI-created worktree")
    if worktree.get("id") != args.worktree_id or Path(worktree.get("path", "")).resolve() != path:
        raise StateError("Worktree ID/path does not match the saved Orca creation receipt")
    git_info = worktree.get("git", {})
    if Path(git_info.get("path", "")).resolve() != path or git_info.get("branch") != branch or worktree.get("branch") != branch:
        raise StateError("Branch/path does not match the saved Orca creation receipt")
    if not branch.startswith("refs/heads/") or len(branch) > 240 or len(target_ref) > 240:
        raise StateError("Expected a full refs/heads/... branch and a valid target ref")
    if path == root or not path.is_dir():
        raise StateError("Registered worktree must be a separate existing checkout")
    top = git(root, path, "rev-parse", "--show-toplevel")
    current_branch = git(root, path, "symbolic-ref", "-q", "HEAD")
    entries = git(root, root, "worktree", "list", "--porcelain")
    listing_paths = [Path(line[len("worktree "):]).resolve() for line in entries.stdout.splitlines()
                     if line.startswith("worktree ")] if entries.returncode == 0 else []
    target = git(root, root, "rev-parse", "--verify", target_ref + "^{commit}")
    if (top.returncode != 0 or Path(top.stdout.strip()).resolve() != path or
            current_branch.returncode != 0 or current_branch.stdout.strip() != branch or path not in listing_paths):
        raise StateError("Git does not verify the exact registered worktree and branch")
    if target.returncode != 0:
        raise StateError("Integration target ref does not exist in this repository")
    safe_receipt = json.dumps({"worktree_id": worktree["id"], "created_at": worktree.get("createdAt"),
                               "provenance": provenance["kind"], "repo_id": worktree.get("repoId"),
                               "branch": branch, "path": str(path)}, sort_keys=True, separators=(",", ":"))
    db = connect(root)
    try:
        db.execute("BEGIN IMMEDIATE")
        assert_run(db, args.run_id)
        db.execute("INSERT INTO worktrees(worktree_id,run_id,path,branch,target_ref,created_by_syndicate,creation_receipt,registered_at) VALUES(?,?,?,?,?,1,?,?)",
                   (worktree["id"], args.run_id, str(path), branch, target_ref, safe_receipt, now()))
        db.commit()
        return {"worktree_id": worktree["id"], "path": str(path), "registered_as_system_created": True,
                "release_requires_supervisor_orca_liveness_check": True}
    finally:
        db.close()


def cleanup(root: Path, run_id: str) -> dict[str, Any]:
    validate_id(run_id, RUN_ID, "run ID")
    db = connect(root)
    try:
        run = assert_run(db, run_id)
        if run["status"] != "completed" or not run["verified_summary"].strip():
            raise StateError("Cleanup requires a completed run with verified results already saved")
        scratch_rows = db.execute("SELECT * FROM scratch WHERE run_id=? ORDER BY scratch_id", (run_id,)).fetchall()
        worktree_rows = db.execute("SELECT * FROM worktrees WHERE run_id=? ORDER BY worktree_id", (run_id,)).fetchall()
    finally:
        db.close()

    base_raw = root / STATE_DIR / "scratch" / run_id
    worktree_results = [inspect_worktree(root, row) for row in worktree_rows]
    manifest_dir = ensure_private_dir(root, (".agent-local", "syndicate", "runs", run_id))
    manifest_path = manifest_dir / "cleanup-manifest.json"
    base = base_raw.resolve()
    scratch_results = []
    for row in scratch_rows:
        raw = root / Path(row["relative_path"])
        candidate = raw.resolve()
        result = {"scratch_id": row["scratch_id"], "path": str(raw), "removed": False}
        try:
            expected_rel = Path(STATE_DIR) / "scratch" / run_id / row["scratch_id"]
            if Path(row["relative_path"]) != expected_rel:
                raise StateError("registered scratch path does not match its run and scratch IDs")
            if any(is_link_or_reparse(root / part) for part in (".agent-local", ".agent-local/syndicate", ".agent-local/syndicate/scratch", f".agent-local/syndicate/scratch/{run_id}")):
                raise StateError("scratch path contains a symbolic link or junction and was preserved")
            candidate.relative_to(base)
            if not raw.exists() and not is_link_or_reparse(raw):
                result["removed"] = True
                result["already_absent"] = True
                scratch_results.append(result)
                continue
            if is_link_or_reparse(raw) or is_link_or_reparse(candidate) or not candidate.is_dir():
                raise StateError("registered scratch is missing or is a link")
            marker_path = candidate / ".syndicate-owned.json"
            if is_link_or_reparse(marker_path) or not marker_path.is_file():
                raise StateError("ownership marker is missing or unsafe")
            marker = json.loads(marker_path.read_text(encoding="utf-8"))
            if marker != {"managed_by": "syndicate", "run_id": run_id, "scratch_id": row["scratch_id"]}:
                raise StateError("ownership marker does not match the registration")
            unsafe = []
            for parent, dirs, files in os.walk(candidate, followlinks=False):
                for name in dirs + files:
                    item = Path(parent) / name
                    st = item.lstat()
                    reparse = bool(getattr(st, "st_file_attributes", 0) & getattr(__import__("stat"), "FILE_ATTRIBUTE_REPARSE_POINT", 0x400))
                    if item.is_symlink() or reparse:
                        unsafe.append(str(item))
            if unsafe:
                raise StateError("scratch contains links/reparse points and was preserved")
            shutil.rmtree(raw)
            result["removed"] = True
        except (OSError, ValueError, StateError, json.JSONDecodeError) as exc:
            result["reason"] = str(exc)
        scratch_results.append(result)

    manifest = {"run_id": run_id, "generated_at": now(), "worktrees": worktree_results,
                "supervisor_checklist": ["Confirm each worktree is inactive in Orca.",
                    "Confirm no live or unresolved agent owns it.",
                    "Recheck it is clean and its HEAD is integrated into the target ref.",
                    "Inspect ignored files, local settings, and repository-specific user data before removal.",
                    "Remove only the exact registered worktree without --force.",
                    "Preserve its branch and all user-created worktrees and sessions."],
                "worktrees_removed_by_state_helper": False}
    manifest_path.write_text(json.dumps(manifest, indent=2, sort_keys=True) + "\n", encoding="utf-8")
    db = connect(root)
    try:
        db.execute("BEGIN IMMEDIATE")
        for item in scratch_results:
            if item["removed"]:
                db.execute("DELETE FROM scratch WHERE run_id=? AND scratch_id=?", (run_id, item["scratch_id"]))
        event(db, run_id, "cleanup_completed", actor_role="supervisor", outcome="scratch cleanup and worktree checklist generated",
              metrics={})
        db.commit()
    finally:
        db.close()
    return {"run_id": run_id, "scratch": scratch_results, "worktrees": worktree_results,
            "worktree_manifest": str(manifest_path), "state_database_preserved": str(database_path(root))}


def parser() -> argparse.ArgumentParser:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--root", required=True, help="Project root that owns .agent-local/syndicate")
    sub = ap.add_subparsers(dest="command", required=True)
    sub.add_parser("init", help="Create/validate the local state database")
    p = sub.add_parser("run-start", help="Create a run")
    p.add_argument("run_id")
    p.add_argument("--summary", default="")
    p = sub.add_parser("task-set", help="Create or update a task")
    p.add_argument("run_id"); p.add_argument("task_id"); p.add_argument("status", choices=sorted(TASK_STATUSES))
    p.add_argument("--parent-task-id", default=""); p.add_argument("--summary", default="")
    p.add_argument("--role", default="", choices=[""] + sorted(ROLES)); p.add_argument("--provider", default="", choices=[""] + sorted(PROVIDERS))
    p.add_argument("--model", default=""); p.add_argument("--effort", default="", choices=[""] + sorted(EFFORTS))
    p.add_argument("--owner", default=""); p.add_argument("--actor-role", default="orchestrator", choices=sorted(ROLES))
    p = sub.add_parser("event", help="Append a structured event and measurements")
    p.add_argument("run_id"); p.add_argument("--type", required=True, choices=sorted(EVENT_TYPES)); p.add_argument("--task-id")
    p.add_argument("--actor-role", default="orchestrator", choices=sorted(ROLES)); p.add_argument("--task-category", default="")
    p.add_argument("--complexity", default=""); p.add_argument("--role", default="", choices=[""] + sorted(ROLES))
    p.add_argument("--provider", default="", choices=[""] + sorted(PROVIDERS)); p.add_argument("--model", default="")
    p.add_argument("--effort", default="", choices=[""] + sorted(EFFORTS)); p.add_argument("--outcome", default="")
    p.add_argument("--metrics", default="{}"); p.add_argument("--at", type=float)
    p = sub.add_parser("snapshot", help="Emit a bounded continuation snapshot")
    p.add_argument("run_id")
    p = sub.add_parser("stats", help="Aggregate recorded structured statistics")
    p.add_argument("--run-id")
    p = sub.add_parser("run-status", help="Pause or resume a run")
    p.add_argument("run_id"); p.add_argument("status", choices=["active", "paused"]); p.add_argument("--next-action", default="")
    p = sub.add_parser("run-complete", help="Persist verified results and complete a run")
    p.add_argument("run_id"); p.add_argument("--verified-summary-file", required=True); p.add_argument("--next-action", default="")
    p = sub.add_parser("scratch-create", help="Create run-owned disposable scratch")
    p.add_argument("run_id"); p.add_argument("scratch_id")
    p = sub.add_parser("worktree-register", help="Register an Orca/Git worktree created by Syndicate")
    p.add_argument("run_id"); p.add_argument("worktree_id"); p.add_argument("--path", required=True)
    p.add_argument("--branch", required=True); p.add_argument("--target-ref", required=True)
    p.add_argument("--creation-receipt-file", required=True, help="Saved JSON from `orca worktree create --json`")
    p = sub.add_parser("cleanup", help="Remove safe scratch and emit a supervised worktree checklist")
    p.add_argument("run_id")
    return ap


def main(argv: list[str] | None = None) -> int:
    args = parser().parse_args(argv)
    try:
        root = project_root(args.root)
        if args.command == "init":
            db = connect(root)
            db.close()
            result = {"database": str(database_path(root)), "schema_version": SCHEMA_VERSION}
        elif args.command == "run-start": result = run_start(root, args.run_id, args.summary)
        elif args.command == "task-set": result = task_set(root, args.run_id, args.task_id, args.status, args)
        elif args.command == "event": result = add_event(root, args.run_id, args)
        elif args.command == "snapshot": result = snapshot(root, args.run_id)
        elif args.command == "stats": result = stats(root, args.run_id)
        elif args.command == "run-status": result = run_status(root, args.run_id, args.status, args.next_action)
        elif args.command == "run-complete":
            result_file = Path(args.verified_summary_file).resolve()
            try: result_file.relative_to(root)
            except ValueError as exc: raise StateError("Verified result file must be inside the project root") from exc
            result = run_complete(root, args.run_id, result_file.read_text(encoding="utf-8"), args.next_action)
        elif args.command == "scratch-create": result = create_scratch(root, args.run_id, args.scratch_id)
        elif args.command == "worktree-register": result = register_worktree(root, args)
        elif args.command == "cleanup": result = cleanup(root, args.run_id)
        else: raise StateError(f"Unsupported command {args.command!r}")
        print(json.dumps(result, indent=2, sort_keys=True))
        return 0
    except (StateError, sqlite3.Error, OSError, json.JSONDecodeError, ValueError) as exc:
        print(json.dumps({"error": str(exc)}, ensure_ascii=False), file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
