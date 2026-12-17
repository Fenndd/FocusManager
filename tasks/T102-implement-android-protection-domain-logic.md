---
id: T102
title: Implement the Android protection domain logic against shared vectors
milestone: M7
status: done
depends_on: ["T009", "T021", "T093", "T096", "T097", "T151"]
area: ["tasks/T102-implement-android-protection-domain-logic.md", "src/Android/app/src/main/java/com/focusmanager/android/protection/domain/**", "src/Android/app/src/test/java/com/focusmanager/android/protection/domain/**"]
---

# T102 — Implement the Android protection domain logic against shared vectors

## Goal

Port the shared protection decisions, exit challenges and emergency-exit allowance to framework-free Kotlin and prove they behave identically to the C# implementation by running the same shared vector files.

## Sources

- [PROT-001](../docs/spec/protection.md#prot-001-four-protection-levels)–[PROT-006](../docs/spec/protection.md#prot-006-weakening-protection), [PROT-010](../docs/spec/protection.md#prot-010-time-that-cannot-be-adjusted).
- [ADR-0005](../docs/architecture/decisions/0005-native-stack-per-platform.md) (shared specification, vectors and data formats rather than shared code), [test-vectors/README.md](../test-vectors/README.md) (every platform runs the applicable vector files).
- Vector files produced by [T096](T096-implement-shared-protection-levels-and-exit-challenges.md) (`protection-policy.json`) and [T097](T097-implement-shared-emergency-exit-allowance.md) (`emergency-exit.json`); schema `ProtectionConfig` in [T021](T021-define-profile-data-model.md).
- [T093](T093-implement-android-trigger-runtime.md) provides the Kotlin protected clock and its shared-vector loader; this task consumes them and defines no second clock.
- Android skeleton: [T009](T009-bootstrap-android-projects.md), [src/Android/README.md](../src/Android/README.md); [K2](../docs/spec/decisions.md#k2-android-protection-and-validation) (verification needs emulator evidence; physical-device verification moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository)).

## Scope

T121 clarification. [OB](../docs/spec/decisions.md#ob-protection) and [OC](../docs/spec/decisions.md#oc-triggers) govern earlier P1–P9 references. Reject all active profile edits. Keep elapsed waits separate from calendar quotas. Use [P1 B4.1](../docs/spec/decisions.md#p1-protection-and-calendar) for local credentials and mandatory offline recovery. Preserve platform and evidence prerequisites. Consume only T093's verified protected clock port and test-vector loader, not its separate timer/platform/emulator evidence.

In scope:
1. A pure Kotlin package `protection/domain` with no Android framework dependency: the level and weakening decision function, the friction challenge with visible-time crediting, PBKDF2-SHA256 code verification compatible with the C# stored-hash format, and the emergency-exit state machine.
2. Gradle test wiring (reusing the T093 wiring if it already exists) that loads the two shared vector files from the repository `test-vectors/` directory (read-only, not copied by hand) and runs every case.
3. Ports for the platform-specific inputs (visibility signals, storage) so that T103 supplies Android adapters; the time input is the T093 clock port. No adapter is implemented here.

Out of scope: the protected clock and timers (T088, T093), Room storage, Compose screens, services, settings-screen or uninstall mechanisms and warnings (T103, T030); sync of profiles; accountability partner; iOS; Linux.

## Acceptance Criteria

1. Every case in the two shared vector files executes in a Kotlin unit test and passes; the test fails if a case is skipped or a vector file is missing.
2. The domain package imports nothing from `android.*` or AndroidX, shown by a test or build-script check that scans the package imports.
3. A stored code hash produced by the C# known-answer case verifies in Kotlin, and a wrong code is rejected; plaintext codes do not appear in exceptions or `toString` output.
4. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android` on a machine with the Android SDK and JDK 17 or 21.

## Checks

- From `src/Android`: `.\gradlew.bat build testDebugUnitTest --no-daemon` (existing command from AGENTS.md; requires Android SDK and JDK 17/21).
- Compare the executed case counts for the two vector files with the C# counts reported by T096 and T097.
- Emulator and device behavior is not part of this task; it is verified in T103.

## Open Questions

None beyond those carried by the vector files: this task implements exactly what T096 and T097 encode after the owner has answered [P1–P4 and P6](../docs/spec/protection.md). It must not start before those vector files exist.

## Result

Implemented in framework-free Kotlin using the verified T093 clock and vector-loader interfaces. No build wiring, manifests, Room schemas, platform services or Android permissions changed.

- Typed protection decisions enforce B1 (every active profile edit is denied) and B5 (strict start requires a finite deadline). The weakening comparison is informational and does not authorize a write.
- Friction and fixed RU/EN password recovery credit only fresh, visible time on the monotonic clock. No wall time, downtime, or paste is accepted; sensitive input, hashes and salts are not printed. PBKDF2 uses explicit .NET-compatible UTF-8 bytes with JVM HMAC-SHA-256, fixed-time comparison, bounded stored parameters and no wrong-attempt penalty.
- Emergency wait snapshots are scoped to the requesting session and exact user-level settings. Explicit confirmation rechecks settings and the device-calendar allowance before an atomic commit request; the domain denies any changed setting, unsuccessful or unavailable commit, and corrupt quota state without writing a fresh quota. A corrupt visible-wait snapshot may restart from zero. The in-memory store is a fixture, not persistence; T103 must commit the debit and that session's end atomically before releasing only its restrictions.
- Full offline Android Gradle build succeeded: 309 tests per variant in Debug and Release (zero failed, errored or skipped). Each variant executed 164 protection-policy and 20 emergency-exit vectors plus 11 additional domain checks. Counts match the current tested T151-updated C# inputs: 22 weakening cases (not the historical 28) and 12 emergency scenarios (not the historical 11). The package import scan finds no Android/AndroidX imports. Android lint reported 0 errors and 8 warnings outside this package; Kotlin produced a test-only warning for nullable File.parentFile in the source import check, but the check ran and passed on the configured repository path.
- Exact tested staged tree: 4f60b394d03011d38a9a2f4da0aed3652eaca299. Only this task evidence note changed afterward. The scoped local XML and Gradle log contain the actual Debug/Release counts.

No app, emulator, physical device, platform session, real credential input or system policy was exercised. T103 owns the platform and persistence adapters and visibility signals. T093 timer/emulator evidence and T156 physical verification remain separate.

**Delegated acceptance (2026-12-17).** The integration agent provisionally accepted the reviewed pure-domain result at `cf1ea32` under [S12](../docs/spec/decisions.md#s12-delegated-task-acceptance-and-reporting). The tested tree and final source match. Each Android variant executed the same 164 policy and 20 emergency case indices as the current T151-adjusted C# fixtures. These figures supersede the historical T096/T097 inventories. The checks do not include live protection, platform time, persistent allowance storage, real credentials or a device; T103 owns the adapters.
