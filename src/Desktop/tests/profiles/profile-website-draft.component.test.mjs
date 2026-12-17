import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { registerHooks } from "node:module";
import test from "node:test";
import { Children, createElement, isValidElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import ts from "typescript";

const componentPaths = [
  "../../src/profiles/ProfileWebsiteDraftSection.tsx",
  "../../src/rules/WebsiteRuleEditor.tsx",
];
const componentUrls = new Set(componentPaths.map((path) => new URL(path, import.meta.url).href));
registerHooks({
  load(url, context, next) {
    if (!componentUrls.has(url)) return next(url, context);
    const input = readFileSync(new URL(url), "utf8");
    const { outputText } = ts.transpileModule(input, { compilerOptions: {
      jsx: ts.JsxEmit.ReactJSX, target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext,
    }});
    return { format: "module", source: outputText, shortCircuit: true };
  },
});
const { ProfileWebsiteDraftSection } = await import(componentPaths[0]);
const { WebsiteRuleEditor } = await import(componentPaths[1]);

const sample = JSON.parse(readFileSync(new URL(
  "../../../../contracts/examples/profile-model/valid/profile-study-allowlist.json", import.meta.url,
), "utf8"));
const rules = [
  { displayName: "Course", hostPattern: "wiki.example.com" },
  { displayName: "Reference", hostPattern: "wiki.example.com" },
];
const profile = { ...sample, sharedRules: { ...sample.sharedRules, websites: rules } };
const inactive = { kind: "known", sessions: [] };
const active = {
  kind: "known",
  sessions: [{ profileId: profile.profileId, sessionId: "test-session", triggerKind: "manual", startedAtUtc: "2026-12-17T17:00:00Z" }],
};
const unavailable = { kind: "unavailable" };

function find(tree, match) {
  if (!isValidElement(tree)) return [];
  return [
    ...(match(tree) ? [tree] : []),
    ...Children.toArray(tree.props.children).flatMap((child) => find(child, match)),
  ];
}

function sectionProps(profile, sessions, onWebsiteDraftChange) {
  const view = ProfileWebsiteDraftSection({ language: "en", profile, sessions, onWebsiteDraftChange });
  return find(view, (el) => el.type === WebsiteRuleEditor)[0].props;
}

// Capture the rendered React elements, then invoke the real event callbacks
// without running a browser, a synthetic DOM or any application persistence.
function removeButtons(props) {
  let tree;
  function Capture() {
    tree = WebsiteRuleEditor(props);
    return tree;
  }
  renderToStaticMarkup(createElement(Capture));
  return find(tree, (element) => element.type === "button" && element.props["aria-label"]);
}

test("actual remove callbacks keep the other metadata-bearing row with the identical host", () => {
  for (const index of [0, 1]) {
    const receipts = [];
    const props = sectionProps(profile, inactive, (...receipt) => receipts.push(receipt));
    const buttons = removeButtons(props);
    assert.deepEqual(buttons.map(({ props }) => props["aria-label"]), [
      "Remove: Course (wiki.example.com)",
      "Remove: Reference (wiki.example.com)",
    ]);
    assert.deepEqual(receipts, []);
    buttons[index].props.onClick();
    assert.deepEqual(receipts, [[profile.profileId, [rules[1 - index]]]]);
  }
});

test("no remove control or draft callback when a profile is active, unavailable, or deleted", () => {
  const deleted = { ...profile, sync: { ...profile.sync, deleted: true } };
  for (const [currentProfile, sessions] of [[profile, active], [profile, unavailable], [deleted, inactive]]) {
    const props = sectionProps(currentProfile, sessions, () => assert.fail("read-only draft changed"));
    assert.deepEqual(removeButtons(props), []);
    props.onDraftRemove({ index: 0, ...rules[0] });
    props.onDraftChange([...props.rules, "new.example.com"]);
  }
});

test("standalone T018 editor still emits the replacement strings when no row callback was supplied", () => {
  const receipts = [];
  const buttons = removeButtons({
    language: "en", editable: true, rules: ["first.test", "second.test"],
    onDraftChange: (rules) => receipts.push(rules),
  });
  buttons[0].props.onClick();
  assert.deepEqual(receipts, [["second.test"]]);
});
