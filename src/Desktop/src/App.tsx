import { invoke } from "@tauri-apps/api/core";
import { listen, TauriEvent } from "@tauri-apps/api/event";
import { getCurrentWindow } from "@tauri-apps/api/window";
import { useEffect, useRef, useState } from "react";
import { createDesktopBootstrapRecovery } from "./bootstrap-mode.ts";
import type { DesktopBootstrapState } from "./bootstrap-mode.ts";
import { DesktopShellView } from "./DesktopShellView.tsx";
import { translations } from "./i18n.ts";
import type { Fault, Snapshot } from "./ui-model.ts";
import { createSessionActions } from "./session-actions.ts";
import { guardSessionWrites, startSessionSubscriptions } from "./session-subscriptions.ts";

export function App() {
  const [{ language, mode }, setBootstrap] = useState<DesktopBootstrapState>({ language: "en", mode: "pending" });
  const bootstrap = useRef<ReturnType<typeof createDesktopBootstrapRecovery> | null>(null);
  const [snapshot, setSnapshot] = useState<Snapshot>();
  const [fault, setFault] = useState<Fault>();
  const [actionFault, setActionFault] = useState<Fault>();
  const [busy, setBusy] = useState(true);
  const [actions] = useState(() => guardSessionWrites(createSessionActions({
    read: () => invoke<Snapshot>("agent_snapshot"),
    write: (enabled) => invoke<Snapshot>("set_study_mode", { enabled }),
  }, { setBusy, setSnapshot, setFault, setActionFault })));
  const t = translations[language];

  useEffect(() => {
    const recovery = createDesktopBootstrapRecovery(() => invoke<unknown>("ui_bootstrap"), setBootstrap);
    bootstrap.current = recovery;
    void recovery.refreshUnconfirmed();
    const releaseSubscriptions = startSessionSubscriptions({
      focused: (notify) => getCurrentWindow().listen(TauriEvent.WINDOW_FOCUS, () => notify()),
      changed: (notify) => listen("tray-session-changed", () => notify()),
      error: (notify) => listen<unknown>("tray-session-error", ({ payload }) => notify(payload)),
    }, actions, setActionFault);
    return () => {
      recovery.dispose();
      if (bootstrap.current === recovery) bootstrap.current = null;
      actions.invalidate();
      releaseSubscriptions();
    };
  }, [actions]);

  useEffect(() => {
    document.title = t.title;
    document.documentElement.lang = language;
  }, [language, t.title]);

  return <DesktopShellView language={language} mode={mode} snapshot={snapshot} fault={fault} actionFault={actionFault}
    busy={busy} onSetSession={(enabled) => { void actions.setSession(enabled); }}
    onRefresh={() => {
      setActionFault(undefined);
      void bootstrap.current?.refreshUnconfirmed();
      void actions.refresh();
    }} />;
}
