#!/usr/bin/env node
import { readdirSync, readFileSync } from "node:fs";
import { dirname, join, relative, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const scriptDir = dirname(fileURLToPath(import.meta.url));
const repoRoot = resolve(scriptDir, "..");
const schemaPath = resolve(scriptDir, "profile-data-model.schema.json");
const validExamplesDir = resolve(scriptDir, "examples/profile-model/valid");
const invalidExamplesDir = resolve(scriptDir, "examples/profile-model/invalid");
let compositionVectorsPath = resolve(repoRoot, "test-vectors/profile-composition.json");
for (let i = 2; i < process.argv.length; i++) {
  const arg = process.argv[i];
  if (arg === "--composition-vectors") {
    if (i + 1 >= process.argv.length) {
      console.error("ERROR: --composition-vectors requires a file path.");
      process.exit(1);
    }
    compositionVectorsPath = resolve(process.cwd(), process.argv[++i]);
  } else {
    console.error(`ERROR: Unknown argument '${arg}'.`);
    process.exit(1);
  }
}

const DRAFT_2020_12 = "https://json-schema.org/draft/2020-12/schema";

const schema = JSON.parse(readFileSync(schemaPath, "utf8"));
const defs = schema.$defs;

function fail(message) {
  console.error(`ERROR: ${message}`);
  process.exit(1);
}

// 1. Validate Draft 2020-12 schema structure and references
function validateSchemaStructure(rootSchema) {
  const errors = [];
  if (rootSchema.$schema !== DRAFT_2020_12) {
    errors.push(`Expected $schema '${DRAFT_2020_12}', got '${String(rootSchema.$schema)}'.`);
  }
  if (typeof rootSchema.$id !== "string" || !rootSchema.$id.length) {
    errors.push("Schema must define a non-empty $id.");
  }
  if (!rootSchema.$defs || typeof rootSchema.$defs !== "object" || Array.isArray(rootSchema.$defs)) {
    errors.push("Schema must define an object $defs.");
  }
  if (!Array.isArray(rootSchema.oneOf) || rootSchema.oneOf.length === 0) {
    errors.push("Root schema must define a non-empty oneOf.");
  }

  function walk(node, path) {
    if (!node || typeof node !== "object") {
      return;
    }
    if (Array.isArray(node)) {
      node.forEach((item, index) => walk(item, `${path}[${index}]`));
      return;
    }
    if ("$ref" in node) {
      const ref = node.$ref;
      if (typeof ref !== "string" || !ref.startsWith("#/$defs/")) {
        errors.push(`${path}.$ref: unsupported reference '${String(ref)}'.`);
      } else {
        const name = ref.slice("#/$defs/".length);
        if (!rootSchema.$defs || !(name in rootSchema.$defs)) {
          errors.push(`${path}.$ref: unresolved reference '${ref}'.`);
        }
      }
    }
    if ("pattern" in node) {
      try {
        new RegExp(node.pattern);
      } catch (err) {
        errors.push(`${path}.pattern: invalid regex '${node.pattern}': ${err.message}`);
      }
    }
    for (const [key, value] of Object.entries(node)) {
      if (key === "enum" || key === "const" || key === "required") {
        continue;
      }
      walk(value, `${path}.${key}`);
    }
  }

  walk(rootSchema, "$");
  return errors;
}

// 2. Draft 2020-12 JSON Schema evaluator for all keywords used in profile-data-model.schema.json
function resolveRef(ref) {
  const prefix = "#/$defs/";
  if (!ref.startsWith(prefix)) {
    throw new Error(`Unsupported $ref: ${ref}`);
  }
  const name = ref.slice(prefix.length);
  if (!(name in defs)) {
    throw new Error(`Unresolved $ref: ${ref}`);
  }
  return defs[name];
}

function getJsonType(value) {
  if (value === null) return "null";
  if (Array.isArray(value)) return "array";
  if (typeof value === "boolean") return "boolean";
  if (typeof value === "string") return "string";
  if (typeof value === "number") {
    return Number.isInteger(value) ? "integer" : "number";
  }
  if (typeof value === "object") return "object";
  return typeof value;
}

function matchesType(value, expectedType) {
  const actual = getJsonType(value);
  if (expectedType === "number") {
    return actual === "number" || actual === "integer";
  }
  return actual === expectedType;
}

function deepEqual(a, b) {
  if (a === b) return true;
  if (typeof a !== typeof b || a === null || b === null) return false;
  if (Array.isArray(a) || Array.isArray(b)) {
    if (!Array.isArray(a) || !Array.isArray(b) || a.length !== b.length) return false;
    return a.every((v, i) => deepEqual(v, b[i]));
  }
  if (typeof a === "object") {
    const keysA = Object.keys(a);
    const keysB = Object.keys(b);
    if (keysA.length !== keysB.length) return false;
    return keysA.every((k) => Object.prototype.hasOwnProperty.call(b, k) && deepEqual(a[k], b[k]));
  }
  return false;
}

function isGregorianDay(year, month, day) {
  const leapYear = year % 4 === 0 && (year % 100 !== 0 || year % 400 === 0);
  const monthLengths = [31, leapYear ? 29 : 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];
  return month >= 1 && month <= 12 && day >= 1 && day <= monthLengths[month - 1];
}

function isValidFormat(value, format) {
  if (typeof value !== "string") return true;
  if (format === "date-time") {
    const match = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2}):(\d{2})(?:\.\d{1,9})?(Z|[+-](\d{2}):(\d{2}))$/.exec(value);
    if (!match) return false;
    const [, year, month, day, hour, minute, second, zone, offsetHour, offsetMinute] = match;
    // Do not normalize impossible dates or 24:00. Preserve the existing
    // supported timestamp forms, which do not include leap seconds.
    return isGregorianDay(+year, +month, +day)
      && +hour <= 23 && +minute <= 59 && +second <= 59
      && (zone === "Z" || (+offsetHour <= 23 && +offsetMinute <= 59));
  }
  if (format === "date") {
    const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
    if (!match) return false;
    const [, year, month, day] = match;
    // Calendar dates use years 0001–9999, without Date.UTC's 1900 adjustment
    // for the low two-digit years.
    return +year >= 1 && isGregorianDay(+year, +month, +day);
  }
  return true;
}

// Count Unicode code points without normalizing or rewriting the stored spelling.
function codePointLength(value) {
  let length = 0;
  for (const _ of value) length++;
  return length;
}

function validateValue(value, subschema, path = "$") {
  const errors = [];
  if (!subschema || typeof subschema !== "object") {
    return errors;
  }

  if (subschema.$ref) {
    errors.push(...validateValue(value, resolveRef(subschema.$ref), path));
  }

  if ("type" in subschema) {
    const allowed = Array.isArray(subschema.type) ? subschema.type : [subschema.type];
    if (!allowed.some((t) => matchesType(value, t))) {
      errors.push(`${path}: expected type ${allowed.join("|")}, got ${getJsonType(value)}`);
      return errors;
    }
  }

  if ("const" in subschema) {
    if (!deepEqual(value, subschema.const)) {
      errors.push(`${path}: expected const ${JSON.stringify(subschema.const)}, got ${JSON.stringify(value)}`);
    }
  }

  if ("enum" in subschema) {
    if (!subschema.enum.some((candidate) => deepEqual(value, candidate))) {
      errors.push(`${path}: value ${JSON.stringify(value)} not in enum ${JSON.stringify(subschema.enum)}`);
    }
  }

  if (typeof value === "string") {
    const countsCodePoints = subschema === defs.ProfileDocument.properties.name
      || subschema === defs.WebsiteRule.properties.hostPattern;
    const length = countsCodePoints ? codePointLength(value) : value.length;
    if ("minLength" in subschema && length < subschema.minLength) {
      errors.push(`${path}: string length ${length} < minLength ${subschema.minLength}`);
    }
    if ("maxLength" in subschema && length > subschema.maxLength) {
      errors.push(`${path}: string length ${length} > maxLength ${subschema.maxLength}`);
    }
    if ("pattern" in subschema && !new RegExp(subschema.pattern).test(value)) {
      errors.push(`${path}: string '${value}' does not match pattern ${subschema.pattern}`);
    }
    if ("format" in subschema && !isValidFormat(value, subschema.format)) {
      errors.push(`${path}: string '${value}' failed format '${subschema.format}'`);
    }
  }

  if (typeof value === "number") {
    if ("minimum" in subschema && value < subschema.minimum) {
      errors.push(`${path}: ${value} < minimum ${subschema.minimum}`);
    }
    if ("maximum" in subschema && value > subschema.maximum) {
      errors.push(`${path}: ${value} > maximum ${subschema.maximum}`);
    }
    if ("exclusiveMinimum" in subschema && value <= subschema.exclusiveMinimum) {
      errors.push(`${path}: ${value} <= exclusiveMinimum ${subschema.exclusiveMinimum}`);
    }
  }

  if (Array.isArray(value)) {
    if ("minItems" in subschema && value.length < subschema.minItems) {
      errors.push(`${path}: array length ${value.length} < minItems ${subschema.minItems}`);
    }
    if (subschema.uniqueItems) {
      for (let i = 0; i < value.length; i++) {
        for (let j = i + 1; j < value.length; j++) {
          if (deepEqual(value[i], value[j])) {
            errors.push(`${path}: duplicate items at indices ${i} and ${j}`);
          }
        }
      }
    }
    if (subschema.items) {
      value.forEach((item, index) => {
        errors.push(...validateValue(item, subschema.items, `${path}[${index}]`));
      });
    }
  }

  if (value !== null && typeof value === "object" && !Array.isArray(value)) {
    if (Array.isArray(subschema.required)) {
      for (const reqProp of subschema.required) {
        if (!Object.prototype.hasOwnProperty.call(value, reqProp)) {
          errors.push(`${path}: missing required property '${reqProp}'`);
        }
      }
    }
    const props = subschema.properties || {};
    for (const [key, propVal] of Object.entries(value)) {
      if (Object.prototype.hasOwnProperty.call(props, key)) {
        errors.push(...validateValue(propVal, props[key], `${path}.${key}`));
      } else if (subschema.additionalProperties === false) {
        errors.push(`${path}: unexpected additional property '${key}'`);
      } else if (subschema.additionalProperties && typeof subschema.additionalProperties === "object") {
        errors.push(...validateValue(propVal, subschema.additionalProperties, `${path}.${key}`));
      }
    }
  }

  if (Array.isArray(subschema.allOf)) {
    for (const branch of subschema.allOf) {
      errors.push(...validateValue(value, branch, path));
    }
  }

  if (Array.isArray(subschema.anyOf)) {
    const branchErrors = subschema.anyOf.map((branch) => validateValue(value, branch, path));
    if (!branchErrors.some((errs) => errs.length === 0)) {
      errors.push(`${path}: did not match anyOf branches (${branchErrors.map((e) => e[0]).join("; ")})`);
    }
  }

  if (Array.isArray(subschema.oneOf)) {
    const branchErrors = subschema.oneOf.map((branch) => validateValue(value, branch, path));
    const matchedCount = branchErrors.filter((errs) => errs.length === 0).length;
    if (matchedCount !== 1) {
      // Pick the closest branch error when documentKind matches to give actionable diagnostics
      const kind = value && typeof value === "object" ? value.documentKind : undefined;
      let detail = `matched ${matchedCount} branches (expected 1)`;
      if (kind) {
        const matchingBranchIndex = subschema.oneOf.findIndex((b) => {
          const resolved = b.$ref ? resolveRef(b.$ref) : b;
          return resolved?.properties?.documentKind?.const === kind;
        });
        if (matchingBranchIndex >= 0 && branchErrors[matchingBranchIndex].length > 0) {
          detail = branchErrors[matchingBranchIndex].join("; ");
        }
      }
      errors.push(`${path}: oneOf failed — ${detail}`);
    }
  }

  if (subschema.if) {
    const conditionMatched = validateValue(value, subschema.if, path).length === 0;
    if (conditionMatched && subschema.then) {
      errors.push(...validateValue(value, subschema.then, path));
    } else if (!conditionMatched && subschema.else) {
      errors.push(...validateValue(value, subschema.else, path));
    }
  }

  return errors;
}

// 3. Cross-check alignment with test-vectors/profile-composition.json (PRF-004, PRF-005, SM-004, SM-005, PROT-004)
function evaluateWebsiteComposition(activeProfiles, item) {
  for (const profile of activeProfiles) {
    const sites = profile.sharedRules.websites.map((w) => w.hostPattern);
    if (sites.length === 0) {
      // PRF-004: empty list imposes no restriction in either mode
      continue;
    }
    if (profile.mode === "allowlist" && !sites.includes(item)) {
      return "deny";
    }
    if (profile.mode === "blocklist" && sites.includes(item)) {
      return "deny";
    }
  }
  return "allow";
}

function evaluateVectorItems(activeProfiles, item, category = null) {
  for (const profile of activeProfiles) {
    const items = category === null ? profile.items : profile.categories?.[category] ?? [];
    if (items.length === 0) {
      // PRF-004: empty list imposes no restriction in either mode
      continue;
    }
    if (profile.mode === "allowlist" && !items.includes(item)) {
      return "deny";
    }
    if (profile.mode === "blocklist" && items.includes(item)) {
      return "deny";
    }
  }
  return "allow";
}

function assertVectorEvaluations(caseId, phase, activeProfiles, assertions, multiCategory = false) {
  if (!Array.isArray(assertions) || assertions.length === 0) {
    fail(`Composition vector '${caseId}' (${phase}) must define a non-empty assertions array.`);
  }
  for (const assertion of assertions) {
    if (assertion.expected !== "allow" && assertion.expected !== "deny") {
      fail(
        `Composition vector '${caseId}' (${phase}) has invalid expected value '${String(assertion.expected)}' for '${assertion.item}'.`
      );
    }
    const category = multiCategory ? assertion.category : null;
    if (multiCategory && typeof category !== "string") {
      fail(`Composition vector '${caseId}' (${phase}) assertion for '${assertion.item}' is missing 'category'.`);
    }
    const actual = evaluateVectorItems(activeProfiles, assertion.item, category);
    if (actual !== assertion.expected) {
      fail(
        `Composition vector '${caseId}' (${phase}) mismatch for '${assertion.item}': expected '${assertion.expected}', got '${actual}'.`
      );
    }
  }
}

const REQUIRED_ACTIVE_EDIT_OPERATIONS = [
  "add-blocked-item",
  "add-allowed-item",
  "empty-active-list",
];
const PROTECTED_LEVELS = new Set(["friction", "password", "strict"]);

function sameItemSet(a, b) {
  const setA = new Set(a);
  const setB = new Set(b);
  if (setA.size !== setB.size) return false;
  for (const item of setA) {
    if (!setB.has(item)) return false;
  }
  return true;
}

function classifyActiveEditOperation(profile, newItems) {
  if (profile.items.length > 0 && newItems.length === 0) {
    return "empty-active-list";
  }
  // Replacing an item cannot stand in for a pure addition in the coverage matrix.
  if (!profile.items.every((item) => newItems.includes(item))) return null;
  if (profile.mode === "blocklist") {
    return "add-blocked-item";
  }
  if (profile.mode === "allowlist") {
    return "add-allowed-item";
  }
  return null;
}

function expandProfileProtectionLevels(caseId, profiles) {
  let combinations = [[]];
  for (const p of profiles) {
    if (p.protectionLevel !== undefined && p.protectionLevels !== undefined) {
      fail(`Composition vector '${caseId}' profile '${p.id}' must not define both protectionLevel and protectionLevels.`);
    }
    const levels = p.protectionLevels !== undefined ? p.protectionLevels : [p.protectionLevel];
    if (p.protectionLevels !== undefined) {
      if (!Array.isArray(levels) || levels.length === 0) {
        fail(`Composition vector '${caseId}' profile '${p.id}' protectionLevels must be a non-empty array.`);
      }
      if (new Set(levels).size !== levels.length) {
        fail(`Composition vector '${caseId}' profile '${p.id}' protectionLevels must not contain duplicates.`);
      }
    }
    const next = [];
    for (const prefix of combinations) {
      for (const level of levels) {
        next.push([...prefix, { ...p, protectionLevel: level }]);
      }
    }
    combinations = next;
  }
  return combinations;
}

function assertDiscriminatingRejectionAssertions(caseId, currentActiveProfiles, targetProfileId, newItems, beforeAssertions, afterAssertions) {
  const hypotheticalActiveProfiles = currentActiveProfiles.map((p) =>
    p.id === targetProfileId ? { ...p, items: [...newItems] } : p
  );
  const beforeItems = new Set((beforeAssertions || []).map((a) => a.item));
  const afterItems = new Set((afterAssertions || []).map((a) => a.item));

  let hasDiscriminatingItem = false;
  for (const item of beforeItems) {
    if (!afterItems.has(item)) continue;
    const actualOutcome = evaluateVectorItems(currentActiveProfiles, item, null);
    const hypotheticalOutcome = evaluateVectorItems(hypotheticalActiveProfiles, item, null);
    if (actualOutcome !== hypotheticalOutcome) {
      hasDiscriminatingItem = true;
      break;
    }
  }
  if (!hasDiscriminatingItem) {
    fail(
      `Composition vector '${caseId}' active editProfile must include at least one discriminating item in both beforeAssertions and afterAssertions whose outcome would change if the edit were applied.`
    );
  }
}

function applyTransitionAction(caseId, profilesById, activeIds, action, stats, beforeAssertions, afterAssertions) {
  if (!action || typeof action !== "object") {
    fail(`Composition vector '${caseId}' is missing a valid action object.`);
  }
  const profile = profilesById.get(action.profileId);
  if (!profile) {
    fail(`Composition vector '${caseId}' action references unknown profileId '${String(action.profileId)}'.`);
  }

  if (action.type === "endSession") {
    if (!activeIds.has(action.profileId)) {
      fail(`Composition vector '${caseId}' cannot endSession for inactive profile '${action.profileId}'.`);
    }
    activeIds.delete(action.profileId);
    stats.sessionActions++;
    return;
  }

  if (action.type === "startSession") {
    if (activeIds.has(action.profileId)) {
      fail(`Composition vector '${caseId}' cannot startSession for already-active profile '${action.profileId}'.`);
    }
    activeIds.add(action.profileId);
    stats.sessionActions++;
    return;
  }

  if (action.type === "extendSession") {
    if (!activeIds.has(action.profileId)) {
      fail(`Composition vector '${caseId}' cannot extendSession for inactive profile '${action.profileId}'.`);
    }
    if (typeof action.extensionMinutes !== "number" || !Number.isFinite(action.extensionMinutes) || action.extensionMinutes <= 0) {
      fail(`Composition vector '${caseId}' extendSession requires a positive extensionMinutes number.`);
    }
    if (PROTECTED_LEVELS.has(profile.protectionLevel) && action.explicitConfirmation !== true) {
      fail(
        `Composition vector '${caseId}' extendSession on protected profile '${action.profileId}' (protectionLevel: '${profile.protectionLevel}') requires explicitConfirmation: true per C2.`
      );
    }
    if (action.expectedAccepted !== true) {
      fail(`Composition vector '${caseId}' extendSession must have expectedAccepted: true.`);
    }
    if (!Array.isArray(action.expectedItemsAfter)) {
      fail(`Composition vector '${caseId}' extendSession must explicitly declare expectedItemsAfter.`);
    }
    if (!deepEqual(action.expectedItemsAfter, profile.items)) {
      fail(
        `Composition vector '${caseId}' extendSession must leave profile items unchanged: expected ${JSON.stringify(profile.items)}, got ${JSON.stringify(action.expectedItemsAfter)}.`
      );
    }
    stats.sessionActions++;
    return;
  }

  if (action.type === "editProfile") {
    if (!Array.isArray(action.newItems)) {
      fail(`Composition vector '${caseId}' editProfile requires a newItems array.`);
    }
    if (typeof action.expectedAccepted !== "boolean") {
      fail(`Composition vector '${caseId}' editProfile requires a boolean expectedAccepted.`);
    }
    if (!Array.isArray(action.expectedItemsAfter)) {
      fail(`Composition vector '${caseId}' editProfile must explicitly declare expectedItemsAfter.`);
    }
    if (sameItemSet(profile.items, action.newItems)) {
      fail(
        `Composition vector '${caseId}' editProfile on '${action.profileId}' is a no-op (newItems has the same item set as existing items).`
      );
    }

    const isActive = activeIds.has(action.profileId);
    // B1 / SM-005: every active profile is read-only at every protection level; edits succeed only when inactive.
    const actualAccepted = !isActive;
    if (action.expectedAccepted !== actualAccepted) {
      fail(
        `Composition vector '${caseId}' editProfile on ${isActive ? "active" : "inactive"} profile '${action.profileId}' (protectionLevel: '${profile.protectionLevel ?? "unspecified"}') has expectedAccepted=${action.expectedAccepted}, but B1/SM-005 requires ${actualAccepted}.`
      );
    }

    const actualItemsAfter = actualAccepted ? [...action.newItems] : [...profile.items];
    if (!deepEqual(action.expectedItemsAfter, actualItemsAfter)) {
      fail(
        `Composition vector '${caseId}' editProfile expectedItemsAfter mismatch for '${action.profileId}': expected ${JSON.stringify(actualItemsAfter)}, got ${JSON.stringify(action.expectedItemsAfter)}.`
      );
    }

    if (isActive) {
      if (!profile.protectionLevel) {
        fail(`Composition vector '${caseId}' active editProfile on '${action.profileId}' must specify a protectionLevel.`);
      }
      const currentActiveProfiles = [...activeIds].map((id) => profilesById.get(id));
      assertDiscriminatingRejectionAssertions(
        caseId,
        currentActiveProfiles,
        action.profileId,
        action.newItems,
        beforeAssertions,
        afterAssertions
      );
      const operation = classifyActiveEditOperation(profile, action.newItems);
      stats.activeEditRejections++;
      stats.rejectedProtectionLevels.add(profile.protectionLevel);
      if (operation) {
        stats.coveredMatrix.add(`${operation}@${profile.protectionLevel}`);
      }
    } else {
      stats.inactiveEditAcceptances++;
    }

    profile.items = actualItemsAfter;
    return;
  }

  fail(`Composition vector '${caseId}' has unsupported action type '${String(action.type)}'.`);
}

function crossCheckCompositionVectors() {
  const vectors = JSON.parse(readFileSync(compositionVectorsPath, "utf8"));
  const schemaModes = new Set(defs.ProfileMode.enum);
  const schemaProtectionLevels = new Set(defs.ProtectionConfig.properties.level.enum);
  const seenIds = new Set();
  const stats = {
    activeEditRejections: 0,
    inactiveEditAcceptances: 0,
    sessionActions: 0,
    rejectedProtectionLevels: new Set(),
    coveredMatrix: new Set(),
  };

  for (const testCase of vectors.cases) {
    if (typeof testCase.id !== "string" || !testCase.id.length) {
      fail("Every composition vector must have a non-empty string id.");
    }
    if (seenIds.has(testCase.id)) {
      fail(`Duplicate composition vector id '${testCase.id}'.`);
    }
    seenIds.add(testCase.id);

    const profiles = testCase.activeProfiles || testCase.initialActiveProfiles || [];
    for (const p of profiles) {
      if (!schemaModes.has(p.mode)) {
        fail(`Composition vector '${testCase.id}' uses mode '${p.mode}' not in schema ProfileMode.`);
      }
      if (p.protectionLevel && !schemaProtectionLevels.has(p.protectionLevel)) {
        fail(`Composition vector '${testCase.id}' uses protectionLevel '${p.protectionLevel}' not in schema.`);
      }
      if (p.protectionLevels !== undefined) {
        if (!Array.isArray(p.protectionLevels)) {
          fail(`Composition vector '${testCase.id}' protectionLevels must be an array.`);
        }
        for (const lvl of p.protectionLevels) {
          if (!schemaProtectionLevels.has(lvl)) {
            fail(`Composition vector '${testCase.id}' uses protectionLevel '${lvl}' in protectionLevels not in schema.`);
          }
        }
      }
    }

    if (testCase.kind === "evaluate") {
      assertVectorEvaluations(testCase.id, "evaluate", testCase.activeProfiles, testCase.assertions, false);
    } else if (testCase.kind === "evaluate-multi-category") {
      assertVectorEvaluations(testCase.id, "evaluate-multi-category", testCase.activeProfiles, testCase.assertions, true);
    } else if (testCase.kind === "transition" || testCase.kind === "transition-sequence") {
      const expandedRuns = expandProfileProtectionLevels(testCase.id, testCase.initialActiveProfiles || []);
      for (const runProfiles of expandedRuns) {
        const profilesById = new Map();
        const activeIds = new Set();
        for (const p of runProfiles) {
          if (!Array.isArray(p.items)) {
            fail(`Composition vector '${testCase.id}' profile '${p.id}' must define an items array.`);
          }
          profilesById.set(p.id, {
            id: p.id,
            mode: p.mode,
            protectionLevel: p.protectionLevel,
            items: [...p.items],
          });
          activeIds.add(p.id);
        }

        const getActiveProfiles = () => [...activeIds].map((id) => profilesById.get(id));
        assertVectorEvaluations(testCase.id, "beforeAssertions", getActiveProfiles(), testCase.beforeAssertions, false);

        if (testCase.kind === "transition") {
          applyTransitionAction(
            testCase.id,
            profilesById,
            activeIds,
            testCase.action,
            stats,
            testCase.beforeAssertions,
            testCase.afterAssertions
          );
          assertVectorEvaluations(testCase.id, "afterAssertions", getActiveProfiles(), testCase.afterAssertions, false);
        } else {
          if (!Array.isArray(testCase.steps) || testCase.steps.length === 0) {
            fail(`Composition vector '${testCase.id}' transition-sequence must define a non-empty steps array.`);
          }
          let prevAssertions = testCase.beforeAssertions;
          testCase.steps.forEach((step, index) => {
            applyTransitionAction(
              `${testCase.id}#step[${index}]`,
              profilesById,
              activeIds,
              step.action,
              stats,
              prevAssertions,
              step.afterAssertions
            );
            assertVectorEvaluations(
              `${testCase.id}#step[${index}]`,
              "afterAssertions",
              getActiveProfiles(),
              step.afterAssertions,
              false
            );
            prevAssertions = step.afterAssertions;
          });
        }
      }
    } else {
      fail(`Composition vector '${testCase.id}' has unsupported kind '${String(testCase.kind)}'.`);
    }
  }

  const missingMatrixEntries = [];
  for (const op of REQUIRED_ACTIVE_EDIT_OPERATIONS) {
    for (const level of schemaProtectionLevels) {
      const key = `${op}@${level}`;
      if (!stats.coveredMatrix.has(key)) {
        missingMatrixEntries.push(key);
      }
    }
  }
  if (missingMatrixEntries.length > 0) {
    fail(
      `Composition vectors must cover the complete 3x4 active-edit rejection matrix (operations x protection levels); missing: ${missingMatrixEntries.join(", ")}.`
    );
  }
  if (stats.inactiveEditAcceptances < 1) {
    fail("Composition vectors must include at least one post-deactivation (inactive) editProfile acceptance case.");
  }

  // Verify valid example profiles align with allowlist-and-blocklist-overlap vector
  const studyProfile = JSON.parse(readFileSync(join(validExamplesDir, "profile-study-allowlist.json"), "utf8"));
  const sleepProfile = JSON.parse(readFileSync(join(validExamplesDir, "profile-sleep-blocklist.json"), "utf8"));
  const localSessions = JSON.parse(readFileSync(join(validExamplesDir, "device-local-sessions.json"), "utf8"));

  const activeIds = new Set(localSessions.activeSessions.map((s) => s.profileId));
  if (!activeIds.has(studyProfile.profileId) || !activeIds.has(sleepProfile.profileId)) {
    fail("device-local-sessions.json must reference both 'study' and 'sleep' profiles.");
  }

  const overlapCase = vectors.cases.find((c) => c.id === "allowlist-and-blocklist-overlap");
  if (!overlapCase) {
    fail("Expected case 'allowlist-and-blocklist-overlap' in test-vectors/profile-composition.json.");
  }

  for (const assertion of overlapCase.assertions) {
    const actual = evaluateWebsiteComposition([studyProfile, sleepProfile], assertion.item);
    if (actual !== assertion.expected) {
      fail(
        `Composition mismatch for '${assertion.item}': expected '${assertion.expected}', got '${actual}'.`
      );
    }
  }

  return { count: vectors.cases.length, stats };
}

// Exercise both bounds directly, so an unrelated invalid property cannot mask a missing constraint.
for (const [definition, field, min, max] of [
  ["FrictionConfig", "waitSeconds", 0, 1800],
  ["PasswordProtectionConfig", "recoveryWaitMinutes", 1, 30],
  ["EmergencyExitConfig", "maxUsesPerPeriod", 1, 10],
  ["EmergencyExitConfig", "delayMinutes", 1, 60],
]) {
  const rule = defs[definition].properties[field];
  for (const value of [min - 1, min, max, max + 1]) {
    const valid = validateValue(value, rule).length === 0;
    if (valid !== (value >= min && value <= max)) fail(`Incorrect boundary: ${definition}.${field} = ${value}`);
  }
}

// Check the date/time definitions directly so another invalid field cannot
// hide an acceptance or rejection of the calendar value itself.
for (const [definition, cases] of [
  ["UtcTimestamp", [
    ["2000-02-29T23:59:59.123456789-03:30", true],
    ["0000-01-01T00:00:00Z", true], ["2026-01-01T00:00:00+23:59", true],
    ["2026-02-30T08:00:00Z", false], ["2100-02-29T08:00:00+05:45", false],
    ["2026-04-31T08:00:00Z", false], ["2026-12-01T24:00:00Z", false],
    ["2016-12-31T23:59:60Z", false], ["2026-01-01T00:00:00+24:00", false],
    ["2026-01-01T00:00:00+05:60", false], ["2026-01-01T00:00:00.1234567890Z", false],
  ]],
  ["IsoDate", [
    ["0001-01-01", true], ["0099-12-31", true], ["9999-12-31", true], ["2000-02-29", true],
    ["0000-01-01", false], ["1900-02-29", false], ["2026-04-31", false],
  ]],
]) {
  for (const [value, valid] of cases) {
    if ((validateValue(value, defs[definition]).length === 0) !== valid) {
      fail(`Incorrect calendar validation: ${definition} '${value}'`);
    }
  }
}

function checkProfileNameLengths() {
  const path = resolve(repoRoot, "test-vectors", "profile-name-length.json");
  const suite = JSON.parse(readFileSync(path, "utf8"));
  if (suite.version !== 1 || suite.suite !== "profile-name-length" || !Array.isArray(suite.cases) || !suite.cases.length) {
    fail("Invalid profile-name-length vector suite.");
  }
  const fixture = JSON.parse(readFileSync(join(validExamplesDir, "profile-study-allowlist.json"), "utf8"));
  const seen = new Set();
  const mismatches = [];
  for (const { id, unit, copies, valid } of suite.cases) {
    if (typeof id !== "string" || !id || seen.has(id) || typeof unit !== "string"
        || !Number.isSafeInteger(copies) || copies < 0 || typeof valid !== "boolean") {
      fail("Malformed or duplicate profile name length case.");
    }
    seen.add(id);
    const doc = { ...fixture, name: unit.repeat(copies) };
    const accepted = validateValue(doc, schema).length === 0;
    if (accepted !== valid) mismatches.push(id);
  }
  if (mismatches.length) fail(`Incorrect profile name length cases: ${mismatches.join(", ")}.`);
  console.log(`PASS: Profile name length (${suite.cases.length} shared cases).`);
}

checkProfileNameLengths();

// Check the actual website-rule field; unlike raw URLs, stored patterns include their wildcard and root dot.
const idnHost = Array(9).fill("\u{10428}".repeat(14)).join(".");
const suffix = ["\u{10428}".repeat(14), ...Array(3).fill("a".repeat(60)), "b".repeat(54)].join(".");
for (const [pattern, valid] of [
  [idnHost, true], ["*." + suffix + ".", true], ["*." + suffix + "a.", false], ["", false],
]) {
  if ((validateValue({ hostPattern: pattern }, defs.WebsiteRule).length === 0) !== valid) {
    fail("Incorrect website host pattern length.");
  }
}

const restWeekdays = defs.ProfileDocument.properties.restWeekdays;
for (const [value, valid] of [
  [[], true], [["mon", "sun"], true], [["tue", "tue"], false],
  [["monday"], false], [[0], false], [null, false],
]) {
  if ((validateValue(value, restWeekdays).length === 0) !== valid) fail("Incorrect profile rest weekday rule.");
}

// Run all checks
const schedule = defs.ScheduleTrigger;
const ordinary = { id: "window", enabled: true, daysOfWeek: ["mon"], startTime: "09:15", endTime: "09:16", allDay: false };
const { allDay: omitted, ...noAllDay } = ordinary;
for (const [entry, valid] of [
  [ordinary, true], [{ ...ordinary, endTime: "10:15" }, true],
  [{ ...ordinary, endTime: "09:15" }, false], [{ ...ordinary, endTime: "09:15", allDay: true }, true],
  [{ ...ordinary, endTime: "09:15\n" }, false], [noAllDay, false], [{ ...ordinary, timeZone: null }, false],
]) {
  if ((validateValue(entry, schedule).length === 0) !== valid) fail("Incorrect all-day or schedule endpoint rule.");
}

function localMinute(n) {
  return String(Math.floor(n / 60)).padStart(2, "0") + ":" + String(n % 60).padStart(2, "0");
}
for (let minute = 0; minute < 1440; minute++) {
  const startTime = localMinute(minute);
  const nextMinute = localMinute((minute + 1) % 1440);
  if (!validateValue({ ...ordinary, startTime, endTime: startTime }, schedule).length
      || validateValue({ ...ordinary, startTime, endTime: nextMinute }, schedule).length) {
    fail("Equal/adjacent schedule endpoints not distinguished at " + startTime);
  }
}

const structureErrors = validateSchemaStructure(schema);
if (structureErrors.length > 0) {
  fail(`Schema structure errors:\n  - ${structureErrors.join("\n  - ")}`);
}
console.log(`PASS: Draft 2020-12 schema structure valid (${Object.keys(defs).length} definitions).`);

const validFiles = readdirSync(validExamplesDir).filter((f) => f.endsWith(".json")).sort();
if (validFiles.length === 0) {
  fail("No valid example files found.");
}
for (const file of validFiles) {
  const fullPath = join(validExamplesDir, file);
  const doc = JSON.parse(readFileSync(fullPath, "utf8"));
  const errs = validateValue(doc, schema);
  if (errs.length > 0) {
    fail(`Valid example '${relative(repoRoot, fullPath)}' failed validation:\n  - ${errs.join("\n  - ")}`);
  }
  console.log(`PASS (valid):   ${file}`);
}

const invalidFiles = readdirSync(invalidExamplesDir).filter((f) => f.endsWith(".json")).sort();
if (invalidFiles.length === 0) {
  fail("No invalid example files found.");
}
for (const file of invalidFiles) {
  const fullPath = join(invalidExamplesDir, file);
  const doc = JSON.parse(readFileSync(fullPath, "utf8"));
  const errs = validateValue(doc, schema);
  if (errs.length === 0) {
    fail(`Invalid example '${relative(repoRoot, fullPath)}' unexpectedly passed validation!`);
  }
  console.log(`PASS (rejected): ${file} -> ${errs[0]}`);
}

const { count: vectorCount, stats: vectorStats } = crossCheckCompositionVectors();
console.log(
  `PASS: Aligned with ${relative(repoRoot, compositionVectorsPath).replace(/\\/g, "/")} (${vectorCount} cases checked; ${vectorStats.activeEditRejections} active edit rejections covering ${vectorStats.coveredMatrix.size}/12 matrix combinations across [${[...vectorStats.rejectedProtectionLevels].join(", ")}], ${vectorStats.inactiveEditAcceptances} post-deactivation edit acceptance, ${vectorStats.sessionActions} session actions; overlap case verified against example profiles).`
);
console.log(
  `All checks passed: ${validFiles.length} valid examples accepted, ${invalidFiles.length} invalid examples rejected.`
);
