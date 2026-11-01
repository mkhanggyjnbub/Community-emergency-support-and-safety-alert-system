import { describe, expect, test } from "vitest";
import { validator } from "../js/utils/validator.js";
import { normalizeContactPhone } from "../js/utils/contactPhone.js";
import { accountPageLink, accountPageParameters } from "../js/utils/accountNavigation.js";
import { avatarDataUrl } from "../js/utils/avatar.js";

describe("Report 5 Web utility functions", () => {
  for (const [id, value, expected] of [
    ["UT067-01", " a ", true],
    ["UT067-02", null, false],
    ["UT067-03", "\t\r\n ", false],
  ]) {
    test(`${id} validator.isRequired returns ${expected}`, () => {
      expect(validator.isRequired(value)).toBe(expected);
    });
  }

  for (const [id, value, expected] of [
    ["UT068-01", "user@example.com", true],
    ["UT068-02", "user@example", false],
    ["UT068-03", " user@example.com ", false],
  ]) {
    test(`${id} validator.isEmail returns ${expected}`, () => {
      expect(validator.isEmail(value)).toBe(expected);
    });
  }

  for (const [id, value, expected] of [
    ["UT069-01", "StrongPassword1!", true],
    ["UT069-02", "lowercase1!", false],
    ["UT069-03", "UPPERCASE1!", false],
    ["UT069-04", "NoNumber!", false],
    ["UT069-05", "NoSpecial1", false],
    ["UT069-06", "Aa1!aaaa", true],
    ["UT069-07", "Aa1!aaa", false],
  ]) {
    test(`${id} validator.isStrongPassword returns ${expected}`, () => {
      expect(validator.isStrongPassword(value)).toBe(expected);
    });
  }

  for (const [id, value, expected] of [
    ["UT070-01", " 0912345678 ", "0912345678"],
    ["UT070-02", "0212345678", null],
    ["UT070-03", "   ", null],
    ["UT070-04", null, null],
  ]) {
    test(`${id} normalizeContactPhone returns the expected normalized value`, () => {
      expect(normalizeContactPhone(value)).toBe(expected);
    });
  }

  test("UT080-01 accountPageLink serializes values into an encoded fragment", () => {
    expect(accountPageLink("user-detail", { id: "A&B/1", type: "staff" }))
      .toBe("user-detail.html#id=A%26B%2F1&type=staff");
  });

  test("UT080-02 accountPageLink omits the fragment for an empty parameter object", () => {
    expect(accountPageLink("user-create")).toBe("user-create.html");
  });

  test("UT081-01 accountPageParameters reads a static-host fragment", () => {
    const parameters = accountPageParameters(new URL("https://example.test/user-detail.html#?id=A%26B&type=staff"));
    expect(Object.fromEntries(parameters)).toEqual({ id: "A&B", type: "staff" });
  });

  test("UT081-02 accountPageParameters lets a legacy query override the same fragment key", () => {
    const location = new URL("https://example.test/user-detail.html?id=query&type=user#id=fragment&type=staff");
    expect(Object.fromEntries(accountPageParameters(location))).toEqual({ id: "query", type: "user" });
  });

  test("UT081-03 accountPageParameters returns an empty collection without search or hash", () => {
    expect([...accountPageParameters(new URL("https://example.test/user-detail.html"))]).toEqual([]);
  });

  test("UT082-01 avatarDataUrl uses the last two Unicode name initials", () => {
    const svg = decodeURIComponent(avatarDataUrl("Nguyễn Minh Ánh").split(",", 2)[1]);
    expect(svg).toContain(">MÁ</text>");
  });

  test("UT082-02 avatarDataUrl escapes an unsafe initial before embedding it in SVG", () => {
    const svg = decodeURIComponent(avatarDataUrl("<script>").split(",", 2)[1]);
    expect(svg).toContain(">&lt;</text>");
    expect(svg).not.toContain("<script>");
  });

  test("UT082-03 avatarDataUrl uses a question mark for a blank name", () => {
    const svg = decodeURIComponent(avatarDataUrl("   ").split(",", 2)[1]);
    expect(svg).toContain(">?</text>");
  });
});
