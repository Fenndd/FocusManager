import { invoke } from "@tauri-apps/api/core";
import { listen } from "@tauri-apps/api/event";
import { useEffect, useRef, useState } from "react";
import { translations } from "./i18n.ts";
import type { Language } from "./i18n.ts";
import { categoryLabel, enforcementLabel, faultCode, sessionLabel } from "./ui-model.ts";
import type { Category, Fault, Snapshot } from "./ui-model.ts";

const categories = [
  ["applications", "appsLabel"],
  ["folders", "foldersLabel"],
  ["sites", "sitesLabel"],
] as const satisfies readonly (readonly [Category, keyof typeof translations.en])[];

export function App() {
  const [language, setLanguage] = useState<Language>("en");
  const [syntheticMode, setSyntheticMode] = useState(false);
  const [snapshot, setSnapshot] = useState<Snapshot>();
  const [fault, setFault] = useState<Fault>();
  const [actionFault, setActionFault] = useState<Fault>();
  const [busy, setBusy] = useState(true);
  // Tray and window operations may overlap; stale completions must not overwrite newer state.
  const request = useRef(0);
  const t = translations[language];

  async function refresh() {
    const id = ++request.current;
    setBusy(true);
    try {
      const current = await invoke<Snapshot>("agent_snapshot");
      if (id !== request.current) return;
      setSnapshot(current);
      setFault(undefined);
    } catch (error) {
      if (id !== request.current) return;
      setSnapshot(undefined);
      setFault(faultCode(error));
    } finally {
      if (id === request.current) setBusy(false);
    }
  }

  async function setSession(enabled: boolean) {
    const id = ++request.current;
    setBusy(true);
    setActionFault(undefined);
    try {
      const current = await invoke<Snapshot>("set_study_mode", { enabled });
      if (id !== request.current) return;
      setSnapshot(current);
      setFault(undefined);
    } catch (error) {
      if (id !== request.current) return;
      setActionFault(faultCode(error));
      // A transport failure can occur after the change was applied; do not keep guessing the state.
      await refresh();
    } finally {
      if (id === request.current) setBusy(false);
    }
  }

  useEffect(() => {
    let disposed = false;
    void invoke<{ locale: Language; syntheticMode: boolean }>("ui_bootstrap").then((value) => {
      if (!disposed) {
        if (value.locale === "en" || value.locale === "ru") setLanguage(value.locale);
        setSyntheticMode(value.syntheticMode);
      }
    }).catch(() => undefined);
    const subscriptions = [
      listen("tray-session-changed", () => { if (!disposed) { setActionFault(undefined); void refresh(); } }),
      listen<Fault>("tray-session-error", ({ payload }) => {
        if (!disposed) { setActionFault(faultCode(payload)); void refresh(); }
      }),
    ];
    for (const subscription of subscriptions) void subscription.catch(() => undefined);
    void refresh();
    return () => {
      disposed = true;
      request.current++;
      for (const subscription of subscriptions) {
        void subscription.then((unlisten) => unlisten()).catch(() => undefined);
      }
    };
  }, []);

  useEffect(() => {
    document.title = t.title;
    document.documentElement.lang = language;
  }, [language, t.title]);

  const session = snapshot?.session;
  const agentStatus = busy && !snapshot ? t.checking : fault ? t[fault] : snapshot ? t.connected : t.unknown;

  return (
    <main>
      <header>
        <div className="mark" aria-hidden="true"><span /></div>
        <p className="eyebrow">{t.eyebrow}</p>
        <h1>{t.title}</h1>
        <p>{t.intro}</p>
        {syntheticMode && <p className="notice">{t.syntheticNotice}</p>}
      </header>
      <section className="card" aria-live="polite">
        <dl>
          <div><dt>{t.agentLabel}</dt><dd>{agentStatus}</dd></div>
          <div><dt>{t.sessionLabel}</dt><dd>{t[sessionLabel(session)]}</dd></div>
        </dl>
        {actionFault && <p className="notice" role="status">{t[actionFault]}</p>}
        <div className="buttons">
          <button type="button" className="primary" disabled={busy || !session}
            onClick={() => void setSession(!session?.isEnabled)}>
            {session?.isEnabled ? t.end : t.start}
          </button>
          <button type="button" disabled={busy} onClick={() => { setActionFault(undefined); void refresh(); }}>
            {t.refresh}
          </button>
        </div>
      </section>
      <section className="card secondary">
        <h2>{t.enforcementTitle}</h2>
        <dl>
          <div><dt>{t.callerLabel}</dt><dd>{t[enforcementLabel(session?.sessionEnforced)]}</dd></div>
          {categories.map(([category, label]) => (
            <div key={category}><dt>{t[label]}</dt><dd>{t[categoryLabel(category, session?.[category])]}</dd></div>
          ))}
        </dl>
      </section>
    </main>
  );
}
