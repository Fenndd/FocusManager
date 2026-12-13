#!/usr/bin/env python3
"""Read-only installation and local-state diagnostics for Syndicate."""

from __future__ import annotations

import argparse
import json
import math
import os
import re
import shutil
import sqlite3
import stat
import subprocess
import sys
from collections.abc import Mapping
from pathlib import Path
from typing import Any


PROVIDERS = ("codex", "claude", "antigravity")
ROLES = (
    "supervisor", "orchestrator", "explorer", "executor", "advanced_executor",
    "reviewer", "external_researcher", "verifier",
)
EFFORTS = {"minimal", "low", "medium", "high", "max", "xhigh"}
PRIORITIES = ("P1", "P2", "P3")
SCHEMA_VERSION = 1
CATALOG_TIMEOUT_SECONDS = 12
MAX_UNFINISHED_RUNS_TO_SHOW = 20
STATE_DB = Path(".agent-local/syndicate/state.sqlite3")

# These are the files the Syndicate workflow directly needs, plus its documented
# shared policy and the canonical review skill it links to.
REQUIRED_PAYLOAD_PATHS = (
    "AGENTS.md",
    "docs/engineering/AI_ORCHESTRATION.md",
    "docs/engineering/DEVELOPMENT_WORKFLOW.md",
    "docs/engineering/SUBAGENT_DUTIES.md",
    ".agents/skills/syndicate/SKILL.md",
    ".agents/skills/syndicate/agents/openai.yaml",
    ".agents/skills/syndicate/references/orca.md",
    ".agents/skills/syndicate/references/routing.md",
    ".agents/skills/syndicate/references/state.md",
    ".agents/skills/syndicate/scripts/chat.py",
    ".agents/skills/syndicate/scripts/doctor.py",
    ".agents/skills/syndicate/scripts/matrix.json",
    ".agents/skills/syndicate/scripts/observe.py",
    ".agents/skills/syndicate/scripts/route.py",
    ".agents/skills/syndicate/scripts/state.py",
    ".agents/skills/syndicate/scripts/status.py",
    ".agents/skills/review-checkpoint/SKILL.md",
    ".agents/skills/review-checkpoint/scripts/checkpoint.py",
    ".claude/skills/syndicate/SKILL.md",
    ".claude/skills/review-checkpoint/SKILL.md",
)
ADAPTER_SKILLS = ("syndicate", "review-checkpoint")
SYNDICATE_DESCRIPTION = (
    "Coordinate provider work in Orca only when the user explicitly invokes /syndicate "
    "or /syndicate cleanup."
)


def _read_frontmatter(path: Path) -> dict[str, str]:
    text = path.read_text(encoding="utf-8-sig")
    match = re.match(r"\A---\s*\n(.*?)\n---(?:\s*\n|$)", text, re.S)
    if not match:
        raise ValueError("missing frontmatter")
    values: dict[str, str] = {}
    for line in match.group(1).splitlines():
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        key, separator, value = line.partition(":")
        if not separator:
            raise ValueError("unsupported frontmatter")
        value = value.strip()
        if len(value) >= 2 and value[0] == value[-1] and value[0] in "\"'":
            value = value[1:-1]
        values[key.strip()] = value
    return values


def _markdown_targets(path: Path) -> list[str]:
    text = path.read_text(encoding="utf-8-sig")
    return [match.group(1) or match.group(2) for match in re.finditer(
        r"\]\(\s*(?:<([^>]+)>|([^\s)]+))", text
    )]


def check_payload(root: Path) -> dict[str, Any]:
    missing = [relative for relative in REQUIRED_PAYLOAD_PATHS if not (root / relative).is_file()]
    return {
        "status": "failed" if missing else "passed",
        "required_files": len(REQUIRED_PAYLOAD_PATHS),
        "missing": missing,
    }


def check_adapters(root: Path) -> dict[str, Any]:
    issues: list[str] = []
    skills: dict[str, Any] = {}
    for name in ADAPTER_SKILLS:
        prior = len(issues)
        canonical = root / ".agents/skills" / name / "SKILL.md"
        adapter = root / ".claude/skills" / name / "SKILL.md"
        try:
            source_meta = _read_frontmatter(canonical)
            adapter_meta = _read_frontmatter(adapter)
            if source_meta.get("name") != name:
                issues.append(f"{name}: canonical frontmatter name does not match its directory")
            for field in ("name", "description"):
                if not source_meta.get(field) or source_meta.get(field) != adapter_meta.get(field):
                    issues.append(f"{name}: Claude adapter {field} differs from the canonical skill")
            if name == "syndicate" and source_meta.get("description") != SYNDICATE_DESCRIPTION:
                issues.append("syndicate: canonical description does not preserve the explicit Orca invocation boundary")
            expected = canonical.resolve()
            targets = []
            for target in _markdown_targets(adapter):
                targets.append((adapter.parent / target).resolve())
            if expected not in targets:
                issues.append(f"{name}: Claude adapter does not link to the canonical SKILL.md")
            skills[name] = {"status": "passed" if len(issues) == prior else "failed"}
        except (OSError, ValueError):
            issues.append(f"{name}: canonical skill or Claude adapter could not be read")
            skills[name] = {"status": "failed"}
    return {"status": "failed" if issues else "passed", "skills": skills, "issues": issues}


def _valid_percent(value: Any) -> bool:
    return (isinstance(value, (int, float)) and not isinstance(value, bool)
            and math.isfinite(float(value)) and 0 <= float(value) <= 100)


def _validate_reserves(value: Any, label: str, issues: list[str]) -> None:
    if _valid_percent(value):
        return
    if not isinstance(value, Mapping) or not _valid_percent(value.get("default")):
        issues.append(f"quota_policy.{label} must be a percentage or an object with a percentage default")
        return
    periods = {"session", "weekly", "monthly", "default"}
    for provider in PROVIDERS:
        setting = value.get(provider)
        if setting is None:
            continue
        if not isinstance(setting, Mapping):
            issues.append(f"quota_policy.{label}.{provider} must be an object")
            continue
        for period, amount in setting.items():
            if period not in periods or not _valid_percent(amount):
                issues.append(f"quota_policy.{label}.{provider}.{period} must be a percentage")


def validate_matrix(data: Any) -> tuple[dict[str, Any] | None, list[str], int]:
    """Validate the matrix fields consumed by route.py and catalog checks."""
    issues: list[str] = []
    candidates_seen = 0
    if not isinstance(data, dict):
        return None, ["matrix must be a JSON object"], 0
    if type(data.get("schema_version")) is not int or data.get("schema_version") != SCHEMA_VERSION:
        issues.append(f"matrix.schema_version must be {SCHEMA_VERSION}")
    providers = data.get("providers")
    if (not isinstance(providers, list) or not all(isinstance(item, str) for item in providers)
            or set(providers) != set(PROVIDERS)
            or len(providers) != len(PROVIDERS)):
        issues.append("matrix.providers must list codex, claude and antigravity exactly once")

    roles = data.get("roles")
    if not isinstance(roles, Mapping):
        issues.append("matrix.roles must be an object")
        roles = {}
    if set(roles) != set(ROLES):
        issues.append("matrix.roles must contain the eight supported Syndicate roles exactly")
    for role in ROLES:
        entries = roles.get(role)
        if not isinstance(entries, list) or len(entries) != len(PRIORITIES):
            issues.append(f"matrix.roles.{role} must contain exactly three candidates")
            continue
        role_priorities: list[str] = []
        role_providers: list[str] = []
        for index, item in enumerate(entries):
            if not isinstance(item, Mapping):
                issues.append(f"matrix.roles.{role}[{index}] must be an object")
                continue
            candidates_seen += 1
            for field in ("priority", "provider", "model", "model_name", "effort"):
                if not isinstance(item.get(field), str) or not item[field].strip():
                    issues.append(f"matrix.roles.{role}[{index}].{field} must be a non-empty string")
            priority = item.get("priority")
            provider = item.get("provider")
            effort = item.get("effort")
            if isinstance(priority, str):
                role_priorities.append(priority)
            if isinstance(provider, str):
                role_providers.append(provider)
                if provider not in PROVIDERS:
                    issues.append(f"matrix.roles.{role}[{index}].provider is unsupported")
            if isinstance(effort, str) and effort not in EFFORTS:
                issues.append(f"matrix.roles.{role}[{index}].effort is unsupported")
        if role_priorities != list(PRIORITIES):
            issues.append(f"matrix.roles.{role} priorities must be P1, P2, P3 in order")
        if len(role_providers) != len(set(role_providers)) or set(role_providers) != set(PROVIDERS):
            issues.append(f"matrix.roles.{role} must contain each provider exactly once")

    policy = data.get("quota_policy")
    if not isinstance(policy, Mapping):
        issues.append("matrix.quota_policy must be an object")
    else:
        for key in ("minimum_hard_reserve_percent", "minimum_soft_reserve_percent"):
            _validate_reserves(policy.get(key), key, issues)
        weights = policy.get("initial_balance_capacity_weights")
        if not isinstance(weights, Mapping):
            issues.append("quota_policy.initial_balance_capacity_weights must be an object")
        else:
            for provider in PROVIDERS:
                weight = weights.get(provider)
                if (not isinstance(weight, (int, float)) or isinstance(weight, bool)
                        or not math.isfinite(float(weight)) or float(weight) <= 0):
                    issues.append(f"quota_policy.initial_balance_capacity_weights.{provider} must be positive")
        for key in ("reserve_values_are_provisional", "initial_balance_weights_are_provisional", "balance_calibrated"):
            if type(policy.get(key)) is not bool:
                issues.append(f"quota_policy.{key} must be boolean")
        forecast_inputs = policy.get("reserve_forecast_inputs")
        if (not isinstance(forecast_inputs, list) or not forecast_inputs
                or not all(isinstance(item, str) and item.strip() for item in forecast_inputs)):
            issues.append("quota_policy.reserve_forecast_inputs must be a non-empty list of strings")
        for key in ("assignment_cost_inputs", "balance_basis", "session_exclusions_request_field"):
            if not isinstance(policy.get(key), str) or not policy[key].strip():
                issues.append(f"quota_policy.{key} must be a non-empty string")

    return (data if not issues else None), issues, candidates_seen


def check_matrix(path: Path) -> tuple[dict[str, Any], dict[str, Any] | None]:
    try:
        data = json.loads(path.read_text(encoding="utf-8-sig"))
    except json.JSONDecodeError as error:
        result = {"status": "failed", "issues": [f"matrix is invalid JSON at line {error.lineno}, column {error.colno}"]}
        return result, None
    except OSError:
        return {"status": "failed", "issues": ["matrix.json could not be read"]}, None
    matrix, issues, candidate_count = validate_matrix(data)
    return {
        "status": "failed" if issues else "passed",
        "roles": len(data.get("roles", {})) if isinstance(data, dict) and isinstance(data.get("roles"), Mapping) else 0,
        "candidates": candidate_count,
        "issues": issues,
    }, matrix


def _orca_argv() -> list[str]:
    candidate = os.environ.get("ORCA_CLI_COMMAND")
    if not candidate:
        if os.environ.get("ORCA_DEV_REPO_ROOT"):
            candidate = "orca-dev"
        elif sys.platform.startswith("linux"):
            candidate = "orca-ide"
        else:
            candidate = "orca"
    if Path(candidate).is_file():
        return [candidate]
    located = shutil.which(candidate)
    if located:
        return [located]
    raise FileNotFoundError


def _catalog_models(payload: Any) -> dict[str, set[str]] | None:
    if not isinstance(payload, Mapping):
        return None
    if payload.get("ok") is False:
        return None
    body = payload.get("result", payload)
    if not isinstance(body, Mapping) or not isinstance(body.get("models"), list):
        return None
    models: dict[str, set[str]] = {}
    for model in body["models"]:
        if not isinstance(model, Mapping) or not isinstance(model.get("id"), str):
            return None
        efforts = model.get("efforts", [])
        if not isinstance(efforts, list):
            return None
        values: set[str] = set()
        for effort in efforts:
            if isinstance(effort, str):
                values.add(effort)
            elif isinstance(effort, Mapping) and isinstance(effort.get("value"), str):
                values.add(effort["value"])
            else:
                return None
        models.setdefault(model["id"], set()).update(values)
    return models


def check_live_catalogs(
    matrix: Mapping[str, Any], excluded: set[str] | None = None, *, offline: bool = False,
) -> tuple[dict[str, Any], list[str], list[str]]:
    """Compare configured pairs with local Orca catalogs; never launch a provider agent."""
    excluded = excluded or set()
    providers_result: dict[str, Any] = {provider: {"status": "excluded"} for provider in PROVIDERS if provider in excluded}
    warnings: list[str] = []
    errors: list[str] = []
    active = [provider for provider in PROVIDERS if provider not in excluded]
    if offline:
        for provider in active:
            providers_result[provider] = {"status": "skipped_offline"}
        warnings.append("Live provider model/effort catalogs were skipped by --offline.")
        return {"status": "skipped", "providers": providers_result, "checked_providers": [],
                "excluded_providers": sorted(excluded)}, warnings, errors
    try:
        executable = _orca_argv()
    except FileNotFoundError:
        for provider in active:
            providers_result[provider] = {"status": "unavailable"}
        warnings.append("Orca CLI is unavailable; live model/effort compatibility is unverified.")
        return {"status": "unverified", "providers": providers_result, "checked_providers": [],
                "excluded_providers": sorted(excluded)}, warnings, errors

    candidates_by_provider: dict[str, set[tuple[str, str]]] = {provider: set() for provider in PROVIDERS}
    for entries in matrix.get("roles", {}).values():
        for item in entries:
            candidates_by_provider[item["provider"]].add((item["model"], item["effort"]))

    any_warning = False
    any_error = False
    for provider in active:
        command = executable + ["agent", "models", "--agent", provider, "--environment", "local", "--json"]
        try:
            completed = subprocess.run(
                command, capture_output=True, text=True, encoding="utf-8", errors="replace",
                timeout=CATALOG_TIMEOUT_SECONDS, check=False,
            )
        except subprocess.TimeoutExpired:
            providers_result[provider] = {"status": "unavailable", "reason": "timeout"}
            warnings.append(f"{provider}: model catalog query timed out; compatibility is unverified.")
            any_warning = True
            continue
        except OSError:
            providers_result[provider] = {"status": "unavailable", "reason": "cli_error"}
            warnings.append(f"{provider}: model catalog query failed; compatibility is unverified.")
            any_warning = True
            continue
        if completed.returncode != 0:
            providers_result[provider] = {"status": "unavailable", "reason": "cli_error"}
            warnings.append(f"{provider}: model catalog query returned exit code {completed.returncode}; compatibility is unverified.")
            any_warning = True
            continue
        try:
            payload = json.loads(completed.stdout)
        except (json.JSONDecodeError, TypeError):
            payload = None
        models = _catalog_models(payload)
        if models is None:
            providers_result[provider] = {"status": "unavailable", "reason": "unexpected_response"}
            warnings.append(f"{provider}: model catalog response was not usable; compatibility is unverified.")
            any_warning = True
            continue

        unsupported = []
        for model, effort in sorted(candidates_by_provider[provider]):
            if model not in models:
                unsupported.append({"model": model, "effort": effort, "reason": "model_not_listed"})
            elif effort not in models[model]:
                unsupported.append({"model": model, "effort": effort, "reason": "effort_not_listed"})
        if unsupported:
            providers_result[provider] = {
                "status": "incompatible", "catalog_models": len(models), "unsupported": unsupported,
            }
            errors.append(f"{provider}: {len(unsupported)} matrix model/effort pair(s) are absent from the live catalog.")
            any_error = True
        else:
            providers_result[provider] = {
                "status": "verified", "catalog_models": len(models),
                "matrix_pairs": len(candidates_by_provider[provider]),
            }
    status = "failed" if any_error else "unverified" if any_warning else "passed"
    checked = [provider for provider in active if providers_result[provider]["status"] in {"verified", "incompatible"}]
    return {"status": status, "providers": providers_result, "checked_providers": checked,
            "excluded_providers": sorted(excluded)}, warnings, errors


def check_git_worktree(root: Path) -> tuple[dict[str, Any], list[str]]:
    """Confirm Git recognizes the project checkout and lists its worktree root."""
    git = shutil.which("git")
    if not git:
        return {"status": "unverified", "registered": False}, [
            "Git is unavailable; checkout/worktree registration is unverified."
        ]
    try:
        top = subprocess.run(
            [git, "-C", str(root), "rev-parse", "--show-toplevel"], capture_output=True,
            text=True, encoding="utf-8", errors="replace", timeout=5, check=False,
        )
        if top.returncode != 0:
            return {"status": "unverified", "registered": False}, [
                "Project root is not inside a Git worktree; Orca/Git worktree operations are unverified."
            ]
        repo_root = Path(top.stdout.strip()).resolve()
        listed = subprocess.run(
            [git, "-C", str(root), "worktree", "list", "--porcelain"], capture_output=True,
            text=True, encoding="utf-8", errors="replace", timeout=5, check=False,
        )
    except (OSError, subprocess.TimeoutExpired):
        return {"status": "unverified", "registered": False}, [
            "Git worktree registration could not be checked within the scoped timeout."
        ]
    if listed.returncode != 0:
        return {"status": "unverified", "registered": False}, [
            "Git worktree list failed; checkout registration is unverified."
        ]
    registered_roots = []
    for line in listed.stdout.splitlines():
        if line.startswith("worktree "):
            try:
                registered_roots.append(Path(line.removeprefix("worktree ")).resolve())
            except OSError:
                continue
    registered = any(path == repo_root for path in registered_roots)
    if not registered:
        return {"status": "failed", "registered": False}, [
            "Git did not list the current checkout as a registered worktree."
        ]
    nested = repo_root != root.resolve()
    warnings = (["Project root is nested inside its Git worktree; use the repository root for worktree operations."]
                if nested else [])
    return {
        "status": "warning" if nested else "passed", "registered": True,
        "project_root_is_worktree_root": not nested,
    }, warnings


def _is_link_or_reparse(path: Path) -> bool:
    try:
        info = path.lstat()
    except FileNotFoundError:
        return False
    return path.is_symlink() or bool(getattr(info, "st_file_attributes", 0) & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400))


def _file_signature(path: Path) -> tuple[int, int, int, int] | None:
    try:
        info = path.stat()
    except OSError:
        return None
    return (info.st_dev, info.st_ino, info.st_size, info.st_mtime_ns)


def check_state(root: Path) -> tuple[dict[str, Any], list[str]]:
    issues: list[str] = []
    path = root / STATE_DB
    wal_path = Path(str(path) + "-wal")
    shm_path = Path(str(path) + "-shm")
    journal_path = Path(str(path) + "-journal")
    for component in (root / ".agent-local", root / ".agent-local/syndicate", path,
                      wal_path, shm_path, journal_path):
        if _is_link_or_reparse(component):
            return {"status": "failed", "database": "unsafe_path", "unfinished_runs": []}, [
                "Syndicate state path contains a symbolic link or reparse point."
            ]
        if component in (root / ".agent-local", root / ".agent-local/syndicate") and component.exists() and not component.is_dir():
            return {"status": "failed", "database": "invalid_path", "unfinished_runs": []}, [
                "Syndicate state directory path is not a directory."
            ]
    if not path.exists():
        return {
            "status": "passed", "database": "not_initialized", "integrity": "not_checked",
            "unfinished_run_count": 0, "unfinished_runs": [],
        }, issues
    if not path.is_file():
        return {"status": "failed", "database": "invalid_file", "unfinished_runs": []}, [
            "Syndicate state database is not a regular file."
        ]
    if journal_path.exists():
        return {"status": "failed", "database": "unverified_journal", "unfinished_runs": []}, [
            "SQLite rollback journal is present; database integrity cannot be checked without recovery writes."
        ]
    before_signature = (_file_signature(path), _file_signature(wal_path))
    if before_signature[0] is None:
        return {"status": "failed", "database": "changed_before_check", "unfinished_runs": []}, [
            "Syndicate state database changed before it could be read; repeat the diagnostic."
        ]
    wal_exists = before_signature[1] is not None
    if wal_exists and not shm_path.exists():
        return {"status": "failed", "database": "unverified_wal", "unfinished_runs": []}, [
            "SQLite WAL is present without its shared-memory index; integrity cannot be checked read-only."
        ]

    db: sqlite3.Connection | None = None
    read_failed = False
    unfinished: list[dict[str, str]] = []
    unfinished_count = 0
    try:
        # immutable avoids creating -shm/-wal files when the database is quiescent.
        # With an existing WAL, ordinary mode=ro reads its committed pages via the
        # existing shared-memory index and refuses writes through query_only.
        mode = "mode=ro" if wal_exists else "mode=ro&immutable=1"
        db = sqlite3.connect(path.resolve().as_uri() + "?" + mode, uri=True, timeout=2)
        db.execute("PRAGMA query_only = ON")
        db.execute("BEGIN")
        integrity_rows = db.execute("PRAGMA integrity_check").fetchmany(5)
        integrity_ok = len(integrity_rows) == 1 and integrity_rows[0][0] == "ok"
        if not integrity_ok:
            issues.append("SQLite integrity_check reported one or more issues.")
        foreign_key_issue = db.execute("PRAGMA foreign_key_check").fetchone() is not None
        if foreign_key_issue:
            issues.append("SQLite foreign_key_check found one or more violations.")
        user_version = db.execute("PRAGMA user_version").fetchone()[0]
        if user_version not in (0, SCHEMA_VERSION):
            issues.append(f"SQLite state schema version {user_version} is not supported (expected {SCHEMA_VERSION}).")
        tables = {row[0] for row in db.execute("SELECT name FROM sqlite_master WHERE type='table'")}
        required_tables = {"runs", "tasks", "events", "scratch", "worktrees"}
        missing_tables = sorted(required_tables - tables)
        if missing_tables:
            issues.append("SQLite state database is missing required tables: " + ", ".join(missing_tables) + ".")
        if "runs" in tables:
            columns = {row[1] for row in db.execute("PRAGMA table_info(runs)")}
            if not {"run_id", "status", "created_at"}.issubset(columns):
                issues.append("SQLite runs table does not match the supported state schema.")
            else:
                invalid_status = db.execute(
                    "SELECT COUNT(*) FROM runs WHERE status NOT IN ('active','paused','completed')"
                ).fetchone()[0]
                if invalid_status:
                    issues.append(f"SQLite runs table contains {invalid_status} unsupported status value(s).")
                unfinished_count = db.execute(
                    "SELECT COUNT(*) FROM runs WHERE status IN ('active','paused')"
                ).fetchone()[0]
                unfinished = [
                    {"run_id": row[0], "status": row[1]}
                    for row in db.execute(
                        "SELECT run_id,status FROM runs WHERE status IN ('active','paused') "
                        "ORDER BY created_at,run_id LIMIT ?", (MAX_UNFINISHED_RUNS_TO_SHOW,)
                    )
                ]
    except (sqlite3.Error, OSError):
        read_failed = True
    finally:
        if db is not None:
            try:
                db.close()
            except sqlite3.Error:
                read_failed = True
    changed = before_signature != (_file_signature(path), _file_signature(wal_path))
    if read_failed:
        result = {
            "status": "failed", "database": "unreadable", "integrity": "not_verified",
            "unfinished_run_count": 0, "unfinished_runs": [],
            "read_consistency": "changed_during_check" if changed else "stable",
        }
        if changed:
            result["warnings"] = ["State database or WAL changed while being checked; repeat the diagnostic for a current view."]
        return result, ["Syndicate state database could not be read as a supported SQLite database."]
    result: dict[str, Any] = {
        "status": "failed" if issues else "passed",
        "database": "initialized",
        "integrity": "failed" if any("integrity_check" in issue or "foreign_key_check" in issue for issue in issues) else "passed",
        "unfinished_run_count": unfinished_count,
        "unfinished_runs": unfinished,
        "read_consistency": "changed_during_check" if changed else "stable",
    }
    warnings = []
    if unfinished_count:
        warnings.append(f"Found {unfinished_count} unfinished run(s). Check status before assigning overlapping work.")
    if changed:
        warnings.append("State changed during inspection. Repeat for a current view.")
    if warnings:
        result["warnings"] = warnings
        if not issues:
            result["status"] = "warning"
    return result, issues


def diagnose(root: Path, *, offline: bool = False, excluded: set[str] | None = None) -> dict[str, Any]:
    warnings: list[str] = []
    errors: list[str] = []
    checks: dict[str, Any] = {}

    checks["payload"] = check_payload(root)
    if checks["payload"]["missing"]:
        errors.append("Required Syndicate payload files are missing.")

    checks["adapters"] = check_adapters(root)
    errors.extend(checks["adapters"]["issues"])

    checks["matrix"], matrix = check_matrix(root / ".agents/skills/syndicate/scripts/matrix.json")
    errors.extend(checks["matrix"]["issues"])

    checks["state"], state_issues = check_state(root)
    errors.extend(state_issues)
    warnings.extend(checks["state"].get("warnings", []))

    checks["git_worktree"], git_warnings = check_git_worktree(root)
    warnings.extend(git_warnings)
    if checks["git_worktree"]["status"] == "failed":
        errors.append("Current Git checkout is not registered as a worktree.")

    if matrix is None:
        checks["catalogs"] = {"status": "skipped_invalid_matrix", "providers": {}}
        warnings.append("Live catalog check was skipped because the routing matrix is invalid.")
    else:
        checks["catalogs"], catalog_warnings, catalog_errors = check_live_catalogs(
            matrix, excluded, offline=offline,
        )
        warnings.extend(catalog_warnings)
        errors.extend(catalog_errors)

    if errors:
        readiness = "needs_attention"
        exit_code = 1
    elif warnings:
        readiness = "ready_with_warnings"
        exit_code = 0
    else:
        readiness = "ready"
        exit_code = 0
    return {
        "readiness": readiness,
        "exit_code": exit_code,
        "checks": checks,
        "warnings": warnings,
        "errors": errors,
    }


def _display(report: Mapping[str, Any]) -> str:
    lines = ["Syndicate doctor: " + str(report["readiness"]).replace("_", " ").upper()]
    for name, check in report["checks"].items():
        status = check.get("status", "unknown")
        mark = "PASS" if status == "passed" else "FAIL" if status == "failed" else "WARN" if status in {"unverified", "warning"} else "SKIP"
        if name == "payload":
            detail = f"{check['required_files'] - len(check['missing'])}/{check['required_files']} required files present"
        elif name == "adapters":
            detail = f"{len(check['skills'])} Claude skill adapters checked"
        elif name == "matrix":
            detail = f"{check.get('roles', 0)} roles, {check.get('candidates', 0)} candidates"
        elif name == "state":
            detail = f"database {check.get('database')}; {check.get('unfinished_run_count', 0)} unfinished run(s)"
        elif name == "catalogs":
            checked = check.get("checked_providers", [])
            excluded = check.get("excluded_providers", [])
            unqueried = [provider for provider, value in check.get("providers", {}).items()
                         if value.get("status") not in {"verified", "incompatible", "excluded"}]
            detail = (f"{status}; checked: {', '.join(checked) or 'none'}; "
                      f"excluded: {', '.join(excluded) or 'none'}; "
                      f"not checked: {', '.join(unqueried) or 'none'}")
        elif name == "git_worktree":
            detail = "registered checkout" if check.get("registered") else "unverified"
        else:
            detail = str(status)
        lines.append(f"{mark} {name}: {detail}")
        if name == "payload":
            lines.extend(f"  missing: {path}" for path in check.get("missing", []))
        elif name == "adapters":
            lines.extend(f"  issue: {issue}" for issue in check.get("issues", []))
        elif name == "matrix":
            lines.extend(f"  issue: {issue}" for issue in check.get("issues", []))
        elif name == "state":
            lines.extend(f"  unfinished run: {run['run_id']} ({run['status']})"
                         for run in check.get("unfinished_runs", []))
        elif name == "catalogs":
            for provider, info in check.get("providers", {}).items():
                lines.extend(
                    f"  unsupported: {provider} {item['model']} ({item['effort']}; {item['reason']})"
                    for item in info.get("unsupported", [])
                )
    lines.extend(f"WARN: {item}" for item in report["warnings"])
    lines.extend(f"ERROR: {item}" for item in report["errors"])
    return "\n".join(lines)


def parser() -> argparse.ArgumentParser:
    result = argparse.ArgumentParser(description=__doc__)
    result.add_argument("--root", required=True, help="Installed project root")
    result.add_argument("--offline", action="store_true", help="Skip live Orca model/effort catalog checks")
    result.add_argument("--json", action="store_true", help="Emit a structured JSON report")
    result.add_argument("--exclude-provider", action="append", default=[], choices=PROVIDERS,
                        help="Do not query this provider's live catalog (repeatable)")
    return result


def main(argv: list[str] | None = None) -> int:
    args = parser().parse_args(argv)
    try:
        root = Path(args.root).expanduser().resolve(strict=True)
    except OSError:
        root = None
    if root is None or not root.is_dir():
        report = {
            "readiness": "needs_attention", "exit_code": 1, "checks": {}, "warnings": [],
            "errors": ["Project root is not an accessible directory."],
        }
    else:
        report = diagnose(root, offline=args.offline, excluded=set(args.exclude_provider))
    if args.json:
        print(json.dumps(report, ensure_ascii=False, indent=2))
    else:
        print(_display(report))
    return report["exit_code"]


if __name__ == "__main__":
    raise SystemExit(main())
