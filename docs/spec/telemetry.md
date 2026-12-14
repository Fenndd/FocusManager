# Technical analytics and privacy (TEL)

Detailed technical analytics for the developer (decision D4). The developer is based in the EU —
GDPR applies.

[P2 and P3](decisions.md#p2-statistics-and-commercial-scope) separate personal reporting, developer diagnostics and commercial research. T072–T077 cover developer telemetry only. [Commercial feasibility](../research/data-purpose-feasibility.md) grants no production access. M1 keeps the product free.

### TEL-001 Crash reports
The application sends crash and error reports (stack trace, application and OS versions, device model).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred

### TEL-002 Usage analytics
The application collects detailed technical analytics: which features are used, blocking errors,
performance, and the initial setup funnel (granting permissions, etc.).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred

### TEL-003 User consent
Crash reports and usage analytics require separate, initially unchecked opt-ins at registration ([H8](decisions.md#p3-accounts-and-synchronization)). Registration works with both off. No transmission before affirmative selection. Each purpose can be withdrawn independently in settings. Guest use grants no consent. Local functions remain available offline.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
> ❓ Question: GDPR and ePrivacy review remains required before public release.

[P5](decisions.md#p5-final-clarifications-and-session-boundary). Expire local diagnostics after seven days, uploaded raw events after 30 days and technical aggregates after 90 days. These limits do not apply to STAT. Stop and discard pending transmissions for a withdrawn purpose. Keep essential information and both choices visible at first use of the consent form. Put supplementary detail in the linked policy. Keep refusal and withdrawal easy.

### TEL-004 List contents are not sent to analytics
The user's application names, website addresses, keywords, and folder paths are not sent
to analytics. Exclude credentials, queries, notification content and coordinates from both crash reports and analytics, including nested fields and error messages.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
Owner decision L4: collection of popular blocked applications/sites is deferred. Do not collect these
contents, including purportedly anonymized popular-item statistics, unless the owner revisits the decision.

### TEL-005 Privacy policy
The application has a privacy policy describing the data collected (required by stores).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
