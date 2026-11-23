import { test } from "vitest";
import assert from "node:assert/strict";
import { readFile, readdir } from "node:fs/promises";
import { fileURLToPath } from "node:url";
import { mountLayout } from "../js/components/layout.js";
import { mountSidebar } from "../js/components/sidebar.js";

// This fixture supports the layout components' attribute selectors and event lifecycle.
class Element extends EventTarget {
  constructor(tag = "div", attributes = {}) {
    super();
    this.tag = tag;
    this.attributes = { ...attributes };
    this.children = [];
    this.dataset = new Proxy({}, {
      get: (_, key) => this.attributes[`data-${key.replace(/[A-Z]/g, (letter) => `-${letter.toLowerCase()}`)}`],
      set: (_, key, value) => {
        this.attributes[`data-${key.replace(/[A-Z]/g, (letter) => `-${letter.toLowerCase()}`)}`] = value;
        return true;
      },
    });
  }
  matches(selector) {
    if (selector.startsWith(".")) return this.attributes.class?.split(" ").includes(selector.slice(1));
    const [, tag, key, operator, value] = selector.match(/^(\w+)?\[([^\]=^]+)(?:(\^?=)"([^"]*)")?\]$/) ?? [];
    return (!tag || this.tag === tag) && key in this.attributes &&
      (!operator || (operator === "^=" ? this.attributes[key].startsWith(value) : this.attributes[key] === value));
  }
  querySelectorAll(selector) {
    const direct = selector.startsWith(":scope > ");
    const selected = direct ? selector.slice(9) : selector;
    const descendants = direct ? this.children : this.children.flatMap((child) => [child, ...child.descendants()]);
    return descendants.filter((child) => child.matches(selected));
  }
  descendants() { return this.children.flatMap((child) => [child, ...child.descendants()]); }
  querySelector(selector) { return this.querySelectorAll(selector)[0] ?? null; }
  closest(selector) { return this.matches(selector) ? this : this.parent?.closest(selector); }
  append(child) { child.parent = this; this.children.push(child); }
  prepend(child) { child.parent = this; this.children.unshift(child); }
  after(child) { child.parent = this.parent; this.parent.children.splice(this.parent.children.indexOf(this) + 1, 0, child); }
  remove() { this.parent.children = this.parent.children.filter((child) => child !== this); }
  setAttribute(key, value) { this.attributes[key] = value; }
  getAttribute(key) { return this.attributes[key] ?? null; }
  removeAttribute(key) { delete this.attributes[key]; }
  toggleAttribute(key, force) { if (force) this.setAttribute(key, ""); else this.removeAttribute(key); }
  focus() { document.activeElement = this; }
  set innerHTML(html) {
    this.children = [];
    for (const [, tag, source] of html.matchAll(/<(\w+)\b([^>]*)>/g)) {
      const attributes = Object.fromEntries([...source.matchAll(/([\w-]+)(?:="([^"]*)")?/g)].map(([, key, value]) => [key, value ?? ""]));
      this.append(new Element(tag, attributes));
    }
  }
}

function setup(layout) {
  globalThis.window = { location: new URL("https://example.test/pages/profile/profile.html") };
  globalThis.document = Object.assign(new EventTarget(), {
    createElement: (tag) => new Element(tag),
    getElementById: () => null,
    body: new Element("body"),
  });
  globalThis.fetch = async (url) => new Response(await readFile(fileURLToPath(url), "utf8"));
  const shell = new Element("div", { class: "app-shell", ...(layout ? { "data-layout": layout } : {}) });
  shell.append(new Element("main", { class: "page-content" }));
  return shell;
}

test("standard pages mount one header and footer, with no sidebar or duplicate containers on remount", async () => {
  const shell = setup();
  const session = { role: "Customer", loginType: "USER" };
  await mountLayout(shell, session);
  await mountLayout(shell, session);
  assert.deepEqual(shell.children.map((element) => element.tag), ["header", "main", "footer"]);
  assert.equal(shell.querySelectorAll('[data-component="sidebar"]').length, 0);
  assert.equal(shell.id, "top");
});

test("profile adds the account sidebar and keeps its mobile toggle and Escape behavior after remount", async () => {
  const shell = setup("profile");
  const session = { role: "Customer", loginType: "USER" };
  await mountLayout(shell, session);
  await mountLayout(shell, session);
  assert.deepEqual(shell.children.map((element) => element.tag), ["header", "aside", "main", "footer"]);
  const profileLink = shell.querySelector('[data-component="sidebar"]').querySelector('[data-nav-path="/pages/profile/profile.html"]');
  assert.equal(profileLink.getAttribute("aria-current"), "page");
  assert.equal(
    shell.querySelector('[data-component="sidebar"]').querySelector('[data-nav-path="/pages/evidence/evidence.html"]'),
    null,
  );
  assert.ok(
    shell.querySelector('[data-component="navbar"]').querySelector('[data-nav-path="/pages/evidence/evidence.html"]'),
  );
  const toggle = shell.querySelector("[data-navigation-toggle]");
  assert.equal(toggle.getAttribute("aria-controls"), "primary-navigation app-navigation");
  toggle.dispatchEvent(new Event("click"));
  assert.equal(toggle.getAttribute("aria-expanded"), "true");
  assert.equal(shell.getAttribute("data-navigation-open"), "");
  document.dispatchEvent(Object.assign(new Event("keydown"), { key: "Escape" }));
  assert.equal(toggle.getAttribute("aria-expanded"), "false");
  assert.equal(shell.getAttribute("data-navigation-open"), null);
  assert.equal(document.activeElement, toggle);
});

for (const [role, rescue] of [
  ["Customer", false],
  ["Supporter", true],
]) {
  test(`${role} retains header navigation without a staff sidebar`, async () => {
    const shell = setup();
    await mountLayout(shell, { role, loginType: "USER" });
    const header = shell.querySelector('[data-component="navbar"]');
    assert.equal(shell.querySelector('[data-component="sidebar"]'), null);
    assert.equal(!!header.querySelector("[data-staff-only]"), false);
    assert.equal(!!header.querySelector("[data-rescue-navigation]"), rescue);
    assert.equal(!!header.querySelector("[data-map-moderator-only]"), false);
    assert.equal(!!header.querySelector("[data-account-management]"), false);
    assert.equal(!!header.querySelector("[data-user-only]"), true);
    assert.equal(header.querySelector('[data-personal-qr]').hidden, false);
  });
}

for (const [role, moderation] of [
  ["Administrator", false],
  ["Dispatcher", false],
  ["MapModerator", true],
]) {
  test(`${role} uses a role-filtered staff sidebar with Dashboard and no Home`, async () => {
    const shell = setup();
    window.location = new URL(moderation
      ? "https://example.test/pages/map/checkpoint-moderation.html"
      : "https://example.test/pages/dashboard/dashboard.html");
    await mountLayout(shell, { role, loginType: "STAFF" });
    await mountLayout(shell, { role, loginType: "STAFF" });
    assert.equal(shell.dataset.layout, "staff");
    assert.deepEqual(shell.children.map((element) => element.tag), ["header", "aside", "main", "footer"]);
    const header = shell.querySelector('[data-component="navbar"]');
    const sidebar = shell.querySelector('[data-component="sidebar"]');
    assert.equal(header.querySelector("[data-primary-navigation]"), null);
    assert.equal(header.querySelector('[data-personal-qr]').hidden, true);
    assert.match(header.querySelector(".navbar__brand").href, /pages\/dashboard\/dashboard.html$/);
    assert.equal(sidebar.querySelector('[data-nav-path="/index.html"]'), null);
    assert.ok(sidebar.querySelector('[data-nav-path="/pages/dashboard/dashboard.html"]'));
    assert.ok(sidebar.querySelector('[data-nav-path="/pages/sos/sos-monitoring.html"]'));
    assert.ok(sidebar.querySelector('[data-nav-path="/pages/rescue/rescue-management.html"]'));
    assert.ok(sidebar.querySelector('[data-nav-path="/pages/map/map.html"]'));
    assert.equal(!!sidebar.querySelector("[data-map-moderator-only]"), moderation);
    assert.ok(sidebar.querySelector("[data-account-management]"));
    assert.equal(sidebar.querySelectorAll("[data-nav-path]").length, (moderation ? 7 : 5) + 1 + (role === 'Administrator' ? 1 : 0) + (['Administrator','Dispatcher'].includes(role) ? 1 : 0) + (role === 'Dispatcher' ? 1 : 0) + (role === 'Administrator' ? 4 : 0));
    assert.equal(!!sidebar.querySelector('[data-statistics-management]'), role === 'Administrator');
    assert.equal(!!sidebar.querySelector('[data-system-log]'), role === 'Administrator');
    assert.equal(!!sidebar.querySelector('[data-evidence-access-management]'), role === 'Administrator');
    assert.equal(!!sidebar.querySelector('[data-supporter-coordination]'), role === 'Dispatcher');
    assert.equal(sidebar.querySelector('[data-ekyc-review]'), null);
    assert.equal(!!sidebar.querySelector("[data-report-management]"), true);
    assert.equal(
      !!sidebar.querySelector('[data-nav-path="/pages/admin/violation-behaviors.html"]'),
      role === "Administrator",
    );
    assert.equal(
      !!sidebar.querySelector('[data-nav-path="/pages/admin/penalties.html"]'),
      role === "Administrator",
    );
    assert.equal(!!sidebar.querySelector("[data-supporter-registration-management]"), ["Administrator","Dispatcher"].includes(role));
    assert.equal(sidebar.querySelector('[aria-current="page"]').dataset.navPath,
      moderation ? "/pages/map/checkpoint-moderation.html" : "/pages/dashboard/dashboard.html");
    const toggle = header.querySelector("[data-navigation-toggle]");
    assert.equal(toggle.getAttribute("aria-controls"), "app-navigation");
    toggle.dispatchEvent(new Event("click"));
    assert.equal(shell.getAttribute("data-navigation-open"), "");
    document.dispatchEvent(Object.assign(new Event("keydown"), { key: "Escape" }));
    assert.equal(shell.getAttribute("data-navigation-open"), null);
  });
}

test("public layout keeps sign-in and hides protected account actions", async () => {
  setup();
  const root = new Element("body");
  root.append(new Element("header", { "data-component": "navbar" }));
  root.append(new Element("main"));
  root.append(new Element("footer", { "data-component": "footer" }));
  await mountLayout(root);
  assert.deepEqual(root.children.map((element) => element.tag), ["header", "main", "footer"]);
  assert.equal(root.querySelector("[data-profile-link]").hidden, true);
  assert.equal(root.querySelector("[data-notification-link]").hidden, true);
  assert.equal(root.querySelector('[data-personal-qr]').hidden, true);
  assert.equal(root.querySelector("[data-auth-link]").textContent, "Log in");
  assert.equal(root.querySelector("[data-staff-only]"), null);
  assert.equal(Boolean(root.querySelector("[data-user-only]")), false);
  assert.ok(root.querySelector('[data-nav-path="/pages/map/map.html"]'));
});

test("template failures surface an error", async () => {
  const shell = setup("profile");
  globalThis.fetch = async () => new Response("Unavailable", { status: 503 });
  await assert.rejects(mountLayout(shell), /Could not load shared .*503/);
  await assert.rejects(mountSidebar(new Element("aside")), /Could not load shared sidebar \(503\)/);
});

test("app pages use the shared entrypoint and leave sidebar mounting to the session", async () => {
  const root = new URL("../pages/", import.meta.url);
  const files = await readdir(root, { recursive: true });
  let shells = 0;
  for (const file of files.filter((file) => file.endsWith(".html"))) {
    const source = await readFile(new URL(file.replaceAll("\\", "/"), root), "utf8");
    assert.doesNotMatch(source, /data-component="sidebar"/, file);
    if (!source.includes('class="app-shell"')) continue;
    shells++;
    assert.equal(source.includes('data-layout="profile"'), file.replaceAll("\\", "/") === "profile/profile.html", file);
    assert.match(source, /src="\.\.\/\.\.\/js\/app\.js/, file);
    assert.doesNotMatch(source, /<header data-component="navbar"/, file);
  }
  assert.ok(shells > 0);
});


test("authenticated navigation exposes Profile and no logout action", async () => {
  for (const [role, loginType] of [["Customer", "USER"], ["Supporter", "USER"], ["Administrator", "STAFF"]]) {
    const root = setup();
    await mountLayout(root, { role, loginType });
    const navbar = root.querySelector('[data-component="navbar"]');
    assert.equal(navbar.querySelectorAll('[data-logout]').length, 0);
    assert.equal(navbar.querySelector('[data-auth-link]').hidden, true);
    assert.notEqual(navbar.querySelector('[data-profile-link]').hidden, true);
    assert.match(navbar.querySelector('[data-profile-link]').href, /pages\/profile\/profile.html$/);
  }
});
