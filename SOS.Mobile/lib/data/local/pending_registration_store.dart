import 'dart:convert';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import '../../models/pending_registration.dart';

abstract interface class PendingRegistrationStore {
  Future<PendingRegistration?> read();
  Future<void> write(PendingRegistration value);
  Future<void> clear();
}

class SecurePendingRegistrationStore implements PendingRegistrationStore {
  const SecurePendingRegistrationStore({
    FlutterSecureStorage storage = const FlutterSecureStorage(),
  }) : _storage = storage;
  final FlutterSecureStorage _storage;
  static const key = 'pending_email_verification_v1';
  @override
  Future<PendingRegistration?> read() async {
    final value = await _storage.read(key: key);
    if (value == null) return null;
    try {
      return PendingRegistration.fromJson(
        Map<String, dynamic>.from(jsonDecode(value) as Map),
      );
    } on FormatException {
      await clear();
      return null;
    } on TypeError {
      await clear();
      return null;
    }
  }

  @override
  Future<void> write(PendingRegistration value) =>
      _storage.write(key: key, value: jsonEncode(value.toJson()));
  @override
  Future<void> clear() => _storage.delete(key: key);
}
