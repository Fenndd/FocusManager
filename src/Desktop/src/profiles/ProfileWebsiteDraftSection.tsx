import type { ProfileDocumentDto, WebsiteRuleDto } from "../../../../contracts/generated/ts/ipc.ts";
import type { Language } from "../i18n.ts";
import en from "../locales/profile-website/en.json" with { type: "json" };
import ru from "../locales/profile-website/ru.json" with { type: "json" };
import { WebsiteRuleEditor } from "../rules/WebsiteRuleEditor.tsx";
import { applyProfileWebsiteDraftProposal, profileWebsiteDraftView } from "./profile-website-draft.ts";
import type { ProfileSessionObservation, ProfileWebsiteDraftProposal } from "./profile-website-draft.ts";

const labels = { en, ru } satisfies Record<Language, Record<keyof typeof en, string>>;

type ProfileWebsiteDraftSectionProps = {
  language: Language;
  profile: ProfileDocumentDto;
  sessions: ProfileSessionObservation;
  onWebsiteDraftChange: (profileId: string, rules: readonly WebsiteRuleDto[]) => void;
};

/** A controlled, website-only draft section. The caller decides if or when to save. */
export function ProfileWebsiteDraftSection({ language, profile, sessions, onWebsiteDraftChange }: ProfileWebsiteDraftSectionProps) {
  const t = labels[language];
  const view = profileWebsiteDraftView(profile, sessions);

  function apply(proposal: ProfileWebsiteDraftProposal) {
    const rules = applyProfileWebsiteDraftProposal(profile, sessions, proposal);
    if (rules !== undefined) onWebsiteDraftChange(profile.profileId, rules);
  }

  return (
    <div>
      {view.access !== "editable" && <p>{t[view.access]}</p>}
      <WebsiteRuleEditor
        key={JSON.stringify([profile.profileId, view.access])}
        language={language}
        rules={view.hostPatterns}
        editable={view.access === "editable"}
        displayNameAt={(index) => profile.sharedRules.websites[index]?.displayName}
        onDraftChange={(hostPatterns) => apply({ kind: "append", hostPatterns })}
        onDraftRemove={(removal) => apply({ ...removal, kind: "remove" })}
      />
      {view.unrestricted && <p role="status">{t.emptyWebsitesUnrestricted}</p>}
    </div>
  );
}
