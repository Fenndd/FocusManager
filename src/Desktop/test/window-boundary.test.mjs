import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import test from "node:test";

const load = async (relative) => JSON.parse(await readFile(new URL(relative, import.meta.url), "utf8"));

test("the production window only gets the narrow local capability", async () => {
  const config = await load("../src-tauri/tauri.conf.json");
  const capability = await load("../src-tauri/capabilities/main-local.json");
  assert.deepEqual(config.app.security.capabilities, ["main-local"]);
  assert.deepEqual(config.app.windows.map(({ label }) => label), ["main"]);
  assert.equal(config.app.windows[0].useHttpsScheme, true);
  assert.match(config.app.security.csp, /https:\/\/ipc\.localhost/);
  assert.equal(config.app.withGlobalTauri ?? false, false);
  assert.deepEqual(capability.windows, ["main"]);
  assert.equal(capability.local, true);
  assert.equal(capability.remote, undefined);
  assert.deepEqual(capability.permissions, [
    "allow-agent-snapshot", "allow-set-study-mode", "allow-ui-bootstrap",
    "core:event:allow-listen", "core:event:allow-unlisten",
  ]);
  assert.doesNotMatch(config.app.security.csp, /unsafe-inline|unsafe-eval|\*/);
  assert.equal(config.bundle.active, false);
});
