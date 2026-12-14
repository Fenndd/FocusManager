---
id: T060
title: Estimate cloud costs before enabling paid services
milestone: M10
status: done
depends_on: []
area: ["tasks/T060-estimate-cloud-costs-before-enabling-paid-services.md", "docs/research/cloud-costs.md"]
---

# T060 — Estimate cloud costs before enabling paid services

## Goal

Produce a bounded, source-backed cloud cost comparison for a minimal Firebase design so the owner
can assess zero or minimal operating expenses before any paid service is enabled.

## Sources

- [Owner decision K3](../docs/spec/decisions.md#k3-cloud-availability-and-cost-constraint) and [L2 budget/offline clarification](../docs/spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost).
- [Account and synchronization](../docs/spec/sync.md), [monetization](../docs/spec/monetization.md),
  and [T037 account/synchronization contract](T037-resolve-account-and-sync-contract.md).
- [ADR-0006 Firebase](../docs/architecture/decisions/0006-local-storage-and-firebase.md).
- Vendor research entry points, to verify at execution time:
  [Firebase pricing plans](https://firebase.google.com/docs/projects/billing/firebase-pricing-plans),
  [Firebase FAQ](https://firebase.google.com/support/faq), and
  [Cloud Functions FAQ](https://firebase.google.com/docs/functions/faq-and-troubleshooting).

## Scope

In scope: research only. Compare a minimal combination of authentication, documents for accounts,
profiles/settings and synchronization, and the trusted backend needed for subscription entitlement
validation. Explain which components are required by the considered feature set, which can be
omitted or deferred, and what depends on the unresolved T037/T021 decisions. Compare Spark and
Blaze availability and costs for those services; identify services/deployment flows requiring a
billing account, including any selected Cloud Functions or other entitlement backend approach.

Use explicitly labelled feature/traffic assumptions rather than treating undecided design choices
as requirements. Model small and growing usage scenarios with active users, devices per user,
authentication methods, document sizes, reads/writes/listeners/reconnects, synchronization frequency,
storage, egress and backend invocations. State price date, region, currency, included quotas, unknowns
and the cost drivers that determine whether zero/minimal expense is feasible. Distinguish no-billing
operation, paid-plan usage within included quotas, and billable usage.

Explain what fails or degrades when service quotas are reached and what continues locally/offline.
Separate billing alerts from enforceable spend controls; identify service-specific quota controls,
any actual hard limits and their limitations. Do not describe an alert or a quota as a universal hard
monthly cost cap. Recommend a minimal approach, list any remaining owner decisions and evaluate
the EUR 0/month target and EUR 5/month accepted operating-budget ceiling from L2. Blaze is acceptable if
needed, but no actual upgrade is requested. Explain when the budget is feasible, its uncertainty
and what would need explicit approval before external paid configuration. Costs above EUR 5/month
require a new owner decision; any technical cost-control gap must be reported explicitly.

Out of scope: enabling billing/Blaze, creating or changing cloud resources or accounts, deployment,
credentials, production implementation, selecting sign-in methods or subscription semantics for the
owner, and Linux-specific research or validation under J1.

## Acceptance Criteria

1. `docs/research/cloud-costs.md` compares the minimal Firebase alternatives and explains the
   authentication/document/entitlement-backend components, their dependencies and any Blaze requirements
   using dated primary vendor sources.
2. The report gives reproducible small/growing usage estimates with labelled assumptions, current
   unit prices and quotas, uncertainty and cost drivers. It makes no promise of free operation at scale.
3. Quota exhaustion and offline consequences are recorded per selected service; alerts, quotas and
   enforceable cost limits are distinguished with their scope and gaps.
4. A recommendation evaluates the EUR 0/month target and EUR 5/month accepted operating-budget ceiling,
   identifies unresolved usage/design choices and explicitly requires owner approval before actual
   paid configuration. Blaze is acceptable if needed; no billing upgrade, hard cap or guarantee that
   costs stay within the budget is inferred from K3/L2.
5. Sources, actual checks and limitations are recorded; no external resource, access or billing change
   is made. The research may finish in `review` with later usage/design or actual configuration decisions still pending.

## Checks

- Open the cited primary pricing, quota and billing-control documents at execution time; record dates,
  relevant service/region scope and any discrepancies.
- Recalculate the scenario estimates from the recorded assumptions and unit prices; inspect both
  within-quota and over-quota cases. Record the actual calculation method; no repository calculation
  command exists yet.
- Compare the recommendations with K3/L2, Google/email sign-in, independent local sessions, offline local functions and the remaining T037/T021 technical gaps.
- Inspect the report and task diff and check local links; confirm that no cloud configuration,
  billing upgrade, deployment or access change was performed.

## Open Questions

None blocks research. Explore usage/design choices as labelled scenarios against the owner-selected
EUR 0 target and EUR 5/month accepted operating-budget ceiling. Blaze may be considered if needed; actual
paid configuration still requires authorization. Held commercial decisions are placeholders, not an
invitation to select prices or entitlement behavior. This task grants research permission only.

## Result

Completed research report in [docs/research/cloud-costs.md](../docs/research/cloud-costs.md) on 2026-12-11. No cloud project, billing account, Blaze upgrade, deployment, credential, or commercial product decision was created or changed.

### Summary of Findings

- **Minimal alternatives compared:**
  - **Option A (Auth + Firestore only):** Spark-eligible (EUR 0/month while within free quotas), covers optional Google/email sign-in and free profile/settings/statistics sync, but **cannot** host trusted server-side webhook receivers or store-receipt verification for cross-platform subscriptions (PAY-005, L3 Google Play + Stripe).
  - **Option B (Auth + Firestore + minimal Cloud Functions 2nd gen):** Adds trusted entitlement validation for Stripe and Google Play, **requires Blaze** (linked Google Cloud Billing account) even at zero traffic, and requires an Artifact Registry cleanup policy to keep container image storage within the 0.5 GiB-month free tier.
- **Reproducible scenario estimates (verified via Python script; `1 EUR = 1.0855 USD`, ECB 2026-12-10, pre-VAT/FX spread):**
  - **S1 Solo/Beta (100 MAU / 40 DAU):** EUR 0.00/month (Single- and Multi-Region, Option A & B).
  - **S2 Small Launch (1,000 MAU / 400 DAU):** EUR 0.00/month (Single- and Multi-Region, Option A & B).
  - **S3 Growing Steady (5,000 MAU / 2,000 DAU, lightweight sync):** EUR 0.09/month Single-Region, EUR 0.11/month Multi-Region (storage over 1 GiB; right at Spark daily 50k read / 20k write edge).
  - **S4 Over-Quota Scale (20,000 MAU / 8,000 DAU, lightweight sync):** EUR 6.31/month Single-Region, EUR 9.96/month Multi-Region (**exceeds EUR 5/month**; break-even under S4 assumptions is ~17,000 MAU Single-Region / ~12,500 MAU Multi-Region).
  - **S5 Chatty Sync / Reconnect Stress (5,000 MAU / 3,000 DAU, unbatched + 2 GiB Artifact Registry):** EUR 11.11/month Single-Region, EUR 16.21/month Multi-Region (**exceeds EUR 5/month**, dominated by Firestore egress).
- **Cost-control gap & offline behavior:** Alerts-only budgets do not cap spend; native Google Cloud Spend Cap Budgets cover Cloud Run / Cloud Run functions but **do not cover Cloud Firestore** (and are non-instantaneous due to telemetry lag); Firestore on Blaze has no built-in custom daily operation cap to enforce an exact EUR ceiling. Local blocking, profile editing, local schedules/timers, and local data/history continue offline regardless of cloud quota exhaustion (L2, SYNC-001; independent per-device sessions, no SYNC-004).
- **Approval gate:** Explicit owner approval is required before any Firebase project creation, billing linkage, Blaze upgrade, or external configuration. Projected or actual spend above EUR 5/month requires a new owner decision.

### Checks Performed

- **Primary vendor pricing, quota, and billing-control verification (2026-12-11):** Verified via web search against official Firebase and Google Cloud documentation (`firebase.google.com/pricing`, `firebase-pricing-plans`, `support/faq`, `cloud.google.com/firestore/pricing`, `firestore/quotas`, `functions/pricing`, `run/pricing`, `billing/docs/how-to/budgets`, `spend-cap-budgets`, and ECB EUR/USD reference rate) — **verified**.
- **Scenario arithmetic recalculation (within-quota, over-quota, and EUR 5 break-even):** Executed Python verification script across S1–S5 for both Single-Region and Multi-Region tiers (no repository calculation script exists yet) — **verified**.
- **Specification & decision alignment:** Cross-checked against K3, L2, L3, `docs/spec/sync.md`, `docs/spec/monetization.md`, ADR-0006, and T037 (Google/email sign-in, independent local sessions, offline local functions, T021/T037/T024 dependencies, J1 Linux hold) — **verified**.
- **Local links and diff hygiene:** Checked all relative Markdown links in `docs/research/cloud-costs.md` and `tasks/T060-estimate-cloud-costs-before-enabling-paid-services.md` and ran `git diff --check` — **verified**.
- **Live cloud / billing / regional SKU console check:** Not performed (out of scope; no external resource or billing change authorized) — **not verified**.

### Limitations & Historical Note

- Exact per-region Firestore SKU pricing (e.g., `europe-west3` vs `europe-west1`) and EU/Slovak VAT treatment must be confirmed in the live Google Cloud Console before enabling Blaze. Traffic assumptions depend on unresolved T021/T037/T024/L3 design choices.
- Historical record: Created by T057 on 2026-11-18 as a `ready`, research-only follow-up to K3; scope reconciled with L2 by T061 on 2026-11-18.
- Independent read-only review (2026-12-11): verdict **Accept** (all S1–S5 and break-even figures independently recomputed in Python).
- Subsequent owner decision [M1](../docs/spec/decisions.md#m1-completely-free-product-data-monetization-planning-deferred) (2026-12-11): subscriptions are cancelled (`T024`/`T040` cancelled), so Option B's subscription-webhook driver is superseded; Option A (Spark-eligible Auth + Firestore sync) remains the relevant baseline until the separate data-monetization planning session defines any future backend workloads.

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
