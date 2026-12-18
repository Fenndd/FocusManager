import type { ProfileDocumentDto, WebsiteRuleDto } from "../../../../contracts/generated/ts/ipc.ts";
import { validateSiteDraft } from "../rules/site-input.ts";
import type { WebsiteRuleDraftRemoval } from "../rules/WebsiteRuleEditor.tsx";

import { profileDraftAccess } from "./profile-draft-access.ts";
import type { ProfileDraftAccess, ProfileSessionObservation } from "./profile-draft-access.ts";
export type { ProfileSessionObservation } from "./profile-draft-access.ts";
export type ProfileWebsiteEditAccess = ProfileDraftAccess;

export function profileWebsiteDraftView(profile: ProfileDocumentDto, observation: ProfileSessionObservation) {
  const access = profileDraftAccess(profile, observation);
  const hostPatterns = profile.sharedRules.websites.map((site) => site.hostPattern);
  return { access, hostPatterns, unrestricted: hostPatterns.length === 0 };
}

export type ProfileWebsiteDraftProposal =
  | { kind: "append"; hostPatterns: readonly string[] }
  | ({ kind: "remove" } & WebsiteRuleDraftRemoval);

/** A one-entry edit to the caller's draft. The result owns its rows. */
export function applyProfileWebsiteDraftProposal(
  profile: ProfileDocumentDto,
  observation: ProfileSessionObservation,
  proposal: ProfileWebsiteDraftProposal,
): WebsiteRuleDto[] | undefined {
  const view = profileWebsiteDraftView(profile, observation);
  if (view.access !== "editable") return undefined;

  const sites = profile.sharedRules.websites;
  if (proposal.kind === "remove") {
    const { index, hostPattern, displayName } = proposal;
    if (!Number.isInteger(index) || index < 0 || index >= sites.length) return undefined;
    const selected = sites[index];
    if (!selected || selected.hostPattern !== hostPattern || selected.displayName !== displayName) return undefined;
    return sites.filter((_, position) => position !== index).map((site) => ({ ...site }));
  }

  const nextPatterns = proposal.hostPatterns;
  if (nextPatterns.length !== sites.length + 1
      || !view.hostPatterns.every((host, index) => host === nextPatterns[index])) return undefined;
  const candidate = nextPatterns.at(-1);
  if (candidate === undefined) return undefined;
  const result = validateSiteDraft(candidate, view.hostPatterns);
  if (result.kind !== "accepted") return undefined;
  return [...sites.map((site) => ({ ...site })), { hostPattern: result.pattern }];
}
