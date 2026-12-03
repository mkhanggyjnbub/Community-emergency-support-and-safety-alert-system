import { cp, mkdir, readFile, rm, writeFile } from "node:fs/promises";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const webDirectory = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const outputDirectory = join(webDirectory, "dist");
const apiBaseUrl = process.env.VITE_API_BASE_URL?.trim() || "";
const configPath = join(webDirectory, "config", "apiConfig.js");
const config = await readFile(configPath, "utf8");
const environmentExpression = "import.meta.env?.VITE_API_BASE_URL";
const developmentExpression = "import.meta.env?.DEV";
for (const expression of [environmentExpression, developmentExpression]) {
  if (!config.includes(expression)) {
    throw new Error(`API configuration is missing the ${expression} expression.`);
  }
}

// Only clean the fixed build output inside SOS.Web.
if (resolve(outputDirectory) !== resolve(webDirectory, "dist")) {
  throw new Error("Build output must be SOS.Web/dist.");
}
await rm(outputDirectory, { recursive: true, force: true });
await mkdir(outputDirectory, { recursive: true });
for (const entry of ["index.html", "assets", "components", "config", "css", "js", "pages", "services"]) {
  await cp(join(webDirectory, entry), join(outputDirectory, entry), {
    recursive: true,
    filter: source => !source.endsWith("runtimeConfig.local.js"),
  });
}

// Native browser modules do not read host environment variables. Embed the
// public API origin at build time without introducing a bundler.
await writeFile(
  join(outputDirectory, "config", "apiConfig.js"),
  config
    .replaceAll(environmentExpression, () => JSON.stringify(apiBaseUrl))
    .replaceAll(developmentExpression, "false"),
);
console.log("Static Web build written to SOS.Web/dist.");
