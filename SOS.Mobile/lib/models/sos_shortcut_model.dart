enum SosShortcutType { family, medical, fire, police, other }

class SosShortcutItem {
  const SosShortcutItem({
    required this.name,
    required this.type,
    this.notifyContacts = false,
    this.notifySafetyCircle = false,
    this.useContactSettings = true,
    this.autoRecordEvidence = false,
  });

  final String name;
  final SosShortcutType type;
  final bool notifyContacts;
  final bool notifySafetyCircle;
  final bool useContactSettings;
  final bool autoRecordEvidence;

  static List<SosShortcutItem?> defaults() => const [
    SosShortcutItem(name: 'Family', type: SosShortcutType.family),
    SosShortcutItem(name: 'Medical', type: SosShortcutType.medical),
    SosShortcutItem(name: 'Fire', type: SosShortcutType.fire),
    SosShortcutItem(name: 'Police', type: SosShortcutType.police),
  ];
}
