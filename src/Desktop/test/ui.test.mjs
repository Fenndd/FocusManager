import assert from "node:assert/strict";
import test from "node:test";
import { translations } from "../src/i18n.ts";
import { categoryLabel, enforcementLabel, faultCode, sessionLabel } from "../src/ui-model.ts";

test("English and Russian use exactly the same nonempty UI string keys", () => {
  const keys = Object.keys(translations.en).sort();
  assert.deepEqual(Object.keys(translations.ru).sort(), keys);
  for (const labels of Object.values(translations)) {
    assert.ok(Object.values(labels).every((label) => label.trim()));
  }
});

test("lack of information is never shown as disabled enforcement", () => {
  assert.equal(sessionLabel(undefined), "unknown");
  assert.equal(sessionLabel({ isEnabled: false }), "inactive");
  assert.equal(enforcementLabel(undefined), "unknown");
  assert.equal(enforcementLabel(false), "notEnforced");
  assert.equal(enforcementLabel(true), "enforced");
  assert.equal(categoryLabel("applications", undefined), "unknown");
  assert.equal(categoryLabel("sites", "inactive"), "inactive");
  assert.equal(categoryLabel("sites", "helperUnavailable"), "helperUnavailable");
});

test("unavailable categories explain which enforcement capability is affected", () => {
  assert.equal(categoryLabel("applications", "unavailable"), "blockedApps");
  assert.equal(categoryLabel("folders", "unavailable"), "blockedFolders");
  assert.equal(categoryLabel("sites", "unavailable"), "blockedSites");
});

test("connection errors remain distinct and unknown errors are never displayed verbatim", () => {
  assert.equal(faultCode("unavailable"), "unavailable");
  assert.equal(faultCode("unauthorized"), "unauthorized");
  assert.equal(faultCode("incompatible"), "incompatible");
  assert.equal(faultCode("unsupported"), "unsupported");
  assert.equal(faultCode("private filesystem error"), "operationFailed");
});
