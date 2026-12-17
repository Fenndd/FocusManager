import type { EnforcementState, GetAgentInfoResponse, StudyModeStatusResponse } from "../../../contracts/generated/ts/ipc.ts";
import type { translations } from "./i18n.ts";

export type Fault = "unavailable" | "unauthorized" | "incompatible" | "unsupported" | "invalidResponse" | "operationFailed";
export type Snapshot = { agentInfo: GetAgentInfoResponse; session: StudyModeStatusResponse };
type Labels = keyof typeof translations.en;
export type Category = "applications" | "folders" | "sites";
const unavailableLabels = {
  applications: "blockedApps", folders: "blockedFolders", sites: "blockedSites",
} as const;

export function categoryLabel(category: Category, state: EnforcementState | undefined): Labels {
  switch (state) {
    case "active":
    case "inactive":
    case "helperUnavailable":
      return state;
    case "unavailable":
      return unavailableLabels[category];
    default:
      return "unknown";
  }
}

export function enforcementLabel(value: boolean | undefined): Labels {
  return value === undefined ? "unknown" : value ? "enforced" : "notEnforced";
}

export function sessionLabel(session: StudyModeStatusResponse | undefined): Labels {
  return session === undefined ? "unknown" : session.isEnabled ? "active" : "inactive";
}

export function faultCode(value: unknown): Fault {
  switch (value) {
    case "unavailable":
    case "unauthorized":
    case "incompatible":
    case "unsupported":
    case "invalidResponse":
    case "operationFailed":
      return value;
    default:
      return "operationFailed";
  }
}
