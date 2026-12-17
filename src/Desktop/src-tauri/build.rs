fn main() {
    tauri_build::try_build(tauri_build::Attributes::new().app_manifest(
        tauri_build::AppManifest::new().commands(&[
            "agent_snapshot",
            "set_study_mode",
            "ui_bootstrap",
        ]),
    ))
    .expect("could not prepare FocusManager's Tauri ACL");
}
