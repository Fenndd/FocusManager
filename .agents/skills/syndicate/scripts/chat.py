"""Prepare an empty local Orca chat. Never receives or sends the assignment."""
import argparse
import json
import os
import subprocess
import sys
import uuid


class Unconfirmed(Exception):
    pass


def call(*args):
    exe = os.environ.get("ORCA_CLI_COMMAND") or (
        "orca-dev" if os.environ.get("ORCA_DEV_REPO_ROOT") else
        "orca-ide" if sys.platform.startswith("linux") else "orca")
    proc = subprocess.run([exe, *args, "--environment", "local", "--json"],
                          capture_output=True, timeout=90)
    try:
        data = json.loads(proc.stdout)
    except ValueError:
        raise Unconfirmed("No JSON receipt. Inspect workspace before any retry.") from None
    if proc.returncode or not data.get("ok"):
        err = data.get("error") or {}
        raise Unconfirmed({k: err[k] for k in ("code", "requestId", "operationId", "message")
                           if k in err} or "CLI refused or timed out")
    return data["result"]


def check(session, provider, workspace):
    info = call("agent", "show", "orca_session_id:" + session)
    if info.get("orcaSessionId") != session or info.get("kind") != "chat":
        raise Unconfirmed("Chat identity mismatch")
    places = info.get("places", [])
    if not places:
        return None
    if len(places) != 1:
        raise Unconfirmed("Ambiguous chat placement")
    place = places[0]
    expected = dict(kind="chat", agent=provider, hostId="local", worktreeId=workspace,
                    orcaSessionId=session)
    if any(place.get(k) != v for k, v in expected.items()):
        raise Unconfirmed("Provider, host, workspace or session mismatch")
    return place


def emit(**values):
    print(json.dumps(values), flush=True)


def prepare(provider, model, effort, workspace, existing=None):
    if existing:
        sid = str(uuid.UUID(existing.removeprefix("orca_session_id:")))
    else:
        selector = "id:" + workspace
        catalog = call("agent", "models", "--agent", provider, "--worktree", selector)
        if not any(m.get("id") == model and any(e.get("value") == effort
                   for e in m.get("efforts", [])) for m in catalog["models"]):
            raise Unconfirmed("Requested model/effort absent from provider catalog")
        result = call("agent", "launch", "--worktree", selector, "--agent", provider,
                      "--surface", "chat", "--model", model, "--effort", effort)
        outcome = result["outcome"]
        emit(operation=result.get("operationId"), kind=outcome.get("kind"),
             requested_model=model, requested_effort=effort,
             session=outcome.get("sessionId"), handle=outcome.get("handle"))
        if outcome.get("kind") != "structured" or result.get("worktreeId") != workspace:
            raise Unconfirmed("Unexpected surface or workspace. No prompt sent.")
        sid = str(uuid.UUID(outcome["sessionId"]))
    place = check(sid, provider, workspace)
    if place is None and not existing:
        # Some builds index empty chats only after the first turn.
        response = call("agent", "send", "orca_session_id:" + sid,
                        "Transport check only. No tools, edits or delegation. Reply only SYNDICATE-READY.")
        receipt = response["receipt"]
        emit(probe=receipt["requestId"])
        if receipt.get("kind") != "chat" or receipt.get("orcaSessionId") != sid:
            raise Unconfirmed("Unexpected probe receipt")
        turn = call("agent", "wait", receipt["requestId"], "--timeout", "45")
        if turn.get("requestId") != receipt["requestId"]:
            raise Unconfirmed("Probe request mismatch")
        if (turn.get("status"), turn.get("outcome"), turn.get("orcaSessionId"),
                turn.get("turn")) != ("done", "success", sid, "own"):
            raise Unconfirmed("Unconfirmed readiness turn")
        place = check(sid, provider, workspace)
        if not place or place.get("lastAssistantMessage", "").strip() != "SYNDICATE-READY":
            raise Unconfirmed("Readiness answer not confirmed")
    if not place or place.get("state") not in ("idle", "done"):
        raise Unconfirmed("Chat missing, busy or unknown")
    emit(placement_confirmed="orca_session_id:" + sid, provider=provider, worktree=workspace,
         execution_settings="unverified", ownership="check ledger" if existing else "new launch")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("provider", choices=("codex", "claude", "antigravity"))
    parser.add_argument("workspace", help="Exact worktree ID (repoId::path), without id: prefix")
    parser.add_argument("--check", help="Inspect placement only. Does not grant ownership or verify model.")
    parser.add_argument("--model")
    parser.add_argument("--effort")
    args = parser.parse_args()
    if args.check and (args.model or args.effort):
        parser.error("--check cannot validate model or effort")
    if not args.check and not (args.model and args.effort):
        parser.error("launch requires --model and --effort")
    try:
        prepare(args.provider, args.model, args.effort, args.workspace, args.check)
    except (Unconfirmed, OSError, subprocess.TimeoutExpired, KeyError, ValueError,
            TypeError, AttributeError) as error:
        emit(blocked=str(error), action="Reconcile the receipt and workspace. Do not retry blindly.")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
