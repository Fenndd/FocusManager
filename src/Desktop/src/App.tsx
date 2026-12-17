import { invoke } from "@tauri-apps/api/core";
import { listen } from "@tauri-apps/api/event";
import { useEffect, useState } from "react";
import { translations } from "./i18n.ts";
import type { Language } from "./i18n.ts";
import { categoryLabel, enforcementLabel, faultCode, sessionLabel } from "./ui-model.ts";
import type { Category, Fault, Snapshot } from "./ui-model.ts";
import { createSessionActions } from "./session-actions.ts";
import { guardSessionWrites, startSessionSubscriptions } from "./session-subscriptions.ts";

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
  const [actions] = useState(() => guardSessionWrites(createSessionActions({
    read: () => invoke<Snapshot>("agent_snapshot"),
    write: (enabled) => invoke<Snapshot>("set_study_mode", { enabled }),
  }, { setBusy, setSnapshot, setFault, setActionFault })));
  const t = translations[language];

  useEffect(() => {
    let disposed = false;
    void invoke<{ locale: Language; syntheticMode: boolean }>("ui_bootstrap").then((value) => {
      if (!disposed) {
        if (value.locale === "en" || value.locale === "ru") setLanguage(value.locale);
        setSyntheticMode(value.syntheticMode);
      }
    }).catch(() => undefined);
    const releaseSubscriptions = startSessionSubscriptions({
      changed: () => listen("tray-session-changed", () => { if (!disposed) { setActionFault(undefined); void actions.refresh(); } }),
      error: () => listen<Fault>("tray-session-error", ({ payload }) => {
        if (!disposed) { setActionFault(faultCode(payload)); void actions.refresh(); }
      }),
    }, actions);
    return () => {
      disposed = true;
      actions.invalidate();
      releaseSubscriptions();
    };
  }, [actions]);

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
            onClick={() => void actions.setSession(!session?.isEnabled)}>
            {session?.isEnabled ? t.end : t.start}
          </button>
          <button type="button" disabled={busy} onClick={() => { setActionFault(undefined); void actions.refresh(); }}>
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
