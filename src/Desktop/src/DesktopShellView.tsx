import type { DesktopBootstrapMode } from "./bootstrap-mode.ts";
import { translations } from "./i18n.ts";
import type { Language } from "./i18n.ts";
import { categoryLabel, enforcementLabel, sessionLabel } from "./ui-model.ts";
import type { Category, Fault, Snapshot } from "./ui-model.ts";

const categories = [
  ["applications", "appsLabel"],
  ["folders", "foldersLabel"],
  ["sites", "sitesLabel"],
] as const satisfies readonly (readonly [Category, keyof typeof translations.en])[];

type Props = {
  language: Language;
  mode: DesktopBootstrapMode;
  snapshot?: Snapshot;
  fault?: Fault;
  actionFault?: Fault;
  busy: boolean;
  onSetSession(enabled: boolean): void;
  onRefresh(): void;
};

export function DesktopShellView({ language, mode, snapshot, fault, actionFault, busy, onSetSession, onRefresh }: Props) {
  const t = translations[language];
  const session = mode === "synthetic" || mode === "native" ? snapshot?.session : undefined;
  const agentStatus = busy && !snapshot ? t.checking : fault ? t[fault] : snapshot ? t.connected : t.unknown;
  return (
    <main>
      <header>
        <div className="mark" aria-hidden="true"><span /></div>
        <p className="eyebrow">{t.eyebrow}</p>
        <h1>{t.title}</h1>
        <p>{t.intro}</p>
        {mode === "synthetic" && <p className="notice">{t.syntheticNotice}</p>}
        {mode === "pending" && <p className="notice" role="status">{t.bootstrapPending}</p>}
        {mode === "unavailable" && <p className="notice" role="status">{t.bootstrapUnavailable}</p>}
      </header>
      <section className="card" aria-live="polite">
        <dl>
          <div><dt>{t.agentLabel}</dt><dd>{agentStatus}</dd></div>
          <div><dt>{t.sessionLabel}</dt><dd>{t[sessionLabel(session)]}</dd></div>
        </dl>
        {actionFault && <p className="notice" role="status">{t[actionFault]}</p>}
        <div className="buttons">
          <button type="button" className="primary" disabled={busy || !session}
            onClick={() => { if (!busy && session) onSetSession(!session.isEnabled); }}>
            {session?.isEnabled ? t.end : t.start}
          </button>
          <button type="button" disabled={busy} onClick={onRefresh}>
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
