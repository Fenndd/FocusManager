#!/usr/bin/env python3
"""Choose a Syndicate role profile and read Orca quota in memory only.

Input to ``route`` is a task-local JSON object on stdin or a named file. Account
snapshots are always read directly from Orca and are never written to disk by
this program. The common-work-unit balance basis is supplied by a deterministic
statistics component after measurement; raw provider percentages are not
compared between subscriptions.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import shutil
import subprocess
import sys
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Mapping, Sequence


SCRIPT_DIR = Path(__file__).resolve().parent
DEFAULT_MATRIX = SCRIPT_DIR / "matrix.json"
PROVIDER_ALIASES = {
    "codex": "codex",
    "openai": "codex",
    "claude": "claude",
    "claude_code": "claude",
    "claude-code": "claude",
    "anthropic": "claude",
    "antigravity": "antigravity",
    "gemini": "antigravity",
}
NEGATIVE_ACCOUNT_STATES = {"error", "failed", "unavailable", "signed_out", "signed-out"}
POSITIVE_ACCOUNT_STATES = {"ok", "success", "available", "current", "ready"}


class RouteError(ValueError):
    """The request cannot be routed under the supplied constraints."""


def _finite_number(value: Any) -> float | None:
    if isinstance(value, bool):
        return None
    try:
        number = float(value)
    except (TypeError, ValueError):
        return None
    return number if math.isfinite(number) else None


def _timestamp(value: Any) -> float | None:
    """Parse seconds, milliseconds, ISO timestamps, or return None."""
    number = _finite_number(value)
    if number is not None:
        # Orca currently reports epoch milliseconds. Accept epoch seconds too.
        return number / 1000 if number > 100_000_000_000 else number
    if isinstance(value, str):
        try:
            parsed = datetime.fromisoformat(value.replace("Z", "+00:00"))
            if parsed.tzinfo is None:
                parsed = parsed.replace(tzinfo=timezone.utc)
            return parsed.timestamp()
        except ValueError:
            return None
    return None


def _canonical_provider(value: str) -> str:
    try:
        return PROVIDER_ALIASES[value.strip().lower()]
    except (KeyError, AttributeError):
        raise RouteError(f"Unsupported provider: {value!r}") from None


def _unwrap_account_result(payload: Mapping[str, Any]) -> Mapping[str, Any]:
    result = payload.get("result", payload)
    if isinstance(result, Mapping):
        return result
    return {}


def _normalize_window(value: Any, label: str) -> dict[str, Any] | None:
    if not isinstance(value, Mapping):
        return None
    used = _finite_number(value.get("usedPercent"))
    if used is None or not 0 <= used <= 100:
        return None
    duration = _finite_number(value.get("windowMinutes"))
    return {
        "label": label,
        "used_percent": used,
        "window_minutes": duration if duration and duration > 0 else None,
        "resets_at": _timestamp(value.get("resetsAt")),
    }


def normalize_quota(payload: Mapping[str, Any], now_seconds: float | None = None) -> dict[str, dict[str, Any]]:
    """Return a safe, normalized view of available limits, excluding account metadata."""
    now = now_seconds if now_seconds is not None else datetime.now(timezone.utc).timestamp()
    result = _unwrap_account_result(payload)
    rate_limits = result.get("rateLimits", {})
    if not isinstance(rate_limits, Mapping):
        rate_limits = {}

    normalized: dict[str, dict[str, Any]] = {}
    for provider in ("codex", "claude", "antigravity"):
        raw = rate_limits.get(provider)
        if not isinstance(raw, Mapping):
            normalized[provider] = {
                "state": "unknown", "age_seconds": None, "windows": [],
                "confidence": 0.0, "minimum_remaining_percent": None,
            }
            continue

        windows: list[dict[str, Any]] = []
        for label in ("session", "weekly", "monthly"):
            window = _normalize_window(raw.get(label), label)
            if window:
                windows.append(window)

        # Antigravity can expose project/group-specific capacity buckets too.
        # Bucket names and ids are deliberately discarded because they are not
        # needed for routing and could contain account-specific information.
        buckets = raw.get("buckets")
        if isinstance(buckets, list):
            for index, bucket in enumerate(buckets):
                window = _normalize_window(bucket, f"bucket_{index + 1}")
                if window:
                    signature = (window["used_percent"], window["window_minutes"], window["resets_at"])
                    if not any((old["used_percent"], old["window_minutes"], old["resets_at"]) == signature for old in windows):
                        windows.append(window)

        updated_at = _timestamp(raw.get("updatedAt"))
        age = max(0.0, now - updated_at) if updated_at is not None else None
        state = "unknown"
        confidence = 0.0
        if windows:
            status = str(raw.get("status", "")).strip().lower()
            has_error = bool(raw.get("error")) or status in NEGATIVE_ACCOUNT_STATES or (bool(status) and status not in POSITIVE_ACCOUNT_STATES)
            if updated_at is None:
                state = "stale"
                confidence = 0.0
            else:
                age = max(0.0, now - updated_at)
                reset_passed_after_reading = any(
                    window["resets_at"] is not None
                    and window["resets_at"] <= now
                    and window["resets_at"] > updated_at
                    for window in windows
                )
                durations = [w["window_minutes"] for w in windows if w["window_minutes"]]
                oldest_threshold = min(durations) * 60 if durations else None
                very_old = oldest_threshold is not None and age >= oldest_threshold
                state = "stale" if has_error or reset_passed_after_reading or very_old else "current"
                ratios = [duration / (duration + age / 60) for duration in durations if duration > 0]
                confidence = max(0.0, min(ratios)) if ratios else 0.0

        remaining = min((100.0 - w["used_percent"] for w in windows), default=None)
        normalized[provider] = {
            "state": state,
            "age_seconds": round(age, 3) if age is not None else None,
            "windows": windows,
            "confidence": round(confidence, 6),
            "minimum_remaining_percent": round(remaining, 3) if remaining is not None else None,
        }
    return normalized


def _orca_argv(executable: str | None = None) -> list[str]:
    candidate = executable or os.environ.get("ORCA_CLI_COMMAND")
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
    raise FileNotFoundError("Orca CLI executable was not found")


def read_orca_quota(executable: str | None = None, timeout_seconds: float = 15) -> tuple[dict[str, dict[str, Any]], list[str]]:
    """Call the local Orca account reader; never expose or persist its raw output."""
    warnings: list[str] = []
    try:
        # `account list` is local by definition in the installed CLI. Unlike
        # orchestration commands it rejects an --environment selector.
        command = _orca_argv(executable) + ["account", "list", "--json"]
        completed = subprocess.run(command, capture_output=True, text=True, encoding="utf-8", timeout=timeout_seconds, check=False)
    except FileNotFoundError:
        return normalize_quota({}), ["Orca CLI is unavailable; quota is unknown."]
    except subprocess.TimeoutExpired:
        return normalize_quota({}), ["Orca account reading timed out; quota is unknown."]
    except OSError:
        return normalize_quota({}), ["Orca account reading failed; quota is unknown."]

    if completed.returncode != 0:
        # Never forward stdout or stderr. They can contain account details.
        return normalize_quota({}), [f"Orca account reading failed with exit code {completed.returncode}; quota is unknown."]
    try:
        payload = json.loads(completed.stdout)
    except (json.JSONDecodeError, TypeError):
        return normalize_quota({}), ["Orca account response was not valid JSON; quota is unknown."]
    if not isinstance(payload, Mapping):
        return normalize_quota({}), ["Orca account response had an unexpected shape; quota is unknown."]

    quota = normalize_quota(payload)
    for provider, reading in quota.items():
        if reading["state"] == "unknown":
            warnings.append(f"{provider}: no usable quota reading; keep this provider as a lower-priority fallback.")
        elif reading["state"] == "stale":
            warnings.append(f"{provider}: last quota reading is stale; try to refresh before dispatch.")
    return quota, warnings


def load_matrix(path: str | Path = DEFAULT_MATRIX) -> dict[str, Any]:
    try:
        data = json.loads(Path(path).read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError) as error:
        raise RouteError(f"Could not load routing matrix ({type(error).__name__}).") from None
    if not isinstance(data, dict) or data.get("schema_version") != 1 or not isinstance(data.get("roles"), dict):
        raise RouteError("Routing matrix has an unsupported format.")
    return data


def _provider_config(container: Any, provider: str) -> Mapping[str, Any]:
    if not isinstance(container, Mapping):
        return {}
    value = container.get(provider)
    return value if isinstance(value, Mapping) else {}


def _forecast_reserve(request: Mapping[str, Any], matrix: Mapping[str, Any], provider: str) -> dict[str, float]:
    quota_policy = matrix.get("quota_policy", {})
    minimums = quota_policy.get("minimum_hard_reserve_percent", 0) if isinstance(quota_policy, Mapping) else 0
    soft_minimums = quota_policy.get("minimum_soft_reserve_percent", minimums) if isinstance(quota_policy, Mapping) else minimums
    if isinstance(minimums, Mapping):
        hard_floor = _provider_config(minimums, provider)
        hard_default = _finite_number(minimums.get("default")) or 0.0
    else:
        hard_floor = {"session": minimums, "weekly": minimums}
        hard_default = _finite_number(minimums) or 0.0
    if isinstance(soft_minimums, Mapping):
        soft_floor = _provider_config(soft_minimums, provider)
        soft_default = _finite_number(soft_minimums.get("default")) or hard_default
    else:
        soft_floor = {"session": soft_minimums, "weekly": soft_minimums}
        soft_default = _finite_number(soft_minimums) or hard_default

    forecasts = _provider_config(request.get("reserve_forecast"), provider)
    explicit = _provider_config(request.get("reserve_percent"), provider)
    request_policy = request.get("reserve_policy", {})
    request_hard = _provider_config(request_policy.get("minimum_hard_reserve_percent"), provider) if isinstance(request_policy, Mapping) else {}
    request_soft = _provider_config(request_policy.get("minimum_soft_reserve_percent"), provider) if isinstance(request_policy, Mapping) else {}
    hours = max(0.0, _finite_number(forecasts.get("hours_to_cover")) or 0.0)
    reserves: dict[str, float] = {}
    for period in ("session", "weekly", "monthly"):
        hard = max(0.0, _finite_number(hard_floor.get(period, hard_floor.get("default", hard_default))) or 0.0)
        hard = max(hard, _finite_number(request_hard.get(period)) or 0.0)
        explicit_hard = _finite_number(explicit.get(f"hard_{period}"))
        if explicit_hard is not None:
            hard = max(hard, explicit_hard)
        burn = max(0.0, _finite_number(forecasts.get(f"{period}_burn_percent_per_hour")) or 0.0)
        committed = max(0.0, _finite_number(forecasts.get(f"committed_{period}_percent")) or 0.0)
        configured_soft = max(0.0, _finite_number(soft_floor.get(period, soft_floor.get("default", soft_default))) or 0.0)
        configured_soft = max(configured_soft, _finite_number(request_soft.get(period)) or 0.0)
        calculated_soft = max(hard, configured_soft, committed + burn * hours)
        explicit_soft = _finite_number(explicit.get(f"soft_{period}"))
        soft = max(calculated_soft, explicit_soft if explicit_soft is not None else 0.0)
        reserves[period] = min(100.0, soft)
        reserves[f"hard_{period}"] = min(100.0, hard)
    return reserves


def _quota_assessment(
    candidate: Mapping[str, Any],
    request: Mapping[str, Any],
    matrix: Mapping[str, Any],
    quota: Mapping[str, Mapping[str, Any]],
) -> dict[str, Any]:
    provider = str(candidate["provider"])
    reading = quota.get(provider, {"state": "unknown", "windows": [], "confidence": 0})
    state = str(reading.get("state", "unknown"))
    windows = reading.get("windows", [])
    reserve = _forecast_reserve(request, matrix, provider)
    estimates = _provider_config(request.get("estimated_quota_cost_percent"), provider)
    purpose = str(request.get("purpose", "new"))
    if purpose not in {"new", "continue", "cleanup", "supervisor"}:
        raise RouteError("purpose must be one of new, continue, cleanup, or supervisor.")
    warnings: list[str] = []
    eligible = True
    window_summary: dict[str, dict[str, float]] = {}
    if state == "unknown":
        warnings.append("Quota is unknown; use only when providers with usable current readings are unsuitable.")
    elif state == "stale":
        warnings.append("Quota is stale; refresh before dispatch and treat this candidate as lower confidence.")

    if windows:
        for window in windows:
            label = str(window.get("label", "session"))
            duration_minutes = window.get("window_minutes") or 0
            period = "monthly" if label == "monthly" or duration_minutes >= 20 * 24 * 60 else (
                "weekly" if label == "weekly" or duration_minutes >= 24 * 60 else "session"
            )
            used = float(window["used_percent"])
            estimated_cost = max(0.0, _finite_number(estimates.get(period)) or 0.0)
            remaining_after = max(0.0, 100.0 - used - estimated_cost)
            required = reserve[period] if purpose == "new" else reserve[f"hard_{period}"]
            if remaining_after + 1e-9 < required:
                eligible = False
            window_summary[label] = {
                "remaining_after_assignment_percent": round(remaining_after, 3),
                "required_reserve_percent": round(required, 3),
            }
    else:
        warnings.append("Quota admission cannot be checked because no current limit values are available.")

    if state == "unknown" and not windows:
        # Missing readings alone must not halt all work. The provider is a last
        # resort candidate if no fresh or stale measured route remains.
        eligible = True

    return {
        "state": state,
        "confidence": float(reading.get("confidence", 0.0) or 0.0),
        "age_seconds": reading.get("age_seconds"),
        "eligible": eligible,
        "reserve": reserve,
        "windows": window_summary,
        "warnings": warnings,
    }


def _balance_scores(basis: Any, candidates: Sequence[Mapping[str, Any]]) -> dict[str, float] | None:
    """Return projected common-work utilization only with a complete calibrated basis."""
    if not isinstance(basis, Mapping) or basis.get("calibrated") is not True:
        return None
    capacities = basis.get("capacity_work_units")
    spent = basis.get("spent_work_units")
    costs = basis.get("estimated_assignment_work_units")
    if not all(isinstance(item, Mapping) for item in (capacities, spent, costs)):
        return None
    providers = {str(candidate["provider"]) for candidate in candidates}
    scores: dict[str, float] = {}
    for provider in providers:
        capacity = _finite_number(capacities.get(provider))
        used = _finite_number(spent.get(provider))
        cost = _finite_number(costs.get(provider))
        if capacity is None or capacity <= 0 or used is None or cost is None or used < 0 or cost < 0:
            return None
        scores[provider] = (used + cost) / capacity
    return scores


def _session_exclusions(request: Mapping[str, Any]) -> set[str]:
    values: list[Any] = []
    for key in ("unavailable_providers", "excluded_providers"):
        value = request.get(key, [])
        if isinstance(value, list):
            values.extend(value)
    constraints = request.get("session_constraints", {})
    if isinstance(constraints, Mapping):
        value = constraints.get("excluded_providers", [])
        if isinstance(value, list):
            values.extend(value)
    return {_canonical_provider(str(value)) for value in values}


def _string_set(value: Any) -> set[str]:
    if not isinstance(value, list):
        return set()
    return {str(item) for item in value}


def _provisional_balance_scores(
    request: Mapping[str, Any],
    matrix: Mapping[str, Any],
    quota: Mapping[str, Mapping[str, Any]],
    candidates: Sequence[Mapping[str, Any]],
    now_seconds: float,
) -> dict[str, float] | None:
    """Approximate load from normalized limit pressure until common work units exist.

    This is marked provisional. It considers both session and weekly usage,
    reset horizon, assignment estimates and configured subscription weights.
    """
    policy = matrix.get("quota_policy", {})
    weights = policy.get("initial_balance_capacity_weights", {}) if isinstance(policy, Mapping) else {}
    if not isinstance(weights, Mapping):
        return None
    costs = request.get("estimated_quota_cost_percent", {})
    result: dict[str, float] = {}
    for candidate in candidates:
        provider = str(candidate["provider"])
        reading = quota.get(provider, {})
        windows = reading.get("windows", [])
        if reading.get("state") != "current" or not windows:
            continue
        weight = _finite_number(weights.get(provider))
        if weight is None or weight <= 0:
            continue
        provider_costs = _provider_config(costs, provider)
        reserves = candidate.get("quota", {}).get("reserve", {})
        pressures: list[float] = []
        for window in windows:
            label = str(window.get("label", "session"))
            duration_minutes = window.get("window_minutes") or 0
            period = "monthly" if label == "monthly" or duration_minutes >= 20 * 24 * 60 else (
                "weekly" if label == "weekly" or duration_minutes >= 24 * 60 else "session"
            )
            floor = max(1e-9, 100.0 - reserves.get(period, 0.0))
            used = float(window["used_percent"])
            cost = max(0.0, _finite_number(provider_costs.get(period)) or 0.0)
            utilization = min(1.0, (used + cost) / floor)
            duration = _finite_number(window.get("window_minutes"))
            reset_at = _finite_number(window.get("resets_at"))
            if duration and duration > 0 and reset_at is not None:
                seconds_to_reset = max(0.0, reset_at - now_seconds)
                # Quota about to reset is less persistent load. This is a soft
                # tie-break within a provider's own window, not extra capacity.
                persistence = min(1.0, seconds_to_reset / (duration * 60))
            else:
                persistence = 1.0
            pressures.append(utilization * persistence)
        if pressures:
            result[provider] = (sum(pressures) / len(pressures)) * weight
    return result if result else None


def _manual_override(
    request: Mapping[str, Any], candidates: Sequence[Mapping[str, Any]]
) -> dict[str, Any] | None:
    override = request.get("override")
    if not isinstance(override, Mapping) or not any(k in override for k in ("provider", "model", "effort")):
        return None
    provider = _canonical_provider(str(override["provider"])) if override.get("provider") else None
    model = str(override["model"]) if override.get("model") else None
    effort = str(override["effort"]) if override.get("effort") else None
    match = next((c for c in candidates if (provider is None or c["provider"] == provider)
                  and (model is None or c["model"] == model)
                  and (effort is None or c["effort"] == effort)), None)
    if match:
        chosen = dict(match)
        chosen["reason"] = "Explicit user override matched the approved role matrix."
        return chosen
    if not (provider and model and effort):
        raise RouteError("An override outside the role matrix must specify provider, model, and effort.")
    return {"priority": "manual", "provider": provider, "model": model,
            "model_name": model, "effort": effort,
            "reason": "Explicit user-specified provider, model, and effort."}


def choose_route(
    request: Mapping[str, Any],
    quota: Mapping[str, Mapping[str, Any]] | None = None,
    matrix: Mapping[str, Any] | None = None,
    now_seconds: float | None = None,
) -> dict[str, Any]:
    """Select a matrix role with explicit overrides, reserve checks and measured balance."""
    matrix = matrix or load_matrix()
    quota = quota or normalize_quota({})
    now = now_seconds if now_seconds is not None else datetime.now(timezone.utc).timestamp()
    purpose = str(request.get("purpose", "new"))
    if purpose not in {"new", "continue", "cleanup", "supervisor"}:
        raise RouteError("purpose must be one of new, continue, cleanup, or supervisor.")
    requested_role = str(request.get("role", "")).strip().lower().replace(" ", "_")
    if not requested_role:
        raise RouteError("Request must name a role.")
    excluded = _session_exclusions(request)
    unavailable_models = _string_set(request.get("unavailable_models"))
    unavailable_providers = {_canonical_provider(value) for value in _string_set(request.get("unavailable_providers"))}
    if requested_role == "supervisor":
        current = request.get("current_session", {})
        if not isinstance(current, Mapping) or not all(current.get(k) for k in ("provider", "model", "effort")):
            raise RouteError("Supervisor selection follows the initiating Orca chat. Supply current_session provider, model, and effort.")
        provider = _canonical_provider(str(current["provider"]))
        if provider in excluded or provider in unavailable_providers:
            raise RouteError("The initiating supervisor provider is excluded or unavailable for this session.")
        if str(current["model"]) in unavailable_models:
            raise RouteError("The initiating supervisor model is unavailable for this session.")
        return {
            "role": "supervisor", "requested_role": "supervisor", "priority": "USER_SELECTED",
            "provider": provider, "model": str(current["model"]),
            "model_name": str(current["model"]), "effort": str(current["effort"]),
            "reason": "Supervisor is the user-selected agent in the initiating chat.",
            "quota_state": (quota or {}).get(provider, {}).get("state", "unknown"),
            "quota_age_seconds": (quota or {}).get(provider, {}).get("age_seconds"),
            "balance_applied": False,
            "balance_method": "user_selected",
            "warnings": ["Supervisor model and effort were selected by the user, not by subscription routing."],
        }
    role = requested_role
    escalation_reason = None
    if role == "executor" and (request.get("advanced_required") is True or request.get("basic_executor_failed") is True):
        role = "advanced_executor"
        escalation_reason = "Advanced Executor selected because the request marks basic Executor as insufficient."
    candidates = matrix.get("roles", {}).get(role)
    if not isinstance(candidates, list) or not candidates:
        raise RouteError(f"Role {role!r} is not present in the routing matrix.")

    override = _manual_override(request, candidates)
    assessed: list[dict[str, Any]] = []
    for candidate in candidates:
        provider = _canonical_provider(str(candidate["provider"]))
        if provider in excluded or str(candidate["model"]) in unavailable_models:
            continue
        assessment = _quota_assessment(candidate, request, matrix, quota)
        if assessment["eligible"]:
            assessed.append({**dict(candidate), "provider": provider, "quota": assessment})

    user_authorized_reserve = request.get("user_authorized_reserve_breach") is True
    if override is not None:
        provider = str(override["provider"])
        if provider in excluded or provider in unavailable_providers:
            raise RouteError("The explicitly selected provider is excluded or unavailable for this session.")
        if str(override["model"]) in unavailable_models:
            raise RouteError("The explicitly selected model is unavailable for this session.")
        assessment = _quota_assessment(override, request, matrix, quota)
        if not assessment["eligible"] and not user_authorized_reserve:
            raise RouteError("The explicit override would cross a configured reserve. Set user_authorized_reserve_breach only after the user explicitly authorizes it.")
        chosen = {**override, "quota": assessment}
        reason = override.get("reason", "Explicit user override.")
        warnings = assessment["warnings"][:]
        if user_authorized_reserve and not assessment["eligible"]:
            warnings.append("The user explicitly authorized crossing a configured reserve.")
        return _result(role, requested_role, chosen, reason, warnings, escalation_reason,
                       balance_applied=False, balance_method="user_override")

    if not assessed:
        raise RouteError("Every provider is unavailable or below its configured reserve. Wait, clean up, or request explicit reserve authorization.")

    states = {provider: str(quota.get(provider, {}).get("state", "unknown")) for provider in ("codex", "claude", "antigravity")}
    freshness_ranks = {"current": 0, "stale": 1, "unknown": 2}
    best_freshness = min(freshness_ranks.get(item["quota"]["state"], 2) for item in assessed)
    fresh_candidates = [item for item in assessed if freshness_ranks.get(item["quota"]["state"], 2) == best_freshness]
    if best_freshness == 1:
        newest_stale_reading = max(item["quota"]["confidence"] for item in fresh_candidates)
        fresh_candidates = [item for item in fresh_candidates if item["quota"]["confidence"] == newest_stale_reading]
    scores = _balance_scores(request.get("balance_basis"), assessed)
    balance_calibrated = scores is not None
    if scores is None:
        scores = _provisional_balance_scores(request, matrix, quota, assessed, now)
    balance_applied = scores is not None
    if scores is not None:
        scored_candidates = [item for item in fresh_candidates if item["provider"] in scores]
        if scored_candidates:
            chosen = min(scored_candidates, key=lambda item: (scores[item["provider"]], int(item["priority"][1:])))
            if balance_calibrated:
                reason = f"Selected {chosen['priority']} with the lowest projected share of measured common work capacity."
            else:
                reason = f"Selected {chosen['priority']} with the lowest provisional normalized session/weekly quota pressure."
        else:
            scores = None
            chosen = min(fresh_candidates, key=lambda item: int(item["priority"][1:]))
            reason = f"Selected {chosen['priority']} from the approved role matrix because comparable current quota values were unavailable."
    else:
        chosen = min(fresh_candidates, key=lambda item: int(item["priority"][1:]))
        reason = f"Selected {chosen['priority']} from the approved role matrix because quota balance could not be estimated."

    warnings = chosen["quota"]["warnings"][:]
    if any(states[p] == "current" for p in states) and chosen["quota"]["state"] != "current":
        warnings.append("A provider with a current quota reading was unsuitable or unavailable; a lower-confidence fallback was selected.")
    if not balance_applied:
        warnings.append("Cross-subscription balance could not be estimated from current quota readings.")
    elif not balance_calibrated:
        warnings.append("Cross-subscription balance uses provisional equal provider capacity weights; these are not measured work-capacity equivalents.")
    if chosen["quota"]["state"] == "current" and not request.get("estimated_quota_cost_percent"):
        warnings.append("No task cost estimate was supplied; reserve fit reflects current headroom only.")
    return _result(role, requested_role, chosen, reason, warnings, escalation_reason, balance_applied,
                   scores.get(chosen["provider"]) if scores else None,
                   "measured_common_work_units" if balance_calibrated else ("provisional_quota_pressure" if balance_applied else "unavailable"))


def _result(
    role: str,
    requested_role: str,
    chosen: Mapping[str, Any],
    reason: str,
    warnings: Sequence[str],
    escalation_reason: str | None,
    balance_applied: bool,
    balance_score: float | None = None,
    balance_method: str = "unavailable",
) -> dict[str, Any]:
    quota_info = chosen.get("quota", {})
    output = {
        "role": role,
        "requested_role": requested_role,
        "priority": chosen["priority"],
        "provider": chosen["provider"],
        "model": chosen["model"],
        "model_name": chosen.get("model_name", chosen["model"]),
        "effort": chosen["effort"],
        "reason": reason,
        "quota_state": quota_info.get("state", "override"),
        "quota_age_seconds": quota_info.get("age_seconds"),
        "balance_applied": balance_applied,
        "balance_method": balance_method,
        "warnings": list(dict.fromkeys(warnings)),
    }
    if escalation_reason:
        output["escalation_reason"] = escalation_reason
    if balance_score is not None:
        output["projected_balance_score"] = round(balance_score, 6)
    return output


UTF8_BOM = b"\xef\xbb\xbf"


def _decode_request_bytes(raw_bytes: bytes) -> str:
    if raw_bytes.startswith(UTF8_BOM):
        raw_bytes = raw_bytes[len(UTF8_BOM):]
    if raw_bytes.startswith(UTF8_BOM):
        raise RouteError("Could not read the task request (duplicate UTF-8 BOM).")
    return raw_bytes.decode("utf-8")


def read_request(path: str) -> dict[str, Any]:
    try:
        if path == "-":
            buffer = getattr(sys.stdin, "buffer", None)
            if buffer is not None:
                raw = _decode_request_bytes(buffer.read())
            else:
                raw = sys.stdin.read()
                if raw.startswith("\ufeff"):
                    raw = raw[1:]
                if raw.startswith("\ufeff"):
                    raise RouteError("Could not read the task request (duplicate UTF-8 BOM).")
        else:
            raw = _decode_request_bytes(Path(path).read_bytes())
        data = json.loads(raw)
    except (OSError, UnicodeDecodeError, json.JSONDecodeError) as error:
        raise RouteError(f"Could not read the task request ({type(error).__name__}).") from None
    if not isinstance(data, dict):
        raise RouteError("Task request must be a JSON object.")
    return data


def _main(argv: Sequence[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mode", choices=("route", "quota"), default="route", help="route a role or print a sanitized quota status summary")
    parser.add_argument("--request", default="-", help="task request JSON file; use - for stdin")
    parser.add_argument("--matrix", default=str(DEFAULT_MATRIX), help="routing matrix JSON")
    parser.add_argument("--orca-command", help="Orca CLI executable (defaults to ORCA_CLI_COMMAND or PATH lookup)")
    parser.add_argument("--timeout", type=float, default=15, help="Orca account-list timeout in seconds")
    args = parser.parse_args(argv)
    try:
        quota, read_warnings = read_orca_quota(args.orca_command, args.timeout)
        if args.mode == "quota":
            result = {
                "providers": {provider: {"state": item["state"], "age_seconds": item["age_seconds"],
                                         "confidence": item["confidence"], "window_count": len(item["windows"])}
                              for provider, item in quota.items()},
                "warnings": read_warnings,
            }
        else:
            request = read_request(args.request)
            result = choose_route(request, quota, load_matrix(args.matrix))
            result["warnings"] = list(dict.fromkeys(read_warnings + result["warnings"]))
        print(json.dumps(result, ensure_ascii=False, indent=2))
        return 0
    except RouteError as error:
        print(json.dumps({"error": str(error)}, ensure_ascii=False), file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(_main())
