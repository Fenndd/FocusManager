import assert from "node:assert/strict";
import test from "node:test";
import { createSessionActions } from "../src/session-actions.ts";

const snapshot = (enabled) => ({
  agentInfo: {
    agentVersion: "fixture",
    minProtocolVersion: 1,
    maxProtocolVersion: 1,
    platform: "windows",
    capabilities: ["studyMode"],
  },
  session: { isEnabled: enabled },
});

function fixture(port, initial) {
  const view = { busy: false, snapshot: initial, fault: undefined, actionFault: undefined };
  const actions = createSessionActions(port, {
    setBusy: (busy) => { view.busy = busy; },
    setSnapshot: (current) => { view.snapshot = current; },
    setFault: (fault) => { view.fault = fault; },
    setActionFault: (fault) => { view.actionFault = fault; },
  });
  return { view, actions };
}

test("a late window read cannot replace the state from a newer tray refresh", async () => {
  const windowRead = Promise.withResolvers();
  const trayRead = Promise.withResolvers();
  const reads = [windowRead.promise, trayRead.promise];
  const { view, actions } = fixture({ read: () => reads.shift() });

  const initial = actions.refresh();
  const afterTrayChange = actions.refresh();
  assert.equal(view.busy, true);

  const latest = snapshot(true);
  trayRead.resolve(latest);
  await afterTrayChange;
  assert.equal(view.snapshot, latest);
  assert.equal(view.busy, false);

  windowRead.resolve(snapshot(false));
  await initial;
  assert.equal(view.snapshot, latest, "stale window completion must not replace the tray result");
  assert.equal(view.busy, false);
  assert.equal(view.fault, undefined);
});

test("an older failed tray refresh does not clear busy or replace a newer action", async () => {
  const trayRead = Promise.withResolvers();
  const action = Promise.withResolvers();
  const cached = snapshot(false);
  const { view, actions } = fixture({ read: () => trayRead.promise, write: () => action.promise }, cached);

  const trayRefresh = actions.refresh();
  const start = actions.setSession(true);
  trayRead.reject("unauthorized");
  await trayRefresh;
  assert.equal(view.snapshot, cached);
  assert.equal(view.fault, undefined);
  assert.equal(view.actionFault, undefined);
  assert.equal(view.busy, true, "stale failure must not clear a newer request's busy state");

  const latest = snapshot(true);
  action.resolve(latest);
  await start;
  assert.equal(view.snapshot, latest);
  assert.equal(view.busy, false);
});

test("a command that applied but lost its reply is read back once without retrying the write", async () => {
  const readStarted = Promise.withResolvers();
  const readReply = Promise.withResolvers();
  const calls = [];
  let applied = snapshot(false);
  const { view, actions } = fixture({
    write: async (enabled) => {
      calls.push(["write", enabled]);
      applied = snapshot(enabled);
      throw "unavailable";
    },
    read: () => {
      calls.push(["read"]);
      readStarted.resolve();
      return readReply.promise;
    },
  }, applied);

  const change = actions.setSession(true);
  const readBegan = await Promise.race([
    readStarted.promise.then(() => true),
    change.then(() => false),
  ]);
  assert.equal(readBegan, true, "write failure completed before its read-back");
  assert.equal(view.snapshot.session.isEnabled, false);
  assert.equal(view.actionFault, "unavailable");
  assert.equal(view.busy, true);

  readReply.resolve(applied);
  await change;
  assert.deepEqual(calls, [["write", true], ["read"]]);
  assert.equal(view.snapshot.session.isEnabled, true);
  assert.equal(view.actionFault, "unavailable", "the read-back does not rewrite the action outcome");
  assert.equal(view.fault, undefined);
  assert.equal(view.busy, false);
});

test("disposing the request scope drops a pending action failure and does not start a read", async () => {
  const action = Promise.withResolvers();
  const cached = snapshot(true);
  const { view, actions } = fixture({
    write: () => action.promise,
    read: () => assert.fail("invalidated action must not read back"),
  }, cached);
  const end = actions.setSession(false);
  actions.invalidate();
  action.reject("unavailable");
  await end;
  assert.equal(view.snapshot, cached);
  assert.equal(view.actionFault, undefined);
  assert.equal(view.fault, undefined);
});
