#!/usr/bin/env python3
"""Read local Syndicate state without modifying it or calling providers."""

from __future__ import annotations

import argparse
import json
import math
import sqlite3
import sys
import time
from collections import defaultdict
from pathlib import Path

import state


DB_RELATIVE = Path(".agent-local/syndicate/state.sqlite3")
STATUSES = ("planned", "ready", "in_progress", "review", "verified", "partial", "blocked", "failed", "cancelled")
PERCENT_METRICS = {
    "quota_session_before_pct", "quota_session_after_pct",
    "quota_week_before_pct", "quota_week_after_pct",
    "quota_month_before_pct", "quota_month_after_pct",
}
QUOTA_METRICS = PERCENT_METRICS | {
    "quota_session_reset_seconds", "quota_week_reset_seconds", "quota_month_reset_seconds",
}
REQUIRED = {
    "runs": {"run_id", "status", "created_at", "updated_at", "completed_at", "next_action"},
    "tasks": {"run_id", "task_id", "parent_task_id", "status", "role", "provider", "model", "effort", "created_at"},
    "events": {"event_id", "run_id", "task_id", "occurred_at", "event_type", "provider", "metrics_json"},
}


class StatusError(Exception):
    pass


def safe(value: object, limit: int = 240) -> str:
    text = "".join(char if char.isprintable() else " " for char in str(value or "")).strip()
    return text if len(text) <= limit else text[:limit].rstrip() + "…"


def number(value: object) -> float | None:
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        return None
    result = float(value)
    return result if math.isfinite(result) else None


def seconds(value: object) -> float | None:
    result = number(value)
    return result if result is not None and result >= 0 else None


def connect_readonly(path: Path, live_wal: bool) -> sqlite3.Connection:
    mode = "mode=ro" if live_wal else "mode=ro&immutable=1"
    db = sqlite3.connect(path.resolve().as_uri() + "?" + mode, uri=True, timeout=5)
    db.row_factory = sqlite3.Row
    db.execute("PRAGMA query_only=ON")
    return db


def validate(db: sqlite3.Connection) -> None:
    if db.execute("PRAGMA user_version").fetchone()[0] not in (0, 1):
        raise StatusError("Unsupported Syndicate state database version.")
    for table, columns in REQUIRED.items():
        existing = {row[1] for row in db.execute(f'PRAGMA table_info("{table}")')}
        if not columns.issubset(existing):
            raise StatusError("Malformed or incomplete Syndicate state database.")


def run_elapsed(row: sqlite3.Row, now: float) -> float | None:
    start = seconds(row["created_at"])
    end = now if row["status"] in {"active", "paused"} else seconds(row["completed_at"])
    if start is None or end is None or end < start:
        return None
    return round(end - start, 3)


def load_runs(db: sqlite3.Connection, now: float) -> list[dict]:
    counts: dict[str, dict[str, int]] = defaultdict(dict)
    for row in db.execute("SELECT run_id,status,COUNT(*) n FROM tasks GROUP BY run_id,status"):
        counts[row["run_id"]][row["status"]] = int(row["n"])
    blocked: dict[str, list[str]] = defaultdict(list)
    failed: dict[str, list[str]] = defaultdict(list)
    for row in db.execute("SELECT run_id,task_id,status FROM tasks WHERE status IN ('blocked','failed') ORDER BY created_at,task_id"):
        (blocked if row["status"] == "blocked" else failed)[row["run_id"]].append(safe(row["task_id"], 100))

    runs = []
    for row in db.execute("SELECT run_id,status,created_at,updated_at,completed_at,next_action FROM runs ORDER BY created_at,run_id"):
        task_counts = {status: counts[row["run_id"]].get(status, 0) for status in STATUSES}
        next_action = safe(row["next_action"])
        runs.append({
            "run_id": safe(row["run_id"], 100), "status": safe(row["status"], 40),
            "elapsed_seconds": run_elapsed(row, now), "task_count": sum(task_counts.values()),
            "task_counts": task_counts, "blocked_task_ids": blocked[row["run_id"]],
            "failed_task_ids": failed[row["run_id"]], "next_action": next_action or None,
        })
    return runs


def select_run(runs: list[dict], run_id: str | None) -> tuple[dict | None, str | None]:
    if run_id is not None:
        found = next((run for run in runs if run["run_id"] == run_id), None)
        if found is None:
            raise StatusError(f"No Syndicate run matches {run_id!r}.")
        return found, None
    if len(runs) == 1:
        return runs[0], None
    active = [run for run in runs if run["status"] == "active"]
    if len(active) == 1:
        return active[0], None
    if len(active) > 1:
        return None, "Several runs are active; pass a run ID to inspect one."
    if len(runs) > 1:
        return None, "Several runs are saved; pass a run ID to inspect one."
    return None, None


def events(db: sqlite3.Connection, run_id: str) -> tuple[dict, dict, dict, dict, list[str]]:
    durations: dict[str, float] = defaultdict(float)
    starts: dict[str, float] = {}
    bad_durations: set[str] = set()
    quota: dict[str, dict] = {}
    malformed = False
    for row in db.execute(
        "SELECT event_id,task_id,event_type,occurred_at,provider,metrics_json FROM events WHERE run_id=? ORDER BY event_id",
        (run_id,),
    ):
        task_id = row["task_id"]
        kind = row["event_type"]
        observed = seconds(row["occurred_at"])
        if task_id and kind in {"assignment_started", "assignment_retried"} and observed is not None:
            starts[task_id] = observed
        try:
            metrics = json.loads(row["metrics_json"])
            if not isinstance(metrics, dict):
                raise ValueError
        except (TypeError, ValueError, json.JSONDecodeError):
            malformed = True
            if task_id:
                bad_durations.add(task_id)
            if kind == "quota_observed":
                provider = safe(row["provider"], 40) or "unknown"
                previous = quota.get(provider, {})
                quota[provider] = {**previous, "last_observed_at": observed, "sample_status": "malformed"}
            continue

        if task_id and "duration_ms" in metrics:
            duration = number(metrics["duration_ms"])
            if duration is None or duration < 0:
                bad_durations.add(task_id)
                malformed = True
            else:
                durations[task_id] += duration
        if kind != "quota_observed":
            continue
        provider = safe(row["provider"], 40) or "unknown"
        readings = {}
        for key in QUOTA_METRICS:
            value = metrics.get(key)
            if value is None:
                continue
            value = number(value)
            if value is None or value < 0 or (key in PERCENT_METRICS and value > 100):
                malformed = True
                continue
            readings[key] = value
        previous = quota.get(provider, {})
        if readings:
            quota[provider] = {"last_observed_at": observed,
                               "last_saved_at": observed,
                               "sample_status": "saved",
                               "readings": readings}
        else:
            quota[provider] = {"last_observed_at": observed,
                               "last_saved_at": previous.get("last_saved_at"),
                               "sample_status": "unknown",
                               "readings": previous.get("readings", {})}
    unknowns = ["Some saved measurements were malformed; affected values are unknown."] if malformed else []
    return durations, starts, {task_id: True for task_id in bad_durations}, quota, unknowns


def task_preorder(rows: list[sqlite3.Row]) -> list[tuple[sqlite3.Row, int, bool]]:
    by_id = {row["task_id"]: row for row in rows}
    children: dict[str, list[sqlite3.Row]] = defaultdict(list)
    roots, broken_roots = [], set()
    for row in rows:
        parent = row["parent_task_id"] or None
        if parent is None:
            roots.append(row)
        elif parent in by_id:
            children[parent].append(row)
        else:
            roots.append(row)
            broken_roots.add(row["task_id"])

    ordered, visited = [], set()

    def visit(row: sqlite3.Row, depth: int, warning: bool = False) -> None:
        task_id = row["task_id"]
        if task_id in visited:
            return
        visited.add(task_id)
        ordered.append((row, depth, warning))
        for child in children.get(task_id, []):
            visit(child, depth + 1)

    for row in roots:
        visit(row, 0, row["task_id"] in broken_roots)
    # A parent cycle has no root; show its tasks safely at top level.
    for row in rows:
        if row["task_id"] not in visited:
            visit(row, 0, True)
    return ordered


def details(db: sqlite3.Connection, run: dict, now: float) -> dict:
    rows = db.execute(
        "SELECT task_id,parent_task_id,status,role,provider,model,effort FROM tasks WHERE run_id=? ORDER BY created_at,task_id",
        (run["run_id"],),
    ).fetchall()
    durations, starts, bad, quota, unknowns = events(db, run["run_id"])
    counts = {status: 0 for status in STATUSES}
    tasks, missing_models, missing_durations = [], 0, 0
    for row, depth, hierarchy_warning in task_preorder(rows):
        task_id = row["task_id"]
        status = safe(row["status"], 40)
        if status in counts:
            counts[status] += 1
        model = safe(row["model"], 160) or None
        missing_models += model is None
        duration = None
        if task_id not in bad:
            if status == "in_progress" and task_id in starts and now >= starts[task_id]:
                duration = round((durations.get(task_id, 0) + (now - starts[task_id]) * 1000) / 1000, 3)
            elif status != "in_progress" and task_id in durations:
                duration = round(durations[task_id] / 1000, 3)
        missing_durations += duration is None
        tasks.append({
            "task_id": safe(task_id, 100), "parent_task_id": safe(row["parent_task_id"], 100) or None,
            "depth": depth, "hierarchy_warning": "missing parent or cycle" if hierarchy_warning else None,
            "status": status, "role": safe(row["role"], 40) or None,
            "requested_provider": safe(row["provider"], 40) or None,
            "requested_model": model, "requested_effort": safe(row["effort"], 40) or None,
            "duration_seconds": duration,
        })
    if missing_models:
        unknowns.append(f"Requested model not saved for {missing_models} task(s).")
    if missing_durations:
        unknowns.append(f"Duration unavailable for {missing_durations} task(s).")
    if run["elapsed_seconds"] is None:
        unknowns.append("Run elapsed time is unavailable.")
    if not quota:
        unknowns.append("No saved quota readings are available.")
    elif all(not item.get("readings") for item in quota.values()):
        unknowns.append("Quota was observed, but no usable reading was saved.")
    if not run["next_action"]:
        unknowns.append("No next action is saved.")
    return {**run, "task_count": len(tasks), "task_counts": counts,
            "blocked_task_ids": [task["task_id"] for task in tasks if task["status"] == "blocked"],
            "failed_task_ids": [task["task_id"] for task in tasks if task["status"] == "failed"],
            "tasks": tasks, "quota_readings": [
                {"provider": provider, **values} for provider, values in sorted(quota.items())
            ], "unknowns": list(dict.fromkeys(unknowns))}


def report(root: Path, run_id: str | None) -> dict:
    if not root.is_dir():
        raise StatusError("Project root is not a directory.")
    if run_id is not None and not state.RUN_ID.fullmatch(run_id):
        raise StatusError("Invalid run ID.")
    path = root / DB_RELATIVE
    try:
        wal, shm, journal = (Path(str(path) + suffix) for suffix in ("-wal", "-shm", "-journal"))
        for candidate in (root / ".agent-local", path.parent, path, wal, shm, journal):
            if state.is_link_or_reparse(candidate):
                raise StatusError("The Syndicate state path contains a symbolic link or junction.")
    except OSError as exc:
        raise StatusError("The Syndicate state path is malformed or inaccessible.") from exc
    if (root / ".agent-local").exists() and not (root / ".agent-local").is_dir():
        raise StatusError("The Syndicate state path is malformed or inaccessible.")
    if path.parent.exists() and not path.parent.is_dir():
        raise StatusError("The Syndicate state path is malformed or inaccessible.")
    if not path.exists():
        if run_id is not None:
            raise StatusError(f"No Syndicate run matches {run_id!r}.")
        return {"runs": [], "selected_run": None, "notice": None,
                "message": "No Syndicate state database exists yet."}
    if not path.is_file():
        raise StatusError("The Syndicate state database is not a regular file.")
    try:
        live = wal.exists()
        if journal.exists() or (live and not shm.exists()):
            raise StatusError("SQLite needs recovery before safe read-only inspection.")
        stamp = path.stat()
        db = connect_readonly(path, live)
    except (sqlite3.Error, OSError, ValueError) as exc:
        raise StatusError("The Syndicate state database could not be opened read-only.") from exc
    try:
        # All subsequent reads observe one committed WAL snapshot.
        db.execute("BEGIN")
        validate(db)
        now = time.time()
        runs = load_runs(db, now)
        selected, notice = select_run(runs, run_id)
        selected = details(db, selected, now) if selected else None
        if not live:
            current = path.stat()
            if wal.exists() or journal.exists() or (current.st_ino, current.st_mtime_ns, current.st_size) != (
                    stamp.st_ino, stamp.st_mtime_ns, stamp.st_size):
                raise StatusError("State changed during inspection. Retry status.")
        return {"runs": runs, "selected_run": selected, "notice": notice,
                "message": "No Syndicate runs are saved." if not runs else None}
    except (OSError, sqlite3.Error) as exc:
        raise StatusError("Malformed or unreadable Syndicate state database.") from exc
    finally:
        db.close()


def duration(value: float | None) -> str:
    if value is None:
        return "unknown"
    value = max(0, int(value))
    days, value = divmod(value, 86400)
    hours, value = divmod(value, 3600)
    minutes, seconds_left = divmod(value, 60)
    if days:
        return f"{days}d {hours}h"
    if hours:
        return f"{hours}h {minutes}m"
    if minutes:
        return f"{minutes}m {seconds_left}s"
    return f"{seconds_left}s"


def saved_time(value: float | None) -> str:
    return time.strftime("%Y-%m-%d %H:%M UTC", time.gmtime(value)) if value is not None else "unknown time"


def human(data: dict) -> str:
    run = data["selected_run"]
    if run is None:
        if data["message"]:
            return data["message"]
        lines = [data["notice"]] if data["notice"] else []
        lines.append("Runs:")
        for item in data["runs"]:
            counts = ", ".join(f"{key} {count}" for key, count in item["task_counts"].items() if count) or "no tasks"
            blocked = f" · {len(item['blocked_task_ids'])} blocked" if item["blocked_task_ids"] else ""
            next_action = f" · next: {item['next_action']}" if item["next_action"] else " · next action unknown"
            lines.append(f"  {item['run_id']} [{item['status']}] · {counts} · elapsed {duration(item['elapsed_seconds'])}{blocked}{next_action}")
        return "\n".join(lines)

    counts = ", ".join(f"{key} {count}" for key, count in run["task_counts"].items() if count) or "no tasks"
    lines = [f"Syndicate {run['run_id']} [{run['status']}] · elapsed {duration(run['elapsed_seconds'])}",
             f"Tasks: {run['task_count']} ({counts})"]
    if run["tasks"]:
        lines.append("Assignments:")
        for task in run["tasks"]:
            model = task["requested_model"] or "model unknown"
            requested = f"{task['requested_provider']}/{model}" if task["requested_provider"] else model
            role = task["role"] or "role unknown"
            if task["requested_effort"]:
                requested += f" · effort {task['requested_effort']}"
            if task["hierarchy_warning"]:
                requested += f" · {task['hierarchy_warning']}"
            lines.append(f"  {'  ' * task['depth']}{task['task_id']} [{task['status']}] · {role} · {requested} · duration {duration(task['duration_seconds'])}")
    if run["blocked_task_ids"]:
        lines.append("Blocked: " + ", ".join(run["blocked_task_ids"]))
    if run["failed_task_ids"]:
        lines.append("Failed: " + ", ".join(run["failed_task_ids"]))
    lines.append("Next action: " + (run["next_action"] or "unknown (none saved)"))
    if run["quota_readings"]:
        lines.append("Saved quota (historical, not live):")
        for item in run["quota_readings"]:
            if not item.get("readings"):
                lines.append(f"  {item['provider']}: unknown (no usable saved values)")
                continue
            values = "; ".join(
                f"{key.removeprefix('quota_').removesuffix('_pct').replace('_', ' ')}: {value:g}% used"
                if key in PERCENT_METRICS else
                f"{key.removeprefix('quota_').removesuffix('_reset_seconds')} reset at sample {duration(value)}"
                for key, value in sorted(item["readings"].items())
            )
            freshness = "; newer observation unavailable" if item["sample_status"] != "saved" else ""
            lines.append(f"  {item['provider']}: {values} · saved {saved_time(item['last_saved_at'])}{freshness}")
    if run["unknowns"]:
        lines.append("Unknowns: " + " ".join(run["unknowns"]))
    return "\n".join(lines)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", required=True, help="Project root that owns .agent-local/syndicate")
    parser.add_argument("run_id", nargs="?", help="Optional saved run ID")
    parser.add_argument("--json", action="store_true", help="Write the compact structured report as JSON")
    args = parser.parse_args(argv)
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    try:
        data = report(Path(args.root).expanduser().resolve(), args.run_id)
    except StatusError as exc:
        if args.json:
            print(json.dumps({"error": str(exc)}))
        else:
            print(f"Syndicate status: {exc}")
        return 2
    print(json.dumps(data, ensure_ascii=False, sort_keys=True) if args.json else human(data))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
