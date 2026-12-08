import 'dart:convert';
import 'dart:math';

import 'package:flutter_secure_storage/flutter_secure_storage.dart';

import '../../../services/android_login_identifier.dart';
import '../../models/staff_session.dart';

class SessionRepository {
  SessionRepository([this._storage = const FlutterSecureStorage()]);

  static const _sessionKey = 'staff_session';
  static const _installationKey = 'staff_installation';

  final FlutterSecureStorage _storage;
  Future<void> _lastWrite = Future<void>.value();

  Future<StaffSession?> read() async {
    final saved = await _storage.read(key: _sessionKey);
    return saved == null
        ? null
        : StaffSession.fromJson(jsonDecode(saved) as Map<String, dynamic>);
  }

  Future<void> save(StaffSession? value) {
    final write = _lastWrite.then(
      (_) => value == null
          ? _storage.delete(key: _sessionKey)
          : _storage.write(key: _sessionKey, value: jsonEncode(value.toJson())),
    );
    _lastWrite = write.then<void>((_) {}, onError: (Object _) {});
    return write;
  }

  Future<String> loginDeviceIdentifier() async {
    final androidIdentifier = await readAndroidLoginIdentifier('staff');
    if (androidIdentifier != null) return androidIdentifier;

    final existing = await _storage.read(key: _installationKey);
    if (existing != null) return existing;
    final random = Random.secure();
    final id = List.generate(
      32,
      (_) => random.nextInt(256).toRadixString(16).padLeft(2, '0'),
    ).join();
    await _storage.write(key: _installationKey, value: id);
    return id;
  }
}
