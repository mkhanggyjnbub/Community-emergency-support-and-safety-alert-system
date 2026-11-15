class SosCloseReason {
  const SosCloseReason({required this.code, this.detail});

  static const safe = SosCloseReason(code: 'safe');
  static const accidental = SosCloseReason(code: 'accidental');

  final String code;
  final String? detail;
}
