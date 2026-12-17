import { faultCode } from "./ui-model.ts";
import type { Fault, Snapshot } from "./ui-model.ts";

interface SessionPort {
  read(): Promise<Snapshot>;
  write(enabled: boolean): Promise<Snapshot>;
}

interface SessionView {
  setBusy(busy: boolean): void;
  setSnapshot(snapshot: Snapshot | undefined): void;
  setFault(fault: Fault | undefined): void;
  setActionFault(fault: Fault | undefined): void;
}

/** Window and tray events share one request generation. This does not start or connect a transport. */
export function createSessionActions(port: SessionPort, view: SessionView) {
  let request = 0;

  async function refresh() {
    const id = ++request;
    view.setBusy(true);
    try {
      const current = await port.read();
      if (id !== request) return;
      view.setSnapshot(current);
      view.setFault(undefined);
    } catch (error) {
      if (id !== request) return;
      view.setSnapshot(undefined);
      view.setFault(faultCode(error));
    } finally {
      if (id === request) view.setBusy(false);
    }
  }

  async function setSession(enabled: boolean) {
    const id = ++request;
    view.setBusy(true);
    view.setActionFault(undefined);
    try {
      const current = await port.write(enabled);
      if (id !== request) return;
      view.setSnapshot(current);
      view.setFault(undefined);
    } catch (error) {
      if (id !== request) return;
      view.setActionFault(faultCode(error));
      // A transport failure can occur after the change was applied; do not keep guessing the state.
      await refresh();
    } finally {
      if (id === request) view.setBusy(false);
    }
  }

  return {
    refresh,
    setSession,
    invalidate() { request++; },
  };
}
