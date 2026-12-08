import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "UT067-01 validator.isRequired returns true": "[UT596-01] ValidatorIsRequired_True_ReturnsTrue",
  "UT067-02 validator.isRequired returns false": "[UT596-02] ValidatorIsRequired_False_ReturnsFalse",
  "UT067-03 validator.isRequired returns false": "[UT596-03] ValidatorIsRequired_False_ReturnsFalse",
  "UT068-01 validator.isEmail returns true": "[UT595-01] ValidatorIsEmail_True_ReturnsTrue",
  "UT068-02 validator.isEmail returns false": "[UT595-02] ValidatorIsEmail_False_ReturnsFalse",
  "UT068-03 validator.isEmail returns false": "[UT595-03] ValidatorIsEmail_False_ReturnsFalse",
  "UT069-01 validator.isStrongPassword returns true": "[UT597-01] ValidatorIsStrongPassword_True_ReturnsTrue",
  "UT069-02 validator.isStrongPassword returns false": "[UT597-02] ValidatorIsStrongPassword_False_ReturnsFalse",
  "UT069-03 validator.isStrongPassword returns false": "[UT597-03] ValidatorIsStrongPassword_False_ReturnsFalse",
  "UT069-04 validator.isStrongPassword returns false": "[UT597-04] ValidatorIsStrongPassword_False_ReturnsFalse",
  "UT069-05 validator.isStrongPassword returns false": "[UT597-05] ValidatorIsStrongPassword_False_ReturnsFalse",
  "UT069-06 validator.isStrongPassword returns true": "[UT597-06] ValidatorIsStrongPassword_True_ReturnsTrue",
  "UT069-07 validator.isStrongPassword returns false": "[UT597-07] ValidatorIsStrongPassword_False_ReturnsFalse",
  "UT070-01 normalizeContactPhone returns the expected normalized value": "[UT070-01] NormalizeContactPhone_TheExpectedNormalizedValue_ReturnsTheExpectedNormalizedValue",
  "UT070-02 normalizeContactPhone returns the expected normalized value": "[UT070-02] NormalizeContactPhone_TheExpectedNormalizedValue_ReturnsTheExpectedNormalizedValue",
  "UT070-03 normalizeContactPhone returns the expected normalized value": "[UT070-03] NormalizeContactPhone_TheExpectedNormalizedValue_ReturnsTheExpectedNormalizedValue",
  "UT070-04 normalizeContactPhone returns the expected normalized value": "[UT070-04] NormalizeContactPhone_TheExpectedNormalizedValue_ReturnsTheExpectedNormalizedValue",
  "UT080-01 accountPageLink serializes values into an encoded fragment": "[UT080-01] AccountPageLink_AccountPageLinkSerializesValuesIntoAnEncodedFragment_AccountPageLinkSerializesValuesIntoAnEncodedFragment",
  "UT080-02 accountPageLink omits the fragment for an empty parameter object": "[UT080-02] AccountPageLink_AccountPageLinkOmitsTheFragmentForAnEmptyParameterObject_AccountPageLinkOmitsTheFragmentForAnEmptyParameterObject",
  "UT081-01 accountPageParameters reads a static-host fragment": "[UT081-01] AccountPageParameters_AccountPageParametersReadsAStaticHostFragment_AccountPageParametersReadsAStaticHostFragment",
  "UT081-02 accountPageParameters lets a legacy query override the same fragment key": "[UT081-02] AccountPageParameters_AccountPageParametersLetsALegacyQueryOverrideTheSameFragmentKey_AccountPageParametersLetsALegacyQueryOverrideTheSameFragmentKey",
  "UT081-03 accountPageParameters returns an empty collection without search or hash": "[UT081-03] AccountPageParameters_AnEmptyCollectionWithoutSearchOrHash_ReturnsAnEmptyCollectionWithoutSearchOrHash",
  "UT082-01 avatarDataUrl uses the last two Unicode name initials": "[UT082-01] AvatarDataUrl_AvatarDataUrlUsesTheLastTwoUnicodeNameInitials_AvatarDataUrlUsesTheLastTwoUnicodeNameInitials",
  "UT082-02 avatarDataUrl escapes an unsafe initial before embedding it in SVG": "[UT082-02] AvatarDataUrl_AvatarDataUrlEscapesAnUnsafeInitialBeforeEmbeddingItInSVG_AvatarDataUrlEscapesAnUnsafeInitialBeforeEmbeddingItInSVG",
  "UT082-03 avatarDataUrl uses a question mark for a blank name": "[UT082-03] AvatarDataUrl_AvatarDataUrlUsesAQuestionMarkForABlankName_AvatarDataUrlUsesAQuestionMarkForABlankName"
};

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
    test(reportCaseTitle(`${id} validator.isRequired returns ${expected}`, reportTitles), () => {
      expect(validator.isRequired(value)).toBe(expected);
    });
  }

  for (const [id, value, expected] of [
    ["UT068-01", "user@example.com", true],
    ["UT068-02", "user@example", false],
    ["UT068-03", " user@example.com ", false],
  ]) {
    test(reportCaseTitle(`${id} validator.isEmail returns ${expected}`, reportTitles), () => {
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
    test(reportCaseTitle(`${id} validator.isStrongPassword returns ${expected}`, reportTitles), () => {
      expect(validator.isStrongPassword(value)).toBe(expected);
    });
  }

  for (const [id, value, expected] of [
    ["UT070-01", " 0912345678 ", "0912345678"],
    ["UT070-02", "0212345678", null],
    ["UT070-03", "   ", null],
    ["UT070-04", null, null],
  ]) {
    test(reportCaseTitle(`${id} normalizeContactPhone returns the expected normalized value`, reportTitles), () => {
      expect(normalizeContactPhone(value)).toBe(expected);
    });
  }

  test(reportCaseTitle("UT080-01 accountPageLink serializes values into an encoded fragment", reportTitles), () => {
    expect(accountPageLink("user-detail", { id: "A&B/1", type: "staff" }))
      .toBe("user-detail.html#id=A%26B%2F1&type=staff");
  });

  test(reportCaseTitle("UT080-02 accountPageLink omits the fragment for an empty parameter object", reportTitles), () => {
    expect(accountPageLink("user-create")).toBe("user-create.html");
  });

  test(reportCaseTitle("UT081-01 accountPageParameters reads a static-host fragment", reportTitles), () => {
    const parameters = accountPageParameters(new URL("https://example.test/user-detail.html#?id=A%26B&type=staff"));
    expect(Object.fromEntries(parameters)).toEqual({ id: "A&B", type: "staff" });
  });

  test(reportCaseTitle("UT081-02 accountPageParameters lets a legacy query override the same fragment key", reportTitles), () => {
    const location = new URL("https://example.test/user-detail.html?id=query&type=user#id=fragment&type=staff");
    expect(Object.fromEntries(accountPageParameters(location))).toEqual({ id: "query", type: "user" });
  });

  test(reportCaseTitle("UT081-03 accountPageParameters returns an empty collection without search or hash", reportTitles), () => {
    expect([...accountPageParameters(new URL("https://example.test/user-detail.html"))]).toEqual([]);
  });

  test(reportCaseTitle("UT082-01 avatarDataUrl uses the last two Unicode name initials", reportTitles), () => {
    const svg = decodeURIComponent(avatarDataUrl("Nguyễn Minh Ánh").split(",", 2)[1]);
    expect(svg).toContain(">MÁ</text>");
  });

  test(reportCaseTitle("UT082-02 avatarDataUrl escapes an unsafe initial before embedding it in SVG", reportTitles), () => {
    const svg = decodeURIComponent(avatarDataUrl("<script>").split(",", 2)[1]);
    expect(svg).toContain(">&lt;</text>");
    expect(svg).not.toContain("<script>");
  });

  test(reportCaseTitle("UT082-03 avatarDataUrl uses a question mark for a blank name", reportTitles), () => {
    const svg = decodeURIComponent(avatarDataUrl("   ").split(",", 2)[1]);
    expect(svg).toContain(">?</text>");
  });
});
