import assert from "node:assert/strict";
import { setImmediate } from "node:timers/promises";
import test from "node:test";
import { createSessionActions } from "../src/session-actions.ts";
import { guardSessionWrites, startSessionSubscriptions } from "../src/session-subscriptions.ts";

const turn = () => setImmediate();
const snap = (enabled) => ({ session: { isEnabled: enabled } });
function shell(read, write = () => { throw Error("unexpected write"); }) {
  let visible, fault, actionFault, busy, onFocus;
  let reads = 0, writes = 0, unlistened = 0;
  const actions = guardSessionWrites(createSessionActions({
    read: () => read(++reads), write: (enabled) => { writes++; return write(enabled); },
  }, {
    setSnapshot: (v) => { visible = v?.session.isEnabled; }, setFault: (v) => { fault = v; },
    setActionFault: (v) => { actionFault = v; }, setBusy: (v) => { busy = v; },
  }));
  const idle = () => new Promise(() => {});
  const release = startSessionSubscriptions({
    changed: idle, error: idle,
    focused: (cb) => { onFocus = cb; return Promise.resolve(() => { unlistened++; }); },
  }, actions, (v) => { actionFault = v; });
  return { actions, focus: () => onFocus?.(), dispose: () => { actions.invalidate(); release(); },
    state: () => ({ visible, fault, actionFault, busy, reads, writes, unlistened }) };
}

test("returning to the already-mounted window withholds its stale session until a new snapshot settles", async () => {
  const reading = Promise.withResolvers();
  const ui = shell((n) => n === 1 ? Promise.resolve(snap(true)) : reading.promise);
  await turn();
  assert.equal(ui.state().visible, true);
  ui.focus();
  assert.equal(ui.state().visible, undefined, "hidden-window snapshot cannot represent current state");
  assert.equal(ui.state().busy, true);
  reading.reject("unavailable");
  await turn();
  assert.deepEqual([ui.state().visible, ui.state().fault, ui.state().reads, ui.state().writes], [undefined,"unavailable",2,0]);
  ui.dispose();
});

test("focus during a window action waits for it, preserves its failure and does not send another command", async () => {
  const write = Promise.withResolvers();
  const postFocus = Promise.withResolvers();
  const ui = shell((n) => n === 1 ? Promise.resolve(snap(false)) : postFocus.promise, () => write.promise);
  await turn();
  const command = ui.actions.setSession(true);
  ui.focus();
  assert.equal(ui.state().visible, undefined);
  assert.equal(ui.state().reads, 1, "do not supersede the pending window command's own response");
  write.reject("unauthorized");
  await turn();
  assert.equal(ui.state().actionFault, "unauthorized");
  postFocus.resolve(snap(false));
  await command; await turn();
  assert.deepEqual([ui.state().visible, ui.state().actionFault, ui.state().writes], [false,"unauthorized",1]);
  ui.dispose();
});

test("later returns discard earlier reads, coalesce a pending burst and unsubscribe on disposal", async () => {
  const firstReturn = Promise.withResolvers();
  const latest = Promise.withResolvers();
  const ui = shell((n) => n === 1 ? Promise.resolve(snap(false)) : n === 2 ? firstReturn.promise : latest.promise);
  await turn();
  ui.focus(); ui.focus(); ui.focus();
  assert.equal(ui.state().reads, 2);
  firstReturn.resolve(snap(true));
  await turn();
  assert.equal(ui.state().visible, undefined, "stale captured response must not re-enable the control");
  assert.equal(ui.state().reads, 3, "at most one trailing read for a focus burst");
  latest.resolve(snap(false));
  await turn();
  assert.equal(ui.state().visible, false);
  ui.dispose();
  await turn(); ui.focus(); await turn();
  assert.equal(ui.state().unlistened, 1);
  assert.equal(ui.state().reads, 3);
});