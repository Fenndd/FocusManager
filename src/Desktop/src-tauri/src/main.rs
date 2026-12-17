#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

#[cfg(not(target_os = "windows"))]
compile_error!("FocusManager Desktop bootstrap is Windows-only; Linux is deferred by J1.");

#[cfg(all(feature = "synthetic-fixture", not(debug_assertions)))]
compile_error!("The synthetic agent fixture may not be built into a release binary.");

#[cfg(all(not(debug_assertions), not(feature = "custom-protocol")))]
compile_error!("A production FocusManager binary must embed its desktop assets.");

#[cfg(feature = "synthetic-fixture")]
mod fixture;
mod windows_pipe;
mod wire;

use serde::{Deserialize, Serialize};
use tauri::{
    AppHandle, Emitter, Manager, State, WebviewWindow, WebviewWindowBuilder, WindowEvent,
    menu::{Menu, MenuItem},
    tray::TrayIconBuilder,
};
use windows_pipe::WindowsPipe;
use wire::{DesktopAgent, Fault, Snapshot};

const MAIN_WINDOW: &str = "main";
const TRAY_OPEN: &str = "focus-open";
const TRAY_START: &str = "focus-start";
const TRAY_END: &str = "focus-end";
const TRAY_EXIT: &str = "focus-exit";

#[derive(Clone, Copy, Serialize)]
#[serde(rename_all = "lowercase")]
enum Language {
    En,
    Ru,
}

#[derive(Clone, Copy, Serialize)]
#[serde(rename_all = "camelCase")]
struct UiBootstrap {
    locale: Language,
    synthetic_mode: bool,
}

#[derive(Deserialize)]
struct ShellLabels {
    title: String,
    open: String,
    start: String,
    end: String,
    exit: String,
}

struct DesktopState {
    bootstrap: UiBootstrap,
    agent: DesktopAgent<WindowsPipe>,
    operations: tokio::sync::Mutex<()>,
}

impl DesktopState {
    async fn snapshot(&self) -> Result<Snapshot, Fault> {
        let _operation = self.operations.lock().await;
        self.agent.snapshot().await
    }

    async fn set_study_mode(&self, enabled: bool) -> Result<Snapshot, Fault> {
        let _operation = self.operations.lock().await;
        self.agent.set_study_mode(enabled).await
    }
}

#[tauri::command]
fn ui_bootstrap(state: State<'_, DesktopState>) -> UiBootstrap {
    state.bootstrap
}

#[cfg(any(
    test,
    all(feature = "custom-protocol", not(feature = "synthetic-fixture"))
))]
fn bundled_ui_origin(url: &tauri::Url) -> bool {
    url.scheme() == "https"
        && url.host_str() == Some("tauri.localhost")
        && url.port().is_none()
        && url.username().is_empty()
        && url.password().is_none()
}

fn allow_frontend_operation(window: &WebviewWindow) -> Result<(), Fault> {
    if window.label() != MAIN_WINDOW {
        return Err(Fault::Unavailable);
    }
    #[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
    if !window.url().is_ok_and(|url| bundled_ui_origin(&url)) {
        return Err(Fault::Unavailable);
    }
    // Outside the embedded production build the native endpoint itself is
    // either disabled or synthetic. There is no real-agent dispatch even
    // if Tauri treats the development HTTP origin as local.
    Ok(())
}

#[tauri::command]
async fn agent_snapshot(
    window: WebviewWindow,
    state: State<'_, DesktopState>,
) -> Result<Snapshot, Fault> {
    allow_frontend_operation(&window)?;
    state.snapshot().await
}

#[tauri::command]
async fn set_study_mode(
    window: WebviewWindow,
    state: State<'_, DesktopState>,
    enabled: bool,
) -> Result<Snapshot, Fault> {
    allow_frontend_operation(&window)?;
    state.set_study_mode(enabled).await
}

fn show_main(app: &AppHandle) {
    if let Some(window) = app.get_webview_window(MAIN_WINDOW) {
        let _ = window.show();
        let _ = window.set_focus();
    }
}

fn set_from_tray(app: &AppHandle, enabled: bool) {
    let app = app.clone();
    tauri::async_runtime::spawn(async move {
        let outcome = app.state::<DesktopState>().set_study_mode(enabled).await;
        match outcome {
            Ok(_) => {
                let _ = app.emit_to(MAIN_WINDOW, "tray-session-changed", ());
            }
            Err(fault) => {
                show_main(&app);
                let _ = app.emit_to(MAIN_WINDOW, "tray-session-error", fault);
            }
        }
    });
}

fn current_language() -> Language {
    // SAFETY: GetUserDefaultUILanguage takes no parameters and returns a LANGID.
    let lang_id = unsafe { windows_sys::Win32::Globalization::GetUserDefaultUILanguage() };
    // Primary LANGID 0x19 is Russian. Other locales use English here.
    if lang_id & 0x03ff == 0x19 {
        Language::Ru
    } else {
        Language::En
    }
}

fn main() {
    tauri::Builder::default()
        .invoke_handler(tauri::generate_handler![
            ui_bootstrap,
            agent_snapshot,
            set_study_mode
        ])
        .on_window_event(|window, event| {
            if window.label() == MAIN_WINDOW
                && let WindowEvent::CloseRequested { api, .. } = event
            {
                api.prevent_close();
                let _ = window.hide();
            }
        })
        .setup(|app| {
            let locale = current_language();
            let labels: ShellLabels = serde_json::from_str(match locale {
                Language::En => include_str!("../../src/i18n/en.json"),
                Language::Ru => include_str!("../../src/i18n/ru.json"),
            })?;
            #[cfg(feature = "synthetic-fixture")]
            let endpoint = tauri::async_runtime::block_on(fixture::start())?;
            #[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
            let endpoint = WindowsPipe::Production;
            #[cfg(all(not(feature = "custom-protocol"), not(feature = "synthetic-fixture")))]
            let endpoint = WindowsPipe::Disabled;
            app.manage(DesktopState {
                bootstrap: UiBootstrap {
                    locale,
                    synthetic_mode: cfg!(feature = "synthetic-fixture"),
                },
                agent: DesktopAgent(endpoint),
                operations: tokio::sync::Mutex::new(()),
            });

            let open = MenuItem::with_id(app, TRAY_OPEN, &labels.open, true, None::<&str>)?;
            let start = MenuItem::with_id(app, TRAY_START, &labels.start, true, None::<&str>)?;
            let end = MenuItem::with_id(app, TRAY_END, &labels.end, true, None::<&str>)?;
            let exit = MenuItem::with_id(app, TRAY_EXIT, &labels.exit, true, None::<&str>)?;
            let menu = Menu::with_items(app, &[&open, &start, &end, &exit])?;
            let mut tray = TrayIconBuilder::new().menu(&menu).tooltip(&labels.title);
            if let Some(icon) = app.default_window_icon() {
                tray = tray.icon(icon.clone());
            }
            tray.on_menu_event(|app, event| match event.id().as_ref() {
                TRAY_OPEN => show_main(app),
                TRAY_START => set_from_tray(app, true),
                TRAY_END => set_from_tray(app, false),
                // Deliberately never sends a session command or a service stop.
                TRAY_EXIT => app.exit(0),
                _ => {}
            })
            .build(app)?;

            let config = app
                .config()
                .app
                .windows
                .iter()
                .find(|item| item.label == MAIN_WINDOW)
                .ok_or("main window is missing from the application configuration")?;
            let builder = WebviewWindowBuilder::from_config(app, config)?;
            #[cfg(all(feature = "custom-protocol", not(feature = "synthetic-fixture")))]
            let builder = builder.on_navigation(bundled_ui_origin);
            let window = builder.build()?;
            window.set_title(&labels.title)?;
            window.show()?;
            Ok(())
        })
        .run(tauri::generate_context!())
        .expect("FocusManager could not start");
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn embedded_ui_origin_excludes_loopback_server_and_other_origins() {
        let al = |input| bundled_ui_origin(&tauri::Url::parse(input).unwrap());
        assert!(al("https://tauri.localhost/"));
        assert!(al("https://tauri.localhost/index.html"));
        for url in [
            "http://127.0.0.1:1420/",
            "http://tauri.localhost/",
            "https://tauri.localhost:1420/",
            "https://ipc.localhost/",
            "https://tauri.localhost.example/",
            "https://example.test/",
            "https://developer@tauri.localhost/",
        ] {
            assert!(!al(url), "{url} is not the embedded asset origin");
        }
    }
}
