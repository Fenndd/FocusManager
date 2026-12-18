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
  let observation = 0;
  // A return to this window invalidates observations made before focus was
  // restored, but must not discard an outstanding command's own error.
  function forgetSnapshot() {
    observation++;
    view.setBusy(true);
    view.setSnapshot(undefined);
    view.setFault(undefined);
  }

  async function refresh() {
    const id = ++request;
    const epoch = observation;
    view.setBusy(true);
    try {
      const current = await port.read();
      if (id !== request || epoch !== observation) return;
      view.setSnapshot(current);
      view.setFault(undefined);
    } catch (error) {
      if (id !== request || epoch !== observation) return;
      view.setSnapshot(undefined);
      view.setFault(faultCode(error));
    } finally {
      if (id === request && epoch === observation) view.setBusy(false);
    }
  }

  async function setSession(enabled: boolean) {
    const id = ++request;
    const epoch = observation;
    view.setBusy(true);
    view.setActionFault(undefined);
    try {
      const current = await port.write(enabled);
      if (id !== request || epoch !== observation) return;
      view.setSnapshot(current);
      view.setFault(undefined);
    } catch (error) {
      if (id !== request) return;
      view.setActionFault(faultCode(error));
      // A transport failure can occur after the change was applied; do not keep guessing the state.
      await refresh();
    } finally {
      if (id === request && epoch === observation) view.setBusy(false);
    }
  }

  return {
    refresh,
    forgetSnapshot,
    setSession,
    invalidate() { request++; },
  };
}
