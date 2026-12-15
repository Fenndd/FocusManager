# T055 VM session 2026-12-15 (partial: environment verified, no FocusManager launch yet)

Sanitized labels: VM `T055-VM`, guest account `guest-user`. No FocusManager process, launcher, database or
fixture was started or installed in the guest in this session. Nothing on the host profile, registry, pipes or
processes was used by the guest. Host-side files stay in the ignored `.agent-local/fm1214-vm/` (VM disk, ISO,
source zip, fixtures, `showvminfo-T055-VM.txt`).

## Verified

| Item | Result | Observation |
| --- | --- | --- |
| G1 separate OS instance | verified | VirtualBox 7.1.10 VM with its own 80 GB dynamic VDI; guest `Get-ComputerInfo`: `CsName=T055-VM`, `OsName=Microsoft Windows 11 Enterprise LTSC Evaluation`, `OsBuildNumber=26100`, `WindowsEditionId=EnterpriseSEval`; EFI, 4096 MB, 2 vCPU. |
| G2 no channel to host | verified (VM settings) | `showvminfo`: `Shared folders: <none>`, `clipboard=disabled`, `clipboard_file_transfers=off`, `draganddrop=disabled`, `uart1-4=off`, `audio=none`, `usb=off`, `vrde=off`; one NIC, attachment NAT, no port forwarding listed. Guest Additions 7.1.10 are installed (guest control is used for one-way file copy and command execution only). |
| G3 clean snapshot | verified | Snapshot `os-only` (UUID 626f76cf-5ac9-42ea-8821-c62aa50f09dc), live snapshot taken 2026-12-15 about 17:09Z with the guest at the desktop: Windows + Guest Additions, no toolchain, no FocusManager, no `C:\t055`. It is the only snapshot and the current one. |
| G5 split-token administrator | verified | Guest `whoami /groups` from the guest-control session: `BUILTIN\Administrators` is "Group used for deny only" (filtered token), so a UAC consent elevates the same account. Account name not recorded here. |
| Guest has network egress | verified | `Test-NetConnection dot.net -Port 443` returned True (needed for guest-side toolchain download from Microsoft sources). |
| UAC default | verified by non-change | No UAC policy was changed in this or the earlier session (owner constraint: default UAC; consent is to be given by VBox keyboard input on the visible prompt). |

## Not run (open)

G4 clean-start block, guest toolchain (.NET SDK 10.0.103 per `global.json`, Visual Studio 18 Community MSBuild
with Windows App SDK workload; `.agent-local/fm1214-vm/guest/setup-tools.ps1` prepared, not run), copying
`src-950d842.zip` (sha256 4c6bcc89ad7038f689f8daa412cec47febb839e13e8dd1a2641d2f355e42b440, 606 entries, commit comment 950d84290a70...) and fixtures
(`legacy.db` 87af8b1404e4146d1ddad6ebb1859e15e51f53e74c25d1478427736611b62f55, `current.db` 02be3c2e45ad76e9128e46fea7850a28cf435040260e1e7bc68bd8061b3e507c) into the guest, scenarios A, B, C, cleanup.

## Operational notes for the next worker

* A VM restored from the 2026-12-14 saved state had a dead guest-control service and ignored ACPI power button;
  a `controlvm reset` (autologon) fixed it. Guest control then worked.
* Git Bash rewrites `/c` arguments: drive VBoxManage from PowerShell. A helper pattern that worked: copy a `.ps1`
  with `guestcontrol copyto`, then `guestcontrol run --exe powershell.exe -- powershell.exe -NoProfile -File ...`.
* A **live** snapshot of the 4 GB guest took about 80 minutes on this host. Prefer a snapshot of a powered-off or
  saved VM, or reduce guest RAM.
* guest-control sessions run with the filtered (non-elevated) token. Interactive-session steps (UI automation,
  `Start-FocusManager.cmd` with the UAC prompt) need `guest/insession.ps1` (scheduled task, interactive logon);
  whether registering that task works without elevation is untested.
* VS installer needs elevation; expect a UAC prompt answered through `VBoxManage controlvm keyboardputscancode`.
