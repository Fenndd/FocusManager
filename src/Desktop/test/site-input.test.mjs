import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { normalizeSiteDraft, validateSiteDraft } from "../src/rules/site-input.ts";
import { websiteRuleLabels } from "../src/rules/website-rule-labels.ts";

const suite = JSON.parse(readFileSync(new URL("../../../test-vectors/site-normalization.json", import.meta.url), "utf8"));

for (const fixture of suite.cases) {
  test(`SITE-003: ${fixture.id}`, () => {
    if (fixture.kind === "normalize") {
      const actual = normalizeSiteDraft(fixture.input);
      assert.equal(actual, fixture.expectedNormalized);
      assert.equal(actual !== null, fixture.expectedValid);
      return;
    }

    assert.equal(fixture.kind, "deduplicate");
    const result = validateSiteDraft(fixture.candidate, fixture.existing);
    assert.equal(result.kind === "duplicate", fixture.expectedDuplicate);
    assert.equal(result.kind === "accepted", fixture.expectedAccepted);
    assert.equal(result.pattern ?? null, fixture.expectedNormalized);
  });
}

test("validate only the outer host, never persist a URL, query, credentials or port", () => {
  const input = "https://user:secret@Example.COM:8443/path?go=https://elsewhere.test/#fragment";
  assert.deepEqual(validateSiteDraft(input, Object.freeze([])), { kind: "accepted", pattern: "example.com" });
  assert.equal(normalizeSiteDraft("пример.РФ"), "пример.рф");
  assert.equal(normalizeSiteDraft("https://[0:0::1]:9443/path"), "[::1]");
});

test("reject malformed/ambiguous inputs instead of manufacturing a host", () => {
  for (const input of [
    "https://?next=example.com", "https:///extra-slash.example", "exam\\ple.com",
    "example..com", "example.com:99999", "example.com:invalid", "https://%65xample.com/",
    "*.https://example.com", "example.com\u0085next", "\u0000example.com",
  ]) {
    assert.equal(normalizeSiteDraft(input), null, JSON.stringify(input));
  }
});

test("match the shared C# distinction between bare DNS and URL normalization", () => {
  const valid = new Map([
    ["foo.123", "foo.123"], ["https://foo.123/", "foo.123"],
    ["999.0.0.1", "999.0.0.1"], ["https://999.0.0.1/", "999.0.0.1"],
    ["127.1", "127.1"], ["http://127.1/path", "127.0.0.1"], ["127.1:80", "127.0.0.1"],
    ["127.1.", "127.1."], ["https://127.1./path", "127.1."],
    ["https://-example.com/", "-example.com"], ["https://[fe80::a%25en0]/", "[fe80::a]"],
    ["sub_domain.example", "sub_domain.example"], ["example.com/path?query", "example.com"],
  ]);
  for (const [input, expected] of valid) assert.equal(normalizeSiteDraft(input), expected, input);
  for (const input of ["example.com#fragment", "example.com?query", "-example.com", "_example.com"]) {
    assert.equal(normalizeSiteDraft(input), null, input);
  }
  assert.deepEqual(validateSiteDraft("127.1", ["127.0.0.1"]), { kind: "accepted", pattern: "127.1" });
});

test("enforce DNS label and serialized profile pattern bounds", () => {
  const maxLabel = "a".repeat(63);
  const longLabel = "a".repeat(64);
  assert.equal(normalizeSiteDraft(`${maxLabel}.test`), `${maxLabel}.test`);
  for (const input of [`${longLabel}.test`, `https://${longLabel}.test/`, `*.${longLabel}.test`]) {
    assert.equal(normalizeSiteDraft(input), null, input);
  }

  const host = [maxLabel, maxLabel, maxLabel, "b".repeat(62)].join(".");
  const rootDot = `${host}.`;
  assert.equal(rootDot.length, 255);
  assert.equal(normalizeSiteDraft(rootDot), rootDot);
  assert.equal(normalizeSiteDraft(`https://${rootDot}/docs`), rootDot);
  assert.equal(normalizeSiteDraft(`*.${host}`), null);
  const overlong = [maxLabel, maxLabel, maxLabel, "b".repeat(63)].join(".") + ".";
  assert.equal(overlong.length, 256);
  assert.equal(normalizeSiteDraft(overlong), null);

  const idn = `${"ü".repeat(57)}.test`;
  assert.equal(normalizeSiteDraft(`https://${idn}/guide`), idn);
  assert.equal(normalizeSiteDraft(`${"ü".repeat(58)}.test`), null);
});

test("count code points of the stored website pattern, not UTF-16 units or URL length", () => {
  // Same real IDN as the Shared normalizer: 14 Deseret letters per DNS label.
  const label = "\u{10428}".repeat(14);
  const host = Array(9).fill(label).join(".");
  assert.equal(Array.from(host).length, 134);
  assert.equal(host.length, 260);
  const suffix = [label, ...Array(3).fill("a".repeat(60)), "b".repeat(54)].join(".");
  const atLimit = "*." + suffix + ".";
  assert.equal(Array.from(atLimit).length, 255);
  assert.equal(normalizeSiteDraft(atLimit), atLimit);
  assert.equal(normalizeSiteDraft("*." + suffix + "a."), null);

  assert.equal(normalizeSiteDraft(host), host);
  assert.deepEqual(validateSiteDraft("https://" + host + "/a/b?example=1", [host]), {
    kind: "duplicate", pattern: host,
  });
});

test("recognize normalized legacy duplicates without editing the input draft", () => {
  const existing = Object.freeze([" HTTPS://Example.COM:443/first ", "*.FOO.test", "*"]);
  assert.deepEqual(validateSiteDraft("https://example.com#fragment", existing), { kind: "duplicate", pattern: "example.com" });
  assert.deepEqual(validateSiteDraft("*.foo.test", existing), { kind: "duplicate", pattern: "*.foo.test" });
  assert.deepEqual(validateSiteDraft(" * ", existing), { kind: "duplicate", pattern: "*" });
  assert.deepEqual(existing, [" HTTPS://Example.COM:443/first ", "*.FOO.test", "*"]);
});

test("EN/RU have the same complete editor labels and error states", () => {
  const keys = ["add", "duplicate", "empty", "hint", "input", "invalid", "readOnly", "remove", "title"];
  assert.deepEqual(Object.keys(websiteRuleLabels).sort(), ["en", "ru"]);
  for (const labels of Object.values(websiteRuleLabels)) {
    assert.deepEqual(Object.keys(labels).sort(), keys);
    assert.ok(Object.values(labels).every((label) => label.trim()));
  }
  assert.match(websiteRuleLabels.ru.invalid, /[А-Яа-я]/u);
});
