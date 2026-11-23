import { test } from "vitest";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

test("map forms leave expiration optional and do not prefill a deadline", async () => {
  const html = await readFile(new URL("../pages/map/map.html", import.meta.url), "utf8");
  const page = await readFile(new URL("../js/pages/mapPage.js", import.meta.url), "utf8");

  assert.equal((html.match(/name="expiresAt" type="datetime-local"/g) || []).length, 3);
  assert.doesNotMatch(html, /name="expiresAt" type="datetime-local" required/);
  assert.match(html, /Leave blank to keep the checkpoint active until it is turned off manually/);
  assert.match(html, /Leave blank to keep the route active until it is turned off manually/);
  assert.match(html, /Leave blank to keep the danger zone active until it is turned off manually/);
  assert.doesNotMatch(page, /Date\.now\(\) \+ 24 \* 60 \* 60 \* 1000/);
  assert.match(page, /!item\.expiresAt \|\| Date\.parse\(item\.expiresAt\) > now/);
});
