import { faultCode } from "./ui-model.ts";
import type { Fault } from "./ui-model.ts";

type Unlisten = () => void | Promise<void>;
type Listen<Payload> = (notify: (payload: Payload) => void) => Promise<Unlisten>;

interface SessionActions {
  refresh(): Promise<void>;
  setSession(enabled: boolean): Promise<void>;
}

/** An automatic tray read must not acquire a newer generation than a pending window write. */
export function guardSessionWrites<T extends SessionActions>(actions: T) {
  const pendingWrites = new Set<Promise<void>>();

  return {
    ...actions,
    setSession(enabled: boolean) {
      const write = actions.setSession(enabled);
      pendingWrites.add(write);
      return write.finally(() => { pendingWrites.delete(write); });
    },
    async reconcile(isCurrent: () => boolean) {
      while (isCurrent()) {
        if (pendingWrites.size === 0) {
          await actions.refresh();
          return;
        }
        await Promise.allSettled(pendingWrites);
      }
    },
  };
}

/** Keep the prompt snapshot and serialize tray reconciliation behind in-flight window writes. */
export function startSessionSubscriptions(
  listen: { changed: Listen<void>; error: Listen<unknown>; focused: Listen<void> },
  actions: { refresh(): Promise<void>; forgetSnapshot(): void; reconcile(isCurrent: () => boolean): Promise<void> },
  setTrayFault: (fault: Fault | undefined) => void,
): () => void {
  let disposed = false;
  const register = async (subscription: () => Promise<Unlisten>) => subscription();
  const reconcile = () => actions.reconcile(() => !disposed);

  function fromTray(fault: Fault | undefined) {
    if (disposed) return;
    setTrayFault(fault);
    // Delivery can lag behind the tray operation. A direct refresh here could
    // supersede the pending window command's own response or error.
    void reconcile().catch(() => undefined);
  }

  // Closing this window hides rather than unmounts it. A snapshot from the
  // last visit is not authority for the session on return. Do not start a
  // second command, or let focus bursts queue unbounded reconciliation reads.
  let readingOnReturn = false;
  let newerReturn = false;
  async function onReturn() {
    if (disposed) return;
    actions.forgetSnapshot();
    if (readingOnReturn) {
      newerReturn = true;
      return;
    }
    readingOnReturn = true;
    try {
      do {
        newerReturn = false;
        await reconcile();
      } while (!disposed && newerReturn);
    } finally {
      readingOnReturn = false;
    }
  }
  const focused = register(() => listen.focused(() => { void onReturn().catch(() => undefined); }));
  void focused.catch(() => undefined);
  const changed = register(() => listen.changed(() => fromTray(undefined)));
  const errors = register(() => listen.error((payload) => fromTray(faultCode(payload))));

  // A tray update can happen after this read but before the change listener is active.
  void actions.refresh().catch(() => undefined);
  void changed.then(reconcile).catch(() => undefined);
  void errors.catch(() => undefined);

  return () => {
    if (disposed) return;
    disposed = true;
    for (const subscription of [focused, changed, errors]) {
      void subscription.then((unlisten) => unlisten()).catch(() => undefined);
    }
  };
}
