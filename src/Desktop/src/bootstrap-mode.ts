import type { Language } from "./i18n.ts";

type ConfirmedMode = "synthetic" | "native";
export type DesktopBootstrapMode = "pending" | "unavailable" | ConfirmedMode;
export type DesktopBootstrapState = { mode: DesktopBootstrapMode; language: Language };

/** Only an explicit native bootstrap response may identify this window's mode. */
export function decodeDesktopBootstrap(value: unknown): { mode: ConfirmedMode; language: Language } | undefined {
  if (typeof value !== "object" || value === null || Array.isArray(value)
      || !("locale" in value) || !("syntheticMode" in value)
      || !Object.hasOwn(value, "locale") || !Object.hasOwn(value, "syntheticMode")) return undefined;
  const { locale, syntheticMode } = value;
  if ((locale !== "en" && locale !== "ru") || typeof syntheticMode !== "boolean") return undefined;
  return { mode: syntheticMode ? "synthetic" : "native", language: locale };
}

/** One request at startup, then explicit refresh retries only until authority is confirmed. */
export function createDesktopBootstrapRecovery(read: () => Promise<unknown>, show: (state: DesktopBootstrapState) => void) {
  let disposed = false;
  let confirmed = false;
  let pending: Promise<void> | undefined;

  function finish(value: unknown): void {
    if (disposed) return;
    const next = decodeDesktopBootstrap(value);
    if (next !== undefined) confirmed = true;
    show(next ?? { language: "en", mode: "unavailable" });
  }

  return {
    refreshUnconfirmed() {
      if (disposed || confirmed) return;
      if (pending !== undefined) return pending;
      pending = Promise.resolve().then(() => !disposed ? read() : undefined)
        .then(finish, () => finish(undefined)).finally(() => { pending = undefined; });
      show({ language: "en", mode: "pending" });
      return pending;
    },
    dispose() { disposed = true; },
  };
}
