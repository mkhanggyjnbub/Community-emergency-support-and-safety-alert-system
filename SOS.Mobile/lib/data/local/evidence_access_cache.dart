import 'package:shared_preferences/shared_preferences.dart';

import '../../models/evidence_model.dart';

class EvidenceAccessCache {
  const EvidenceAccessCache();

  String _enabledKey(String userId) => 'evidence_access_${userId}_enabled';
  String _pinKey(String userId) => 'evidence_access_${userId}_has_pin';

  Future<void> save(String userId, EvidenceAccessStatus status) async {
    final preferences = await SharedPreferences.getInstance();
    await preferences.setBool(_enabledKey(userId), status.isEnabled);
    await preferences.setBool(_pinKey(userId), status.hasPin);
  }

  Future<EvidenceAccessStatus?> read(String userId) async {
    final preferences = await SharedPreferences.getInstance();
    final enabled = preferences.getBool(_enabledKey(userId));
    final hasPin = preferences.getBool(_pinKey(userId));
    if (enabled == null || hasPin == null) return null;
    return EvidenceAccessStatus(isEnabled: enabled, hasPin: hasPin);
  }
}
