import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "credibility restriction uses stable code and structured required score": "[UT591-01] CredibilityAccessErrorMapping_CredibilityRestrictionUsesStableCodeAndStructuredRequiredScore_CredibilityRestrictionUsesStableCodeAndStructuredRequiredScore",
  "unrelated errors are not treated as credibility restrictions": "[UT591-02] CredibilityAccessErrorMapping_UnrelatedErrorsAreNotTreatedAsCredibilityRestrictions_UnrelatedErrorsAreNotTreatedAsCredibilityRestrictions"
};

import { test } from "vitest";
import assert from "node:assert/strict";
import { credibilityAccessErrorMessage } from "../js/utils/credibilityAccessError.js";

test(reportCaseTitle("credibility restriction uses stable code and structured required score", reportTitles), () => {
  assert.equal(
    credibilityAccessErrorMessage({
      code: "CREDIBILITY_FEATURE_RESTRICTED",
      data: { requiredScore: 50 },
      message: "server wording can change",
    }),
    "This feature requires a credibility score of at least 50.",
  );
});

test(reportCaseTitle("unrelated errors are not treated as credibility restrictions", reportTitles), () => {
  assert.equal(
    credibilityAccessErrorMessage({ code: "DUPLICATE_COMMENT" }),
    null,
  );
});
