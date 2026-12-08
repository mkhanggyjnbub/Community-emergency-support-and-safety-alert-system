// @vitest-environment jsdom
import { expect, test } from "vitest";
import { attachBasicProfilePreview } from "../js/components/sosUserProfile.js";

// Mục đích: xác minh ViewUserProfile_CreatorPreview_OpensWithPointerAndKeyboard khi hồ sơ người tạo có dữ liệu riêng tư.
// Arrange: hồ sơ người tạo có dữ liệu riêng tư. Act: mở/đóng preview. Assert: chỉ hiện tên, vai trò, ảnh và hỗ trợ bàn phím.
test("[UT135-06] ViewUserProfile_CreatorPreview_OpensWithPointerAndKeyboard", () => {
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

// Mục đích: xác minh ViewUserProfile_UnknownCreator_KeepsTrigger khi không có hồ sơ người tạo.
// Arrange: không có hồ sơ người tạo. Act: gắn preview. Assert: phần tử gốc được giữ.
test("[UT135-07] ViewUserProfile_UnknownCreator_KeepsTrigger", () => {
  const trigger = document.createElement("span");
  expect(attachBasicProfilePreview(trigger, null)).toBe(trigger);
});

// Mục đích: xác minh ViewUserProfile_SignedInCreator_ShowsPermittedDetails khi người dùng đăng nhập và loader trả hồ sơ.
// Arrange: người dùng đăng nhập và loader trả hồ sơ. Act: mở preview. Assert: ảnh, tên, vai trò và địa chỉ đúng thứ tự.
test("[UT135-08] ViewUserProfile_SignedInCreator_ShowsPermittedDetails", async () => {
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
