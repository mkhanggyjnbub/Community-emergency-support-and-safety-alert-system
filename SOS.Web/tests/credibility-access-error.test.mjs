import { test } from "vitest";
import assert from "node:assert/strict";
import { credibilityAccessErrorMessage } from "../js/utils/credibilityAccessError.js";

test("credibility restriction uses stable code and structured required score", () => {
  assert.equal(
    credibilityAccessErrorMessage({
      code: "CREDIBILITY_FEATURE_RESTRICTED",
      data: { requiredScore: 50 },
      message: "server wording can change",
    }),
    "This feature requires a credibility score of at least 50.",
  );
});

test("unrelated errors are not treated as credibility restrictions", () => {
  assert.equal(
    credibilityAccessErrorMessage({ code: "DUPLICATE_COMMENT" }),
    null,
  );
});
