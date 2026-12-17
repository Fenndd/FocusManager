import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import {
  applyProfileWebsiteDraftProposal,
  profileWebsiteDraftView,
} from "../../src/profiles/profile-website-draft.ts";

const draft = JSON.parse(readFileSync(new URL(
  "../../../../contracts/examples/profile-model/valid/profile-study-allowlist.json", import.meta.url,
), "utf8"));

const noSessions = { kind: "known", sessions: [] };
const unavailable = { kind: "unavailable" };
const activeSession = {
  sessionId: "study-first",
  profileId: draft.profileId,
  triggerKind: "manual",
  startedAtUtc: "2026-12-17T17:00:00Z",
};

function variant(websites, changes = {}) {
  return { ...draft, ...changes, sharedRules: { ...draft.sharedRules, websites } };
}

const append = (hostPatterns) => ({ kind: "append", hostPatterns });
const remove = (index, row) => ({ kind: "remove", index, ...row });
const firstRow = draft.sharedRules.websites[0];

test("unavailable session state never implies that website rules may be changed", () => {
  assert.equal(profileWebsiteDraftView(draft, unavailable).access, "unavailable");
  assert.equal(applyProfileWebsiteDraftProposal(draft, unavailable, remove(0, firstRow)), undefined);
});

test("any session of this profile locks the section, irrespective of trigger or protection", () => {
  for (const level of ["normal", "friction", "password", "strict"]) {
    const profile = { ...draft, protection: { ...draft.protection, level } };
    const other = { ...activeSession, profileId: "another-profile", triggerKind: "manual" };
    const own = { ...activeSession, triggerKind: "schedule" };
    assert.equal(profileWebsiteDraftView(profile, { kind: "known", sessions: [other, own] }).access, "active");
    assert.equal(applyProfileWebsiteDraftProposal(profile, { kind: "known", sessions: [own] }, remove(0, firstRow)), undefined);
    assert.equal(profileWebsiteDraftView(profile, { kind: "known", sessions: [other] }).access, "editable");
  }
});

test("a deleted profile stays read-only even with a known empty session set", () => {
  const deleted = { ...draft, sync: { ...draft.sync, deleted: true } };
  assert.equal(profileWebsiteDraftView(deleted, noSessions).access, "deleted");
  assert.equal(applyProfileWebsiteDraftProposal(deleted, noSessions, remove(0, firstRow)), undefined);
});

test("a website-free draft describes no website restriction in either profile mode", () => {
  for (const mode of ["allowlist", "blocklist"]) {
    assert.equal(profileWebsiteDraftView({ ...draft, mode }, noSessions).unrestricted, false);
    const empty = variant([], { mode });
    assert.deepEqual(profileWebsiteDraftView(empty, noSessions), { access: "editable", hostPatterns: [], unrestricted: true });
    const first = applyProfileWebsiteDraftProposal(empty, noSessions, append(["example.com"]));
    assert.equal(profileWebsiteDraftView(variant(first, { mode }), noSessions).unrestricted, false);
  }
});

test("an add proposal normalizes only the new website and preserves independent draft metadata", () => {
  const source = structuredClone(draft);
  for (const entry of source.sharedRules.websites) Object.freeze(entry);
  Object.freeze(source.sharedRules.websites);
  const added = applyProfileWebsiteDraftProposal(source, noSessions, append([
    "docs.example.com", "wiki.example.com", "  https://NEW.Example.com:8443/path  ",
  ]));
  assert.deepEqual(added, [...draft.sharedRules.websites, { hostPattern: "new.example.com" }]);
  assert.notEqual(added[0], source.sharedRules.websites[0]);
  added[0].displayName = "Changed locally";
  assert.deepEqual(source, draft);
});

test("proposals cannot add invalid or duplicate patterns or overwrite, reorder, or bulk edit existing rules", () => {
  const hosts = ["docs.example.com", "wiki.example.com"];
  for (const next of [
    [...hosts, "bad host"], [...hosts, " https://DOCS.example.com/path "],
    ["rewritten.example.com", ...hosts], hosts, hosts.toReversed(),
    [], [...hosts, "one.example.com", "two.example.com"],
  ]) {
    assert.equal(applyProfileWebsiteDraftProposal(draft, noSessions, append(next)), undefined, JSON.stringify(next));
  }
});

test("removing either identical host keeps the other row and its distinct metadata", () => {
  const rows = [
    { displayName: "first", hostPattern: "wiki.example.com" },
    { displayName: "second", hostPattern: "wiki.example.com" },
  ];
  const duplicate = variant(rows);
  for (const index of [0, 1]) {
    const result = applyProfileWebsiteDraftProposal(duplicate, noSessions, remove(index, rows[index]));
    assert.deepEqual(result, [rows[1 - index]]);
    assert.notEqual(result[0], rows[1 - index]);
  }
});

test("stale or invalid row identities cannot remove a different record", () => {
  const replacement = { ...firstRow, displayName: "another rule with the same host" };
  const replaced = variant([replacement, draft.sharedRules.websites[1]]);
  assert.equal(applyProfileWebsiteDraftProposal(replaced, noSessions, remove(0, firstRow)), undefined);
  for (const [index, row] of [
    [-1, firstRow], [1.5, firstRow], [2, firstRow], [1, firstRow],
    [0, { ...firstRow, hostPattern: "changed.example.com" }],
  ]) {
    assert.equal(applyProfileWebsiteDraftProposal(draft, noSessions, remove(index, row)), undefined);
  }
});

test("all website section explanations are localized in JSON", () => {
  const locale = (language) => JSON.parse(readFileSync(new URL(
    `../../src/locales/profile-website/${language}.json`, import.meta.url,
  ), "utf8"));
  const keys = ["active", "deleted", "emptyWebsitesUnrestricted", "unavailable"];
  assert.deepEqual(Object.keys(locale("en")).sort(), keys);
  assert.deepEqual(Object.keys(locale("ru")).sort(), keys);
  assert.ok(Object.values(locale("en")).every((value) => /^[\x20-\x7e’]+$/u.test(value)));
  assert.ok(Object.values(locale("ru")).every((value) => /[А-Яа-я]/u.test(value)));
});
