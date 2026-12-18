import type { DefaultExceptionDto, DesktopFolderRuleDto, ProfileDocumentDto } from "../../../../contracts/generated/ts/ipc.ts";
import type { Language } from "../i18n.ts";
import { FolderRuleEditor } from "../rules/FolderRuleEditor.tsx";
import { profileDraftAccess } from "./profile-draft-access.ts";
import type { ProfileSessionObservation } from "./profile-draft-access.ts";

type Props = {
  language: Language;
  profile: ProfileDocumentDto;
  sessions: ProfileSessionObservation;
  defaults: readonly DefaultExceptionDto[] | null;
  onFolderDraftChange: (profileId: string, folders: readonly DesktopFolderRuleDto[]) => void;
};

export function ProfileFolderDraftSection({ language, profile, sessions, defaults, onFolderDraftChange }: Props) {
  return <FolderRuleEditor language={language} rules={profile.platformRules.windows?.folders ?? []}
    defaults={defaults} access={profileDraftAccess(profile, sessions)}
    onDraftChange={(rules) => onFolderDraftChange(profile.profileId, rules)}/>;
}
