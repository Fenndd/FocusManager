import type { ActiveLocalSessionDto, ProfileDocumentDto } from "../../../../contracts/generated/ts/ipc.ts";

export type ProfileSessionObservation =
  | { kind: "known"; sessions: readonly ActiveLocalSessionDto[] }
  | { kind: "unavailable" };

export type ProfileDraftAccess = "editable" | "active" | "unavailable" | "deleted";

export function profileDraftAccess(profile: ProfileDocumentDto, observation: ProfileSessionObservation): ProfileDraftAccess {
  if (profile.sync.deleted) return "deleted";
  if (observation.kind !== "known") return "unavailable";
  return observation.sessions.some((session) => session.profileId === profile.profileId) ? "active" : "editable";
}
