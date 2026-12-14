#!/usr/bin/env node
import { readdirSync, readFileSync } from "node:fs";
import { dirname, join, relative, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const scriptDir = dirname(fileURLToPath(import.meta.url));
const repoRoot = resolve(scriptDir, "..");
const schemaPath = resolve(scriptDir, "profile-data-model.schema.json");
const validExamplesDir = resolve(scriptDir, "examples/profile-model/valid");
const invalidExamplesDir = resolve(scriptDir, "examples/profile-model/invalid");
const compositionVectorsPath = resolve(repoRoot, "test-vectors/profile-composition.json");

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

function isValidFormat(value, format) {
  if (typeof value !== "string") return true;
  if (format === "date-time") {
    if (!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d{1,9})?(Z|[+-]\d{2}:\d{2})$/.test(value)) {
      return false;
    }
    return !Number.isNaN(Date.parse(value));
  }
  if (format === "date") {
    if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) {
      return false;
    }
    const [y, m, d] = value.split("-").map(Number);
    const dt = new Date(Date.UTC(y, m - 1, d));
    return dt.getUTCFullYear() === y && dt.getUTCMonth() === m - 1 && dt.getUTCDate() === d;
  }
  return true;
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
    if ("minLength" in subschema && value.length < subschema.minLength) {
      errors.push(`${path}: string length ${value.length} < minLength ${subschema.minLength}`);
    }
    if ("maxLength" in subschema && value.length > subschema.maxLength) {
      errors.push(`${path}: string length ${value.length} > maxLength ${subschema.maxLength}`);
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

// 3. Cross-check alignment with test-vectors/profile-composition.json (PRF-004, PRF-005)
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

function crossCheckCompositionVectors() {
  const vectors = JSON.parse(readFileSync(compositionVectorsPath, "utf8"));
  const schemaModes = new Set(defs.ProfileMode.enum);
  const schemaProtectionLevels = new Set(defs.ProtectionConfig.properties.level.enum);

  for (const testCase of vectors.cases) {
    const profiles = testCase.activeProfiles || testCase.initialActiveProfiles || [];
    for (const p of profiles) {
      if (!schemaModes.has(p.mode)) {
        fail(`Composition vector '${testCase.id}' uses mode '${p.mode}' not in schema ProfileMode.`);
      }
      if (p.protectionLevel && !schemaProtectionLevels.has(p.protectionLevel)) {
        fail(`Composition vector '${testCase.id}' uses protectionLevel '${p.protectionLevel}' not in schema.`);
      }
    }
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

  return vectors.cases.length;
}

// Run all checks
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

const vectorCount = crossCheckCompositionVectors();
console.log(
  `PASS: Aligned with test-vectors/profile-composition.json (${vectorCount} cases checked; overlap case verified against example profiles).`
);
console.log(
  `All checks passed: ${validFiles.length} valid examples accepted, ${invalidFiles.length} invalid examples rejected.`
);
