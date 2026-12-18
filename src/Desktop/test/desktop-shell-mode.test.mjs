import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { registerHooks } from "node:module";
import test from "node:test";
import { Children, isValidElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import ts from "typescript";
import { translations } from "../src/i18n.ts";
import { createDesktopBootstrapRecovery, decodeDesktopBootstrap } from "../src/bootstrap-mode.ts";

const viewPath = "../src/DesktopShellView.tsx";
const viewUrl = new URL(viewPath, import.meta.url).href;
registerHooks({ load(url, context, next) {
  if (url !== viewUrl) return next(url, context);
  return { format: "module", source: ts.transpileModule(readFileSync(new URL(url), "utf8"), {
    compilerOptions: { jsx: ts.JsxEmit.ReactJSX, target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext },
  }).outputText, shortCircuit: true };
} });
const { DesktopShellView } = await import(viewPath);

function find(tree, type) {
  if (!isValidElement(tree)) return [];
  return [...(tree.type === type ? [tree] : []), ...Children.toArray(tree.props.children).flatMap((child) => find(child, type))];
}

function mount(mode, overrides = {}) {
  const actions = [];
  const snapshot = { session: { isEnabled: true, sessionEnforced: true,
    applications: "active", folders: "active", sites: "active" } };
  const tree = DesktopShellView({ language: "en", mode, busy: false, snapshot,
    onSetSession: (enabled) => actions.push(enabled), onRefresh: () => actions.push("refresh"), ...overrides });
  const [toggle, refresh] = find(tree, "button");
  const statuses = find(tree, "dd").map(({ props }) => props.children);
  return { actions, toggle: toggle.props, refresh: refresh.props, statuses, markup: renderToStaticMarkup(tree) };
}

test("bootstrap authority is an explicit boolean with an accepted locale, not guessed from a snapshot", () => {
  for (const invalid of [undefined, null, [], {}, { locale: "en" }, { syntheticMode: false },
    { locale: "en", syntheticMode: "false" }, { locale: "xx", syntheticMode: false },
    Object.create({ locale: "en", syntheticMode: false }), { session: { isEnabled: true } }]) {
    assert.equal(decodeDesktopBootstrap(invalid), undefined);
  }
  assert.deepEqual(decodeDesktopBootstrap({ locale: "en", syntheticMode: false }), { language: "en", mode: "native" });
  assert.deepEqual(decodeDesktopBootstrap({ locale: "ru", syntheticMode: true }), { language: "ru", mode: "synthetic" });
});

test("unconfirmed desktop mode withholds early session data and commands but preserves diagnostics", () => {
  for (const language of ["en", "ru"]) {
    const t = translations[language];
    for (const [mode, label] of [["pending", "bootstrapPending"], ["unavailable", "bootstrapUnavailable"]]) {
      const shown = mount(mode, { language });
      assert.deepEqual(shown.statuses, [t.connected, t.unknown, t.unknown, t.unknown, t.unknown, t.unknown]);
      assert.ok(shown.markup.includes(t[label]), "unknown mode has a truthful localized explanation");
      assert.ok(!shown.markup.includes(t.syntheticNotice), "no unconfirmed mode is labelled test or live");
      assert.equal(shown.toggle.disabled, true);
      shown.toggle.onClick();
      assert.equal(shown.refresh.disabled, false);
      shown.refresh.onClick();
      shown.toggle.onClick();
      assert.deepEqual(shown.actions, ["refresh"], "refresh does not unlock setting a session without confirmation");
    }
  }
});

test("confirmed synthetic data is visibly labelled; confirmed native retains normal behavior", () => {
  for (const mode of ["synthetic", "native"]) {
    const shown = mount(mode);
    const t = translations.en;
    assert.equal(shown.markup.includes(t.syntheticNotice), mode === "synthetic");
    assert.deepEqual(shown.statuses, [t.connected, t.active, t.enforced, t.active, t.active, t.active]);
    assert.equal(shown.toggle.disabled, false);
    shown.toggle.onClick();
    assert.deepEqual(shown.actions, [false]);
  }
});

test("unconfirmed mode still reports an unavailable agent and allows refreshing", () => {
  const t = translations.en;
  const shown = mount("unavailable", { snapshot: undefined, fault: "unauthorized" });
  assert.equal(shown.statuses[0], t.unauthorized);
  assert.equal(shown.refresh.disabled, false);
  assert.equal(shown.toggle.disabled, true);
});

for (const initialFailure of ["malformed", "rejected"]) {
  test("explicit Refresh recovers an " + initialFailure + " bootstrap once and still refreshes diagnostics", async () => {
    const first = Promise.withResolvers();
    const retry = Promise.withResolvers();
    let reads = 0;
    let diagnostics = 0;
    let state;
    let chosenRetry;
    const recovery = createDesktopBootstrapRecovery(() => reads++ === 0 ? first.promise : retry.promise,
      (next) => { state = next; });

    const startup = recovery.refreshUnconfirmed();
    await Promise.resolve();
    assert.equal(reads, 1);
    if (initialFailure === "malformed") first.resolve({ locale: "en", syntheticMode: "false" });
    else first.reject(new Error("Fixture transport failure"));
    await startup;
    assert.equal(state.mode, "unavailable");
    assert.equal(reads, 1, "there is no automatic retry");

    const onRefresh = () => { chosenRetry = recovery.refreshUnconfirmed(); diagnostics++; };
    const screen = mount(state.mode, { onRefresh });
    screen.toggle.onClick();
    assert.deepEqual(screen.actions, []);
    screen.refresh.onClick();
    const pending = chosenRetry;
    assert.equal(state.mode, "pending");
    const during = mount(state.mode, { onRefresh });
    during.refresh.onClick();
    during.toggle.onClick();
    assert.equal(chosenRetry, pending, "repeated refresh shares the in-flight bootstrap");
    assert.deepEqual(during.actions, []);
    await Promise.resolve();
    assert.equal(reads, 2);
    assert.equal(diagnostics, 2, "each explicit refresh can still request agent status");

    retry.resolve({ locale: "ru", syntheticMode: true });
    await pending;
    assert.deepEqual(state, { language: "ru", mode: "synthetic" });
    const recovered = mount(state.mode, { language: state.language, onRefresh });
    assert.ok(recovered.markup.includes(translations.ru.syntheticNotice));
    recovered.toggle.onClick();
    recovered.refresh.onClick();
    assert.deepEqual(recovered.actions, [false]);
    assert.equal(chosenRetry, undefined, "confirmed mode does not request another bootstrap");
    assert.equal(reads, 2);
    assert.equal(diagnostics, 3);
  });
}

test("a stale bootstrap from a disposed view cannot replace a new view's confirmed mode", async () => {
  for (const late of ["valid", "failed"]) {
    const oldReply = Promise.withResolvers();
    let view;
    const writes = [];
    const publish = (next) => { view = next; writes.push(next.mode); };
    const previous = createDesktopBootstrapRecovery(() => oldReply.promise, publish);
    const oldRun = previous.refreshUnconfirmed();
    await Promise.resolve();
    previous.dispose();

    const current = createDesktopBootstrapRecovery(async () => ({ locale: "en", syntheticMode: false }), publish);
    await current.refreshUnconfirmed();
    if (late === "valid") oldReply.resolve({ locale: "ru", syntheticMode: true });
    else oldReply.reject(new Error("Late fixture failure"));
    await oldRun;

    assert.deepEqual(view, { language: "en", mode: "native" });
    assert.deepEqual(writes, ["pending", "pending", "native"]);
    assert.equal(previous.refreshUnconfirmed(), undefined);
  }
});
