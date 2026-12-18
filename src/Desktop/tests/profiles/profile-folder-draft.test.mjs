import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { registerHooks } from "node:module";
import test from "node:test";
import { Children, isValidElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import ts from "typescript";
import { applyFolderDraftProposal, folderRowKind, systemRootFrom } from "../../src/rules/folder-draft.ts";

const directory = "../../src/";
const urls = new Set(["profiles/ProfileFolderDraftSection.tsx", "rules/FolderRuleEditor.tsx"]
  .map((path) => new URL(directory + path, import.meta.url).href));
registerHooks({ load(url, context, next) {
  if (!urls.has(url)) return next(url, context);
  return { format: "module", source: ts.transpileModule(readFileSync(new URL(url), "utf8"), {
    compilerOptions: { jsx: ts.JsxEmit.ReactJSX, target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext },
  }).outputText, shortCircuit: true };
} });
const { ProfileFolderDraftSection } = await import("../../src/profiles/ProfileFolderDraftSection.tsx");
const root = { key: "system-drive-root", classification: "protectedSystemComponent", enabled: true,
  fullPath: "Z:\\", displayName: "System drive", reason: "Root only" };
const knownIdle = { kind: "known", sessions: [] };
const base = JSON.parse(readFileSync(new URL("../../../../contracts/examples/profile-model/valid/profile-study-allowlist.json", import.meta.url)));
const row = (displayName, folderPath, includeSubfolders = false) => ({ displayName, folderPath, includeSubfolders });
function folderView({ rows = [], language = "en", sessions = knownIdle, defaults = [root], mode = "allowlist", deleted = false } = {}) {
  const calls = [];
  const profile = { ...base, mode, sync: { ...base.sync, deleted }, platformRules: { ...base.platformRules,
    windows: { ...base.platformRules.windows, folders: rows } } };
  const editor = ProfileFolderDraftSection({ profile, language, defaults, sessions, onFolderDraftChange: (...args) => calls.push(args) });
  const tree = editor.type(editor.props);
  return { markup: renderToStaticMarkup(tree), tree, calls };
}
function find(tree, type) {
  if (!isValidElement(tree)) return [];
  return [...(tree.type === type ? [tree] : []), ...Children.toArray(tree.props.children).flatMap((child) => find(child, type))];
}

test("fixed display comes only from a single enabled protected system-drive inventory entry", () => {
  for (const bad of [null, [], [root, root], [{ ...root, key: "fixed-app" }],
    [{ ...root, enabled: false }], [{ ...root, classification: "fixedDefault" }],
    [{ ...root, fullPath: undefined }], [{ ...root, fullPath: "Z:" }], [{ ...root, fullPath: "Z:\\child" }],
    [{ ...root, package: {} }]]) assert.equal(systemRootFrom(bad), undefined);
  assert.equal(systemRootFrom([root]), "Z:\\");
});

test("never guesses the drive root or resolves legacy relative, device or dot paths", () => {
  for (const path of ["Z:", "\\Study", "Z:\\study\\..", "Z:/study", "\\\\?\\Z:\\", "Z:\\bad. ", "\\\\srv\\..\\x"])
    assert.equal(folderRowKind(row("Test", path, true), "Z:\\"), "unresolved", path);
  for (const path of ["C:\\", "Z:\\Study", "\\\\srv\\share\\x", "X:\\Данные"])
    assert.equal(folderRowKind(row("Test", path), "Z:\\"), "ordinary", path);
  assert.equal(folderRowKind(row("Default", "z:\\"), "Z:\\"), "root");
  assert.equal(folderRowKind(row("Explicit", "z:\\", true), "Z:\\"), "ordinary");
  assert.equal(folderRowKind(row("Test", "Z:\\Study"), undefined), "unresolved");
});

test("opening either mode shows its fixed nonrecursive root without adding a rule or writing", () => {
  for (const mode of ["allowlist", "blocklist"]) {
    const { tree, markup, calls } = folderView({ mode });
    assert.match(markup, /Z:\\/); assert.doesNotMatch(markup, /C:\\/);
    assert.match(markup, /does not include subfolders/); assert.match(markup, /does not restrict folders/);
    assert.deepEqual(find(tree, "button"), []); assert.deepEqual(find(tree, "input"), []); assert.deepEqual(calls, []);
  }
});

test("in both modes a recursive root rule can be removed or turned off without changing the fixed root", () => {
  const fixed = row("Legacy default", "Z:\\");
  const explicit = row("Whole drive", "z:\\", true);
  const rows = [fixed, explicit];
  for (const mode of ["allowlist", "blocklist"]) {
    const { tree, markup, calls } = folderView({ mode, rows });
    assert.match(markup, /does not include subfolders/); assert.doesNotMatch(markup, /does not restrict folders/);
    const [toggle] = find(tree, "input"); const [remove] = find(tree, "button");
    assert.equal(find(tree, "input").length, 1); assert.equal(find(tree, "button").length, 1);
    assert.equal(toggle.props.checked, true);
    assert.match(remove.props["aria-label"], /Whole drive/);
    assert.deepEqual(calls, []);
    remove.props.onClick();
    toggle.props.onChange({ currentTarget: { checked: false } });
    assert.deepEqual(calls, [[base.profileId, [fixed]], [base.profileId, [fixed, { ...explicit, includeSubfolders: false }]]]);
    assert.deepEqual(rows, [fixed, explicit]); assert.equal(explicit.includeSubfolders, true);
    for (const [, next] of calls) {
      const updated = folderView({ mode, rows: next });
      assert.match(updated.markup, /does not restrict folders/);
      assert.deepEqual(find(updated.tree, "input"), []); assert.deepEqual(find(updated.tree, "button"), []);
      assert.deepEqual(updated.calls, []);
    }
  }
});

test("editable duplicate rows keep original paths, metadata and order; only the selected entry changes", () => {
  const rows = [row("First", "Z:\\Study", true), row("Second", "Z:\\Study", false), row("Fixed", "Z:\\")];
  const snapshot = structuredClone(rows);
  const { tree, calls } = folderView({ rows });
  const [toggle0, toggle1] = find(tree, "input");
  const [remove0, remove1] = find(tree, "button");
  assert.equal(toggle0.props.checked, true); assert.equal(toggle1.props.checked, false);
  assert.match(remove1.props["aria-label"], /Second/); assert.deepEqual(calls, []);
  toggle1.props.onChange({ currentTarget: { checked: true } });
  remove1.props.onClick(); remove0.props.onClick();
  assert.deepEqual(calls, [[base.profileId, [rows[0], { ...rows[1], includeSubfolders: true }, rows[2]]],
    [base.profileId, [rows[0], rows[2]]], [base.profileId, [rows[1], rows[2]]]]);
  assert.notEqual(calls[0][1][0], rows[0]);
  assert.deepEqual(rows, snapshot);
});

test("no mutation from ambiguous/missing root, active/unknown/deleted profile or a fixed row", () => {
  const rows = [row("First", "Z:\\Study", true), row("Fixed", "Z:\\"), row("Legacy", "Z:")];
  const references = [{ defaults: null }, { defaults: [root, root] }, { sessions: { kind: "unavailable" } },
    { sessions: { kind: "known", sessions: [{ profileId: base.profileId }] } }, { deleted: true }];
  for (const options of references) {
    const { tree, calls } = folderView({ rows, ...options });
    assert.equal(find(tree, "button").length, 0); assert.equal(find(tree, "input").length, 0); assert.deepEqual(calls, []);
  }
  for (const index of [1, 2]) {
    const proposal = { kind: "remove", index, expected: rows[index] };
    assert.equal(applyFolderDraftProposal(rows, root.fullPath, "editable", proposal), undefined);
    assert.equal(applyFolderDraftProposal(rows, root.fullPath, "editable", { ...proposal, kind: "subfolders", include: true }), undefined);
  }
  for (const access of ["unavailable", "deleted", "active"]) assert.equal(
    applyFolderDraftProposal(rows, root.fullPath, access, { kind: "remove", index: 0, expected: rows[0] }), undefined);
});

test("rejects stale rows even with a matching path and rejects no-op or invalid proposals", () => {
  const old = row("Old", "Z:\\Study"); const now = row("New", "Z:\\Study");
  const go = (rules, proposal) => applyFolderDraftProposal(rules, root.fullPath, "editable", proposal);
  for (const expected of [old, { ...now, includeSubfolders: true }, { ...now, folderPath: "z:\\study" }]) {
    assert.equal(go([now], { kind: "remove", index: 0, expected }), undefined);
  }
  for (const index of [-1, 1, 0.1]) assert.equal(go([now], { kind: "remove", index, expected: now }), undefined);
  assert.equal(go([now], { kind: "subfolders", index: 0, expected: now, include: false }), undefined);
});

test("localized notices and row actions exist in both English and Russian", () => {
  const read = (lang) => JSON.parse(readFileSync(new URL(directory + "locales/folder-editor/" + lang + ".json", import.meta.url)));
  assert.deepEqual(Object.keys(read("en")).sort(), Object.keys(read("ru")).sort());
  for (const language of ["en", "ru"]) {
    const t = read(language); const rows = [row("Курс", "Z:\\Учёба")];
    const { tree, markup } = folderView({ rows, language });
    assert.ok(markup.includes(t.folders)); assert.ok(markup.includes(t.rootOnly));
    assert.equal(find(tree, "button")[0].props["aria-label"], t.remove + ": Курс (Z:\\Учёба)");
    assert.ok(folderView({ rows, language, defaults: null }).markup.includes(t.unknownRoot));
  }
});
