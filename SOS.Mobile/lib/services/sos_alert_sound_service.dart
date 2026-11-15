import 'package:audioplayers/audioplayers.dart';
import 'package:flutter/foundation.dart';

class SosAlertSoundService {
  SosAlertSoundService({AudioPlayer? player})
    : _player = player ?? AudioPlayer();

  static const alertAssetPath = 'audio/sos_alert.mp3';
  static const safeAssetPath = 'audio/sos_safe.mp3';
  static const supportContinuedAssetPath = 'audio/support_continued.mp3';

  static bool isSosEndedNotification(String notificationType) =>
      notificationType == 'sos_safe' || notificationType == 'sos_cancelled';

  final AudioPlayer _player;
  final Set<String> _playedNotificationIds = <String>{};
  bool _disposed = false;

  Future<void> play(
    String notificationId, {
    String assetPath = alertAssetPath,
  }) async {
    if (_disposed || !_playedNotificationIds.add(notificationId)) return;
    try {
      await _player.stop();
      await _player.play(AssetSource(assetPath));
    } catch (error) {
      debugPrint(
        'SOS alert sound is unavailable. Add assets/$assetPath: $error',
      );
    }
  }

  void clearSession() => _playedNotificationIds.clear();

  Future<void> dispose() async {
    _disposed = true;
    _playedNotificationIds.clear();
    await _player.dispose();
  }
}
