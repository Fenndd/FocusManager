"""Record a task transition and automatically capture its provider quota, without AI."""
import json
import sqlite3
import sys
import time

import route
import state


def measurements(reading, side, at):
    metrics = {}
    if reading.get("state") != "current":
        return metrics
    for window in reading["windows"]:
        label = {"session": "session", "weekly": "week", "monthly": "month"}.get(window["label"])
        if label:
            metrics[f"quota_{label}_{side}_pct"] = window["used_percent"]
            reset = window.get("resets_at")
            if reset is not None and reset >= at:
                metrics[f"quota_{label}_reset_seconds"] = round(reset - at)
    return metrics


def main():
    parser = state.parser()
    args = parser.parse_args()
    if args.command != "task-set":
        parser.error("observe.py supports task-set only")
    root = state.project_root(args.root)
    # Persist the transition before reading external data. An observation failure
    # must neither undo the transition nor cause the assignment to be retried.
    task = state.task_set(root, args.run_id, args.task_id, args.status, args)
    result = {"task": task, "quota": "not sampled"}
    sides = {"in_progress": "before", "verified": "after", "failed": "after",
             "partial": "after", "blocked": "after", "review": "after"}
    side = sides.get(args.status)
    if side and task["provider"] in ("antigravity", "codex", "claude"):
        try:
            quota, _ = route.read_orca_quota()
            at = time.time()
            reading = quota.get(task["provider"], {})
            metrics = measurements(reading, side, at)
            status = reading.get("state", "unknown")
            db = state.connect(root)
            try:
                state.event(db, args.run_id, "quota_observed", task_id=args.task_id,
                            actor_role=args.actor_role, role=task["role"], provider=task["provider"],
                            model=task["model"], effort=task["effort"], metrics=metrics,
                            occurred_at=at, outcome=f"{side} {status}")
                db.commit()
            finally:
                db.close()
            result["quota"] = {"status": status, "metrics": metrics}
        except (OSError, sqlite3.Error, ValueError, KeyError, TypeError, AttributeError,
                state.StateError) as error:
            result["quota"] = f"observation unavailable: {type(error).__name__}"
    print(json.dumps(result))


if __name__ == "__main__":
    try:
        main()
    except (OSError, sqlite3.Error, state.StateError) as exc:
        sys.exit(str(exc))
