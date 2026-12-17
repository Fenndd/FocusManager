# FocusManager Desktop (Windows bootstrap)

A Tauri 2 shell with a React/TypeScript window and a Windows tray icon. It displays the
background agent, session and per-category enforcement state. Only the Rust core talks
over the local pipe. The WebView can read startup/status information and request explicit
start/end actions. It cannot open an arbitrary pipe, invoke a shell, or access the file
system. WinUI remains in place until T018.

## Toolchain and build

Use Windows x64, Microsoft C++ Build Tools, a Windows SDK and Microsoft Edge WebView2.
See the [Tauri Windows prerequisites](https://v2.tauri.app/start/prerequisites/#windows).
Use Node 24, npm and Rust 1.100.1 for `x86_64-pc-windows-msvc`. The two lockfiles pin
dependencies. Keep this folder inside the repository: the frontend and Rust tests use
the authoritative IPC types/schema under `contracts/`.

From this directory:

```powershell
npm ci --ignore-scripts
npm test
npm run build
cargo test --locked --manifest-path src-tauri/Cargo.toml
cargo test --locked --manifest-path src-tauri/Cargo.toml --features synthetic-fixture
cargo build --locked --manifest-path src-tauri/Cargo.toml --features custom-protocol
```

The last command embeds the frontend into the Windows executable; it does not build an installer or publish an artifact. After the npm and Cargo caches
are populated, frontend dependencies can be installed with `npm ci --ignore-scripts --offline`
and Rust tests can use `cargo test --offline --locked`. The Rust unit tests use in-memory
frames: they do not activate any restrictions or open the real pipe. The fixture feature
also includes a data-only protocol test.

## Windows interaction check

Run these interactive checks in an **existing isolated Windows test VM**, not on the
owner's Windows host.

For the exact [S64 build](../../docs/spec/decisions.md#s64-build-the-inactive-windows-qa-fixture),
reuse the inactive Debug fixture with embedded assets instead of rebuilding the frontend
or starting a development server. Use it only after confirming the source and artifact
hashes, a verified transfer with matching guest bytes, and WebView2 in the visible,
non-elevated guest session. That handoff is not yet verified. See the
[owner QA checklist](../../docs/reviews/owner-manual-qa.md) for what remains to be checked.

For a separately authorized development run, use only the debug synthetic fixture:

```powershell
npm run tauri dev -- --features synthetic-fixture
```

It shows a test-agent banner and starts a distinct temporary local pipe; the fake
implements command IDs and fields from T047 and changes only in-memory state. It does
not need an installed agent, modify Windows policies, install a service or alter login
startup. You can set the process-local environment variable
`FOCUSMANAGER_SYNTHETIC_SCENARIO` to `unavailable`, `unauthorized`,
`incompatible` or `legacy-status` before launch. The default fixture starts inactive
and returns different application, folder and website states when started.

1. Open from the tray, refresh, start a session, and confirm the session and separate
   enforcement states. End from the tray, reopen if needed, and confirm inactive.
2. Start again, close the window and reopen from the tray. Check that the session is
   still active. Select **Exit UI**; the UI exits without sending a stop request.
   The debug fake itself ends with its host process.
3. Restart separately with the three connection failure scenarios; verify they are
   distinguishable and the session is unknown. The legacy status scenario reports
   unknown per-category enforcement, not inactive.
4. Check English and Russian under the corresponding Windows UI language. Menu
   labels and screen labels come from the same translation files.

Only a build with embedded assets (`custom-protocol`) and no synthetic fixture can
talk to the real agent. In that build, the main window only navigates to and invokes
agent commands from Tauri's `https://tauri.localhost` asset origin. The unbundled
development build reports the agent unavailable, even when the Vite HTTP page is
treated as local by Tauri. A debug fixture uses only its separate synthetic pipe,
including when built with embedded assets. A release must have embedded assets and
cannot include the fixture.

There is no production endpoint override. The client fails closed if the real
pipe is unavailable or not owned by LocalSystem on the acquired handle.
This is a client-side bootstrap defense, not acceptance of T052 or proof of a running service.
Discovery must explicitly advertise the bootstrap's studyMode capability (T047 example spelling) before the UI reads or mutates a session.
There is no fallback to the current unverified console agent. Real agent responses,
production pipe identity and session enforcement remain under the T016/T051/T052
gate and R1. T079 owns installed logon startup. Linux and WebKitGTK work remain
deferred under J1 (T155).
