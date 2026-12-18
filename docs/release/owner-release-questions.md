# Group I — questions for the public release decision

[Owner deferral, P4](../spec/decisions.md#p4-deferred-release-decisions). Reopen only when the owner decides to pursue public release. These are questions and prior recommendations, not approvals or a launch date. Keep [the support matrix](support-matrix.md) and actual build evidence alongside this list. H1 synchronization is already required.

| ID | Owner decision for that time | Preparation and prior recommendation |
| --- | --- | --- |
| I1 | Keep FocusManager publicly or adopt another brand? | Retain working name for now. Check store conflicts, distinctive branding, name rights and domains before selection. |
| I2 | Which Windows and Android versions can the release actually support? | Use [WIN-009](../spec/platforms/windows.md#win-009-minimum-version): Windows 10 22H2 (build 19045) and Windows 11, x64. Verify website/Store packaging, upgrade, removal and notifications; consider a distinct Store floor only with T080 evidence. [S50](../spec/decisions.md#s50-validate-the-no-service-direction) authorizes no-service validation, not a service install or proof of recovery. Check Android 8/API 26 on real devices. J1 and iOS deferrals stand. |
| I3 | Which browser capabilities can be advertised? | Chrome, Edge, Firefox, Brave and Opera including GX are primary Windows targets under E1. Confirm filtering, restart, restoration, private access and extension behavior. Evaluate Vivaldi and Chromium evidence. Decide whether to investigate Yandex Browser, Arc or other candidates. Check Android independently. |
| I4 | Can the website launch first if Store packaging is blocked? | Preserve the website and Microsoft Store targets and Google Play only for Android. Consider a staged Windows release only after a demonstrated blocker. Separate approval for certificates, accounts, extension publication and submissions. |
| I5 | Preselect a Windows uninstall retention option? | Recommend an explicit unselected choice between keeping profiles/settings and removing local data. Restore original policies in both cases. |
| I6 | Which markets, host, domain, support address and public materials? | Existing target worldwide except China. Recheck regional exclusions, platform rules, child-user implications, privacy text, legal review, signing and publication authority. Name the responsible account owners and update process. |

The free, ad-free product decision stands. Commercial research is a separate assessment. No release, purchase, registration or publication follows from this checklist.
