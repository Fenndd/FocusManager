import { useId, useState } from "react";
import type { Language } from "../i18n.ts";
import { validateSiteDraft } from "./site-input.ts";
import { websiteRuleLabels } from "./website-rule-labels.ts";

export type WebsiteRuleDraftRemoval = {
  index: number;
  hostPattern: string;
  displayName?: string;
};

type WebsiteRuleEditorProps = {
  language: Language;
  rules: readonly string[];
  editable: boolean;
  onDraftChange: (rules: string[]) => void;
  displayNameAt?: (index: number) => string | undefined;
  onDraftRemove?: (removal: WebsiteRuleDraftRemoval) => void;
};

/**
 * Controlled editor for the caller's draft; never saves or contacts the agent.
 * When switching between profiles, key this editor by the caller's profile ID.
 */
export function WebsiteRuleEditor({ language, rules, editable, onDraftChange, displayNameAt, onDraftRemove }: WebsiteRuleEditorProps) {
  const t = websiteRuleLabels[language];
  const id = useId();
  const [input, setInput] = useState("");
  const [error, setError] = useState<"invalid" | "duplicate">();

  function add() {
    if (!editable) return;
    const result = validateSiteDraft(input, rules);
    if (result.kind !== "accepted") {
      setError(result.kind);
      return;
    }
    onDraftChange([...rules, result.pattern]);
    setInput("");
    setError(undefined);
  }

  return (
    <section aria-labelledby={`${id}-heading`}>
      <h2 id={`${id}-heading`}>{t.title}</h2>
      {!editable && <p>{t.readOnly}</p>}
      {rules.length === 0 ? <p>{t.empty}</p> : (
        <ul>
          {rules.map((rule, index) => {
            const displayName = displayNameAt?.(index);
            const name = displayName?.trim();
            const label = name && name !== rule ? `${name} (${rule})` : rule;
            return (
              <li key={JSON.stringify([rule, index])}>
                <span>{label}</span>{" "}
                {editable && <button type="button" aria-label={`${t.remove}: ${label}`}
                  onClick={() => {
                    if (!editable) return;
                    if (onDraftRemove) onDraftRemove({ index, hostPattern: rule, displayName });
                    else onDraftChange(rules.filter((_, i) => i !== index));
                    setError(undefined);
                  }}>
                  {t.remove}
                </button>}
              </li>
            );
          })}
        </ul>
      )}
      {editable && (
        <>
          <label htmlFor={`${id}-input`}>{t.input}</label>{" "}
          <input id={`${id}-input`} type="text" value={input} spellCheck={false} autoComplete="off"
            aria-invalid={Boolean(error)} aria-describedby={`${id}-hint${error ? ` ${id}-error` : ""}`}
            onChange={(event) => { setInput(event.currentTarget.value); setError(undefined); }}
            onKeyDown={(event) => {
              if (event.key === "Enter" && !event.nativeEvent.isComposing) {
                event.preventDefault();
                add();
              }
            }} />{" "}
          <button type="button" onClick={add}>{t.add}</button>
          <p id={`${id}-hint`}>{t.hint}</p>
          {error && <p id={`${id}-error`} role="alert">{t[error]}</p>}
        </>
      )}
    </section>
  );
}
