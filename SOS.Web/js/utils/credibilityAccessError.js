const CREDIBILITY_ERROR_CODES = new Set([
  "CREDIBILITY_FEATURE_RESTRICTED",
  "CREDIBILITY_READ_ONLY",
  "CREDIBILITY_REVIEW_REQUIRED",
  "CREDIBILITY_RATE_LIMITED",
  "ACCOUNT_SUSPENDED",
]);

export function credibilityAccessErrorMessage(error) {
  if (!CREDIBILITY_ERROR_CODES.has(error?.code)) return null;

  switch (error.code) {
    case "ACCOUNT_SUSPENDED":
      return "Your account is suspended and cannot use this feature.";
    case "CREDIBILITY_READ_ONLY":
      return "This feature is currently read-only for your credibility level.";
    case "CREDIBILITY_REVIEW_REQUIRED":
      return "This action must be reviewed before it can take effect.";
    case "CREDIBILITY_RATE_LIMITED":
      if (Number.isFinite(Number(error.data?.maxUsage))) {
        const reset = error.data?.resetAt
          ? ` Try again after ${new Date(error.data.resetAt).toLocaleString()}.`
          : "";
        return `You have used the ${error.data.maxUsage}-action credibility quota.${reset}`;
      }
      return "This action is temporarily limited for your credibility level.";
    default: {
      const requiredScore = Number(error.data?.requiredScore);
      return Number.isFinite(requiredScore) && requiredScore > 0
        ? `This feature requires a credibility score of at least ${requiredScore}.`
        : "Your credibility score is too low to use this feature.";
    }
  }
}
