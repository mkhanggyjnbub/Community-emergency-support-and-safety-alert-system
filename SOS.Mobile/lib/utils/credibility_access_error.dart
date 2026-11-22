String? credibilityAccessMessage(
  String? code, {
  int? retryAfterSeconds,
}) => switch (code) {
  'CREDIBILITY_FEATURE_RESTRICTED' =>
    'Your credibility score is too low to use this feature.',
  'CREDIBILITY_READ_ONLY' =>
    'This feature is currently read-only for your credibility level.',
  'CREDIBILITY_REVIEW_REQUIRED' =>
    'This action must be reviewed before it can take effect.',
  'CREDIBILITY_RATE_LIMITED' => retryAfterSeconds != null
      ? 'Your credibility quota is exhausted. Try again in '
            '$retryAfterSeconds ${retryAfterSeconds == 1 ? 'second' : 'seconds'}.'
      : 'This action is temporarily limited for your credibility level.',
  'ACCOUNT_SUSPENDED' =>
    'Your account is suspended and cannot use this feature.',
  _ => null,
};
