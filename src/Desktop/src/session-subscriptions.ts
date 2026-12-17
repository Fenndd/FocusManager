type Unlisten = () => void | Promise<void>;
type Listen = () => Promise<Unlisten>;

interface SessionActions {
  refresh(): Promise<void>;
  setSession(enabled: boolean): Promise<void>;
}

/** A corrective startup read must not acquire a newer generation than a pending window write. */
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

/** Keep the prompt snapshot, then reconcile as soon as state-change events can be received. */
export function startSessionSubscriptions(
  listen: { changed: Listen; error: Listen },
  actions: { refresh(): Promise<void>; reconcile(isCurrent: () => boolean): Promise<void> },
): () => void {
  let disposed = false;
  const register = async (subscription: Listen) => subscription();
  const changed = register(listen.changed);
  const errors = register(listen.error);

  // A tray update can happen after this read but before the change listener is active.
  void actions.refresh().catch(() => undefined);
  void changed.then(() => actions.reconcile(() => !disposed)).catch(() => undefined);
  void errors.catch(() => undefined);

  return () => {
    if (disposed) return;
    disposed = true;
    for (const subscription of [changed, errors]) {
      void subscription.then((unlisten) => unlisten()).catch(() => undefined);
    }
  };
}
