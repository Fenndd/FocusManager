import assert from "node:assert/strict";
import { setImmediate } from "node:timers/promises";
import test from "node:test";
import { createSessionActions } from "../src/session-actions.ts";
import { guardSessionWrites, startSessionSubscriptions } from "../src/session-subscriptions.ts";

const snapshot = (enabled) => ({ session: { isEnabled: enabled } });

function fixture(readSnapshot, writeSnapshot) {
  let actual = false;
  let visible;
  let reads = 0;
  let delivered = 0;
  let disposed = false;
  const requested = [];
  const unlistened = [];
  const listeners = new Map();
  const pending = new Map();
  const actions = guardSessionWrites(createSessionActions({
    read: () => {
      reads++;
      const captured = snapshot(actual);
      return readSnapshot ? readSnapshot(reads, captured) : Promise.resolve(captured);
    },
    write(enabled) {
      assert(writeSnapshot, "Only the explicit fixture-window action may write");
      return writeSnapshot(enabled, () => { actual = enabled; });
    },
  }, {
    setBusy() {},
    setSnapshot(value) { visible = value?.session.isEnabled; },
    setFault() {},
    setActionFault() {},
  }));

  function subscribe(name) {
    requested.push(name);
    const gate = Promise.withResolvers();
    pending.set(name, gate);
    return gate.promise;
  }

  const release = startSessionSubscriptions({
    changed: () => subscribe("changed"),
    error: () => subscribe("error"),
  }, actions);
  return {
    requested,
    unlistened,
    setSession: actions.setSession,
    refresh: actions.refresh,
    resolve(name) {
      listeners.set(name, () => { if (!disposed) void actions.refresh(); });
      pending.get(name).resolve(() => {
        listeners.delete(name);
        unlistened.push(name);
      });
    },
    reject(name) { pending.get(name).reject(Error("Fixture listener registration failed")); },
    changeFromTray(enabled) {
      actual = enabled;
      const handler = listeners.get("changed");
      if (handler) {
        delivered++;
        handler();
      }
    },
    state: () => ({ actual, visible, reads, delivered }),
    dispose() {
      disposed = true;
      actions.invalidate();
      release();
    },
  };
}

test("a tray update lost before listener registration is recovered by the second snapshot", async () => {
  const view = fixture();
  await setImmediate();
  assert.deepEqual(view.requested, ["changed", "error"]);
  assert.deepEqual(view.state(), { actual: false, visible: false, reads: 1, delivered: 0 });

  view.changeFromTray(true);
  view.resolve("error");
  await setImmediate();
  assert.deepEqual(view.state(), { actual: true, visible: false, reads: 1, delivered: 0 });
  view.resolve("changed");
  await setImmediate();

  assert.deepEqual(view.state(), { actual: true, visible: true, reads: 2, delivered: 0 });
  view.dispose();
  await setImmediate();
  assert.deepEqual(view.unlistened, ["changed", "error"]);
});

test("a rejected listener does not prevent reconciliation or block the remaining listener", async () => {
  const view = fixture();
  await setImmediate();

  view.changeFromTray(true);
  view.resolve("changed");
  view.reject("error");
  await setImmediate();
  assert.deepEqual(view.state(), { actual: true, visible: true, reads: 2, delivered: 0 });

  view.changeFromTray(false);
  await setImmediate();
  assert.deepEqual(view.state(), { actual: false, visible: false, reads: 3, delivered: 1 });
  view.dispose();
  await setImmediate();
  assert.deepEqual(view.unlistened, ["changed"]);
});

test("a permanently pending error subscription cannot delay correction of a missed tray update", async () => {
  const view = fixture();
  await setImmediate();

  view.changeFromTray(true);
  view.resolve("changed");
  await setImmediate();
  assert.deepEqual(view.state(), { actual: true, visible: true, reads: 2, delivered: 0 });

  view.changeFromTray(false);
  await setImmediate();
  assert.deepEqual(view.state(), { actual: false, visible: false, reads: 3, delivered: 1 });
  view.dispose();
  await setImmediate();
  assert.deepEqual(view.unlistened, ["changed"]);
  // This fixture never resolves or rejects the error listener.
});

test("a rejected change subscription keeps the eager and manual reads without automatic retries", async () => {
  const view = fixture();
  await setImmediate();
  assert.deepEqual(view.state(), { actual: false, visible: false, reads: 1, delivered: 0 });

  view.changeFromTray(true);
  view.reject("changed");
  view.resolve("error");
  await setImmediate();
  assert.deepEqual(view.state(), { actual: true, visible: false, reads: 1, delivered: 0 });

  await view.refresh();
  assert.deepEqual(view.state(), { actual: true, visible: true, reads: 2, delivered: 0 });
  view.dispose();
  await setImmediate();
  assert.deepEqual(view.unlistened, ["error"]);
});

test("an older first snapshot cannot overwrite the result of listener reconciliation", async () => {
  const first = Promise.withResolvers();
  let original;
  const view = fixture((read, captured) => {
    if (read !== 1) return Promise.resolve(captured);
    original = captured;
    return first.promise;
  });

  view.changeFromTray(true);
  view.resolve("changed");
  view.resolve("error");
  await setImmediate();
  assert.deepEqual(view.state(), { actual: true, visible: true, reads: 2, delivered: 0 });

  first.resolve(original);
  await setImmediate();
  assert.deepEqual(view.state(), { actual: true, visible: true, reads: 2, delivered: 0 });
  view.dispose();
});

test("disposing a window suppresses reconciliation and removes late listeners once", async () => {
  const view = fixture();
  view.resolve("changed");
  view.dispose();
  view.dispose();
  view.resolve("error");
  await setImmediate();

  assert.deepEqual(view.state(), { actual: false, visible: undefined, reads: 1, delivered: 0 });
  assert.deepEqual(view.unlistened, ["changed", "error"]);
});

test("reconciliation waits for a pending window action rather than hiding or replaying it", async () => {
  const reply = Promise.withResolvers();
  let writes = 0;
  let apply;
  const view = fixture(undefined, (enabled, setActual) => {
    assert.equal(enabled, true);
    writes++;
    apply = setActual;
    return reply.promise;
  });
  await setImmediate();

  const command = view.setSession(true);
  view.resolve("changed");
  view.resolve("error");
  await setImmediate();
  assert.deepEqual(view.state(), { actual: false, visible: false, reads: 1, delivered: 0 });

  apply();
  reply.resolve(snapshot(true));
  await command;
  await setImmediate();
  assert.deepEqual(view.state(), { actual: true, visible: true, reads: 2, delivered: 0 });
  assert.equal(writes, 1);
  view.dispose();
});
