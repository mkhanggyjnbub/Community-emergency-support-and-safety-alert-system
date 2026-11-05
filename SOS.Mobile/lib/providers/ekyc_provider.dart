import 'dart:async';
import 'dart:math';
import 'package:flutter/foundation.dart';
import '../data/repositories/ekyc_repository.dart';
import '../models/ekyc_model.dart';
import '../models/app_failure.dart';
import 'session_provider.dart';

class EkycProvider extends ChangeNotifier {
  EkycProvider(this.repository, this.session) {
    version = session.sessionVersion;
    session.addListener(_changed);
  }
  final EkycRepository repository;
  final SessionProvider session;
  EkycConfiguration? configuration;
  EkycResult? result;
  String? error;
  bool busy = false,
      consent = false,
      loading = false,
      active = false,
      disposed = false;
  int version = 0, request = 0;
  Timer? timer;
  String? requestId;
  final Map<String, Uint8List> photos = {};
  bool get locked =>
      busy ||
      result?.isVerified == true ||
      result != null && result!.processingState != 'draft';
  bool get canSubmit =>
      !locked &&
      consent &&
      photos.length == 3 &&
      configuration?.available == true;
  void _notify() {
    if (!disposed) notifyListeners();
  }

  void _clearPhotos() {
    for (final photo in photos.values) {
      photo.fillRange(0, photo.length, 0);
    }
    photos.clear();
  }

  void _changed() {
    if (version == session.sessionVersion) return;
    version = session.sessionVersion;
    request++;
    timer?.cancel();
    _clearPhotos();
    result = null;
    configuration = null;
    busy = consent = loading = active = false;
    error = null;
    requestId = null;
    _notify();
  }

  bool _current(int value) =>
      !disposed &&
      active &&
      value == request &&
      version == session.sessionVersion;
  Future<void> open() async {
    active = true;
    final value = ++request;
    loading = true;
    _notify();
    try {
      if (!session.canUseRemoteServices) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Sign in online to verify your identity.',
        );
      }
      final config = await repository.configuration();
      if (!_current(value)) return;
      configuration = config;
      if (config.available) {
        await refresh();
      } else {
        error =
            'Identity verification setup is pending. Contact the administrator.';
      }
    } catch (e) {
      if (_current(value)) error = _message(e);
    } finally {
      if (_current(value)) {
        loading = false;
        _notify();
      }
    }
  }

  void closeScreen() {
    active = false;
    request++;
    timer?.cancel();
    _clearPhotos();
    consent = false;
  }

  void setConsent(bool value) {
    if (!locked) {
      consent = value;
      _notify();
    }
  }

  void setPhoto(String slot, Uint8List bytes) {
    if (locked ||
        !consent ||
        !active ||
        !['front', 'back', 'selfie'].contains(slot)) {
      bytes.fillRange(0, bytes.length, 0);
      return;
    }
    final previous = photos.remove(slot);
    previous?.fillRange(0, previous.length, 0);
    photos[slot] = bytes;
    _notify();
  }

  Future<bool> refresh() async {
    timer?.cancel();
    final value = request;
    try {
      final next = await repository.get(result?.id);
      if (!_current(value)) return false;
      result = next;
      busy = next?.processing == true;
      error = null;
      if (busy) {
        _clearPhotos();
        timer = Timer(const Duration(seconds: 3), () {
          unawaited(refresh());
        });
      }
      _notify();
      return true;
    } catch (e) {
      if (_current(value)) {
        error = _message(e);
        _notify();
      }
      return false;
    }
  }

  Future<void> submit() async {
    if (!canSubmit) return;
    final value = request;
    busy = true;
    error = null;
    _notify();
    bool uncertain = false;
    try {
      requestId ??= _uuid();
      if (result == null) {
        final created = await repository.create(
          requestId!,
          configuration!.consentVersion,
          configuration!.provider,
        );
        if (!_current(value)) return;
        result = created;
      }
      await repository.submit(result!.id, {
        for (final e in photos.entries) '${e.key}Image': e.value,
      });
      if (!_current(value)) return;
      _clearPhotos();
      uncertain = !await refresh();
    } catch (e) {
      if (!_current(value)) return;
      if (result != null) uncertain = !await refresh();
      error = _message(e);
    } finally {
      if (_current(value)) {
        busy = uncertain || result?.processing == true;
        _notify();
      }
    }
  }

  void reset() {
    if (busy || result?.isVerified == true) return;
    request++;
    timer?.cancel();
    result = null;
    requestId = null;
    consent = false;
    error = null;
    _clearPhotos();
    _notify();
  }

  static String _uuid() {
    final r = Random.secure();
    final b = List<int>.generate(16, (_) => r.nextInt(256));
    b[6] = (b[6] & 15) | 64;
    b[8] = (b[8] & 63) | 128;
    final s = b.map((n) => n.toRadixString(16).padLeft(2, '0')).join();
    return '${s.substring(0, 8)}-${s.substring(8, 12)}-${s.substring(12, 16)}-${s.substring(16, 20)}-${s.substring(20)}';
  }

  static String _message(Object e) => e is AppFailure
      ? e.message
      : 'Verification could not complete. Refresh the same session before retrying.';
  @override
  void dispose() {
    disposed = true;
    timer?.cancel();
    _clearPhotos();
    session.removeListener(_changed);
    super.dispose();
  }
}
