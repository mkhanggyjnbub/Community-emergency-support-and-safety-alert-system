// @vitest-environment jsdom
import { expect, test } from "vitest";
import { attachBasicProfilePreview } from "../js/components/sosUserProfile.js";

test("creator preview supports pointer and keyboard and renders basic data only", () => {
  const trigger = document.createElement("button");
  const wrapper = attachBasicProfilePreview(trigger, {
    fullName: "Map Creator", role: "Supporter", avatarUrl: "https://example.test/avatar.png",
    address: "Private address", email: "private@example.test",
  });
  const preview = wrapper.querySelector('[role="tooltip"]');
  expect(preview.hidden).toBe(true);
  trigger.dispatchEvent(new Event("pointerenter"));
  expect(preview.hidden).toBe(false);
  expect(preview.textContent).toBe("Map CreatorSupporter");
  expect(preview.querySelector("img").src).toBe("https://example.test/avatar.png");
  trigger.dispatchEvent(new Event("pointerleave"));
  expect(preview.hidden).toBe(true);
  trigger.dispatchEvent(new Event("focus"));
  expect(preview.hidden).toBe(false);
  trigger.dispatchEvent(new KeyboardEvent("keydown", { key: "Escape" }));
  expect(preview.hidden).toBe(true);
});

test("unknown creator keeps the original element", () => {
  const trigger = document.createElement("span");
  expect(attachBasicProfilePreview(trigger, null)).toBe(trigger);
});

test("signed-in creator preview stacks avatar above name, role, and address", async () => {
  const trigger = document.createElement("button");
  const wrapper = attachBasicProfilePreview(trigger, { fullName: "Creator" }, async () => ({
    fullName: "Creator", role: "Supporter", address: "Cần Thơ", isVerified: true, status: "Active",
  }));
  const preview = wrapper.querySelector('[role="tooltip"]');
  trigger.dispatchEvent(new Event("focus"));
  await Promise.resolve();
  expect(preview.firstElementChild.tagName).toBe("IMG");
  expect([...preview.children].slice(1).map(item => item.textContent)).toEqual(["Creator", "Supporter", "Cần Thơ"]);
});
