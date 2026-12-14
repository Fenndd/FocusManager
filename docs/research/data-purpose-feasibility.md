# Data purposes and commercial feasibility

Preliminary planning under [P2](../spec/decisions.md#p2-statistics-and-commercial-scope), 2026-12-14. No customer data used. This screen does not establish legal compliance, market demand or platform approval.

## Separate purposes

[P5](../spec/decisions.md#p5-final-clarifications-and-session-boundary) settles product retention targets. Business research is paused. The examples below are illustrative and carry no processing authority.

| Purpose | Measurement and value | Lifecycle by purpose |
| --- | --- | --- |
| Personal dashboard | Use [STAT](../spec/stats.md) across the day, including outside sessions. | No automatic expiry of personal history or achievements. Respect explicit deletion, account deletion and mandatory limits. Propagate deletions without re-import on reconnect. |
| Developer reliability | Crash class, sanitized stack, build and OS version, permission-flow failures, feature counts and latency buckets. Measure crashes per opted-in active device and failures per attempted action. Keep local diagnostic logs separate. | Use 7 days for local diagnostics, 30 days for uploaded raw events and 90 days for technical rollups. Use separate H8 opt-ins. Stop queued sends on withdrawal. Define deletion, backup expiry and scrubbed SDK behavior before enabling. |
| Commercial feasibility | Test buyer interest with synthetic reports on focus-session length distributions, weekly changes in completion rates and broad time-of-day patterns. Report denominators, coverage, participation bias and uncertainty. No evidence yet that customers would pay. | Zero production inputs or retention for this purpose now. Indefinite retention is preferred only if permitted. A synthetic 12-month example is illustrative, not a retention limit. |

Examples of candidate report metrics: median and 90th percentile duration by weekday, completed sessions divided by all sessions with known outcomes, percentage of participating days with at least one successful session. Compare like-for-like periods. Separate incomplete observations from zero values. Prefer broad trends to rare breakdowns. No user timelines, individual segments, location, URLs, lists or persistent identifiers in reports. A buyer should be able to evaluate an example using synthetic data alone.

## Constraints checked against primary sources

- [Google Play User Data](https://support.google.com/googleplay/android-developer/answer/10144311) restricts acquisition and use to expected, compliant purposes and prohibits selling personal and sensitive user data. App inventory, location and sensitive usage data are among the covered classes. A consent toggle cannot authorize a prohibited sale. Do not treat a server relay or SDK as an exception. Review [sensitive permissions](https://support.google.com/googleplay/android-developer/answer/16558241) separately. Keep Accessibility and permission-derived data outside commercial candidates.
- [Chrome Web Store Limited Use](https://developer.chrome.com/docs/webstore/program-policies/limited-use) limits uses and transfers, including broker sales. Exclude extension-derived data and derivatives from commercial designs. Do not generalize an internal aggregate exception to commercial resale. Review other extension stores independently.
- [Microsoft Store policies 10.5](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies) require privacy disclosures, explicit in-product permission and a way to rescind for the third-party publication covered by 10.5.2. Other people’s information and highly sensitive data have additional restrictions. No general resale clearance follows. Direct website distribution still requires legal review.
- [GDPR](https://eur-lex.europa.eu/eli/reg/2016/679/oj/eng/) Recital 26 and Articles 5–9, 12–14, 17, 21, 25 and 35 require a purpose-specific assessment of lawfulness, minimization, transparency, retention, rights and risks. Review children, inferred sensitive attributes, monitoring scale, recipients, international transfers and the need for a data protection impact assessment. Check local [ePrivacy Article 5(3)](https://eur-lex.europa.eu/legal-content/EN/TXT/?uri=CELEX:02002L0058-20091219) rules for each device access independently of the GDPR basis. No worldwide clearance is implied.

## Indefinite storage and consent

Do not assume indefinite personal or pseudonymous history is justified by potential future sales. Removing names or hashing IDs can leave people identifiable. For a genuinely anonymous output, test singling out, linkage, inference, small cells and differencing across releases with realistic auxiliary data. Suppress rare cells, restrict dimensions and reassess over time. Even an anonymous output requires a lawful input stage and compatible distribution terms. Only consider long-lived retention after independent validation of those conditions and an explicit retention decision.

Encourage informed participation with one short explanation at a relevant moment, a sample output, recipient categories, purpose, duration and an easy way to change the decision. Equal prominence and effort for acceptance and refusal, no repeated pressure or loss of core functionality. Do not bundle research with signup, personal sync, diagnostics or OS permission. Test comprehension, time to choose and ease of withdrawal alongside participation. [EDPB guidance](https://www.edpb.europa.eu/sme/be-compliant/process-personal-data-lawfully_en) explains free choice and withdrawal. No commercial prompt is authorized until a permitted model exists.
