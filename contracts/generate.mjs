#!/usr/bin/env node
import { mkdirSync, readFileSync, writeFileSync, existsSync } from "node:fs";
import { dirname, relative, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const scriptDir = dirname(fileURLToPath(import.meta.url));
const repoRoot = resolve(scriptDir, "..");
const schemaPath = resolve(scriptDir, "ui-agent-ipc.schema.json");
const csharpOutPath = resolve(repoRoot, "src/Windows/FocusManager.Contracts/Messages.g.cs");
const tsOutPath = resolve(scriptDir, "generated/ts/ipc.ts");

const args = new Set(process.argv.slice(2));
const checkOnly = args.has("--check");

for (const arg of args) {
  if (arg !== "--check") {
    console.error(`Unknown argument: ${arg}`);
    console.error("Usage: node contracts/generate.mjs [--check]");
    process.exit(2);
  }
}

const schema = JSON.parse(readFileSync(schemaPath, "utf8"));
const defs = schema.$defs;
if (!defs || typeof defs !== "object") {
  throw new Error("Schema is missing $defs.");
}

function toPascalCase(name) {
  if (!name) {
    throw new Error("Empty identifier name.");
  }
  return name[0].toUpperCase() + name.slice(1);
}

function extractRefName(ref) {
  const prefix = "#/$defs/";
  if (typeof ref !== "string" || !ref.startsWith(prefix)) {
    throw new Error(`Unsupported $ref: ${String(ref)}`);
  }
  const refName = ref.slice(prefix.length);
  if (!(refName in defs)) {
    throw new Error(`Unresolved $ref: ${ref}`);
  }
  return refName;
}

function resolvePropertySchema(propSchema) {
  if (propSchema.$ref) {
    return { kind: "ref", refName: extractRefName(propSchema.$ref), nullable: false };
  }

  if (Array.isArray(propSchema.anyOf)) {
    const nullBranch = propSchema.anyOf.find((branch) => branch.type === "null");
    const nonNullBranches = propSchema.anyOf.filter((branch) => branch.type !== "null");
    if (nonNullBranches.length !== 1) {
      throw new Error(`Unsupported anyOf shape: ${JSON.stringify(propSchema.anyOf)}`);
    }
    const inner = resolvePropertySchema(nonNullBranches[0]);
    return { ...inner, nullable: Boolean(nullBranch) || inner.nullable };
  }

  if (Array.isArray(propSchema.type)) {
    const nullable = propSchema.type.includes("null");
    const nonNullTypes = propSchema.type.filter((t) => t !== "null");
    if (nonNullTypes.length !== 1) {
      throw new Error(`Unsupported union type: ${JSON.stringify(propSchema.type)}`);
    }
    return { kind: "primitive", primitive: nonNullTypes[0], nullable };
  }

  if (propSchema.type === "array") {
    if (!propSchema.items) {
      throw new Error("Array schema is missing items.");
    }
    return {
      kind: "array",
      items: resolvePropertySchema(propSchema.items),
      nullable: false,
    };
  }

  if (typeof propSchema.type === "string") {
    return { kind: "primitive", primitive: propSchema.type, nullable: false };
  }

  throw new Error(`Unsupported property schema: ${JSON.stringify(propSchema)}`);
}

function toCSharpType(resolved) {
  let base;
  switch (resolved.kind) {
    case "ref":
      base = resolved.refName;
      break;
    case "array":
      base = `IReadOnlyList<${toCSharpType(resolved.items)}>`;
      break;
    case "primitive":
      switch (resolved.primitive) {
        case "boolean":
          base = "bool";
          break;
        case "string":
          base = "string";
          break;
        case "integer":
          base = "int";
          break;
        case "number":
          base = "double";
          break;
        default:
          throw new Error(`Unsupported primitive type for C#: ${resolved.primitive}`);
      }
      break;
    default:
      throw new Error(`Unsupported resolved kind: ${resolved.kind}`);
  }
  return resolved.nullable ? `${base}?` : base;
}

function toTypeScriptType(resolved) {
  let base;
  switch (resolved.kind) {
    case "ref":
      base = resolved.refName;
      break;
    case "array": {
      const itemTs = toTypeScriptType(resolved.items);
      base = resolved.items.nullable ? `(${itemTs})[]` : `${itemTs}[]`;
      break;
    }
    case "primitive":
      switch (resolved.primitive) {
        case "boolean":
          base = "boolean";
          break;
        case "string":
          base = "string";
          break;
        case "integer":
        case "number":
          base = "number";
          break;
        default:
          throw new Error(`Unsupported primitive type for TypeScript: ${resolved.primitive}`);
      }
      break;
    default:
      throw new Error(`Unsupported resolved kind: ${resolved.kind}`);
  }
  return resolved.nullable ? `${base} | null` : base;
}

function formatCSharpDefault(propSchema, isRequired, nullable) {
  if (Object.prototype.hasOwnProperty.call(propSchema, "default")) {
    const val = propSchema.default;
    if (val === null) return " = null";
    if (typeof val === "boolean") return ` = ${val ? "true" : "false"}`;
    if (typeof val === "number") return ` = ${val}`;
    if (typeof val === "string") return ` = ${JSON.stringify(val)}`;
    throw new Error(`Unsupported default value: ${JSON.stringify(val)}`);
  }
  if (!isRequired && nullable) {
    return " = null";
  }
  return "";
}

function generateCSharp() {
  const lines = [
    "// <auto-generated/>",
    "// Generated from contracts/ui-agent-ipc.schema.json by contracts/generate.mjs.",
    "// Do not edit this file manually; edit contracts/ui-agent-ipc.schema.json and run `node contracts/generate.mjs`.",
    "#nullable enable",
    "",
    "using System.Text.Json.Serialization;",
    "",
    "namespace FocusManager.Contracts;",
    "",
  ];

  for (const [defName, def] of Object.entries(defs)) {
    if (def.type === "integer" && Array.isArray(def.enum)) {
      const names = def["x-enumNames"];
      if (!Array.isArray(names) || names.length !== def.enum.length) {
        throw new Error(`Enum ${defName} must define x-enumNames matching enum length.`);
      }
      lines.push(`public enum ${defName}`);
      lines.push("{");
      for (let i = 0; i < def.enum.length; i++) {
        const comma = i < def.enum.length - 1 ? "," : "";
        lines.push(`    ${names[i]} = ${def.enum[i]}${comma}`);
      }
      lines.push("}");
      lines.push("");
      continue;
    }

    if (def.type === "string" && Array.isArray(def.enum)) {
      lines.push("[JsonConverter(typeof(WireStringEnumConverter<" + defName + ">))]");
      lines.push("public enum " + defName, "{");
      for (const value of def.enum) {
        lines.push("    [JsonStringEnumMemberName(" + JSON.stringify(value) + ")]");
        lines.push("    " + toPascalCase(value) + ",");
      }
      lines.push("}", "");
      continue;
    }

    if (def.type === "object") {
      const requiredSet = new Set(def.required ?? []);
      const propEntries = Object.entries(def.properties ?? {});
      const params = propEntries.map(([propName, propSchema]) => {
        const resolved = resolvePropertySchema(propSchema);
        const csType = toCSharpType(resolved);
        const csName = toPascalCase(propName);
        // A non-nullable optional field with no wire default must be omitted,
        // never sent as JSON null. Legacy fields with explicit nulls stay intact.
        if (!requiredSet.has(propName) && !resolved.nullable && !("default" in propSchema)) {
          return "[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] " +
            csType + "? " + csName + " = null";
        }
        const defaultClause = formatCSharpDefault(
          propSchema,
          requiredSet.has(propName),
          resolved.nullable,
        );
        return `${csType} ${csName}${defaultClause}`;
      });

      if (params.length <= 2) {
        lines.push(`public sealed partial record ${defName}(${params.join(", ")});`);
      } else {
        lines.push(`public sealed partial record ${defName}(`);
        for (let i = 0; i < params.length; i++) {
          const suffix = i < params.length - 1 ? "," : ");";
          lines.push(`    ${params[i]}${suffix}`);
        }
      }
      lines.push("");
      continue;
    }

    throw new Error(`Unsupported $defs entry ${defName}: ${JSON.stringify(def)}`);
  }

  return lines.join("\n");
}

function generateTypeScript() {
  const lines = [
    "// <auto-generated/>",
    "// Generated from contracts/ui-agent-ipc.schema.json by contracts/generate.mjs.",
    "// Do not edit this file manually; edit contracts/ui-agent-ipc.schema.json and run `node contracts/generate.mjs`.",
    "",
  ];

  for (const [defName, def] of Object.entries(defs)) {
    if (def.type === "integer" && Array.isArray(def.enum)) {
      const names = def["x-enumNames"];
      if (!Array.isArray(names) || names.length !== def.enum.length) {
        throw new Error(`Enum ${defName} must define x-enumNames matching enum length.`);
      }
      lines.push(`export const ${defName} = {`);
      for (let i = 0; i < def.enum.length; i++) {
        lines.push(`  ${names[i]}: ${def.enum[i]},`);
      }
      lines.push("} as const;");
      lines.push("");
      lines.push(`export type ${defName} = (typeof ${defName})[keyof typeof ${defName}];`);
      lines.push("");
      continue;
    }

    if (def.type === "string" && Array.isArray(def.enum)) {
      const literals = def.enum.map((value) => JSON.stringify(value));
      lines.push("export type " + defName + " = " + literals.join(" | ") + ";", "");
      continue;
    }

    if (def.type === "object") {
      const requiredSet = new Set(def.required ?? []);
      const propEntries = Object.entries(def.properties ?? {});
      lines.push(`export interface ${defName} {`);
      for (const [propName, propSchema] of propEntries) {
        const resolved = resolvePropertySchema(propSchema);
        const tsType = toTypeScriptType(resolved);
        const optional = requiredSet.has(propName) ? "" : "?";
        lines.push(`  ${propName}${optional}: ${tsType};`);
      }
      lines.push("}");
      lines.push("");
      continue;
    }

    throw new Error(`Unsupported $defs entry ${defName}: ${JSON.stringify(def)}`);
  }

  if (Array.isArray(schema.oneOf) && schema.oneOf.length > 0) {
    const unionMembers = schema.oneOf.map((branch) => extractRefName(branch.$ref));
    lines.push(`export type AgentIpcMessage = ${unionMembers.join(" | ")};`);
    lines.push("");
  }

  return lines.join("\n");
}

const outputs = [
  { path: csharpOutPath, content: generateCSharp() },
  { path: tsOutPath, content: generateTypeScript() },
];

if (checkOnly) {
  let hasDrift = false;
  for (const { path, content } of outputs) {
    const rel = relative(repoRoot, path).replaceAll("\\", "/");
    if (!existsSync(path)) {
      console.error(`Missing generated file: ${rel}`);
      hasDrift = true;
      continue;
    }
    const actual = readFileSync(path, "utf8").replaceAll("\r\n", "\n");
    if (actual !== content) {
      console.error(`Out-of-date generated file: ${rel}`);
      hasDrift = true;
    }
  }
  if (hasDrift) {
    console.error("Contract artifacts are out of date. Run `node contracts/generate.mjs`.");
    process.exit(1);
  }
  console.log("Contract artifacts are up to date.");
} else {
  for (const { path, content } of outputs) {
    mkdirSync(dirname(path), { recursive: true });
    writeFileSync(path, content, "utf8");
    const rel = relative(repoRoot, path).replaceAll("\\", "/");
    console.log(`Generated ${rel}`);
  }
}
