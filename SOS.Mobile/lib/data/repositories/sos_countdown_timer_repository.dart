import 'package:shared_preferences/shared_preferences.dart';

abstract interface class SosCountdownTimerRepository {
  Future<int?> getDurationSeconds(String ownerUserId);
  Future<void> saveDurationSeconds(String ownerUserId, int seconds);
  Future<void> deleteDuration(String ownerUserId);
}

class LocalSosCountdownTimerRepository implements SosCountdownTimerRepository {
  const LocalSosCountdownTimerRepository();

  static const int maximumDurationSeconds = 24 * 60 * 60;
  static const String _keyPrefix = 'sos_countdown_timer_seconds.';

  String _key(String ownerUserId) => '$_keyPrefix$ownerUserId';

  @override
  Future<int?> getDurationSeconds(String ownerUserId) async {
    final preferences = await SharedPreferences.getInstance();
    final seconds = preferences.getInt(_key(ownerUserId));
    if (seconds == null) return null;
    if (seconds < 1 || seconds > maximumDurationSeconds) {
      await preferences.remove(_key(ownerUserId));
      return null;
    }
    return seconds;
  }

  @override
  Future<void> saveDurationSeconds(String ownerUserId, int seconds) async {
    if (seconds < 1 || seconds > maximumDurationSeconds) {
      throw ArgumentError.value(
        seconds,
        'seconds',
        'Countdown duration must be between 1 second and 24 hours.',
      );
    }
    final preferences = await SharedPreferences.getInstance();
    await preferences.setInt(_key(ownerUserId), seconds);
  }

  @override
  Future<void> deleteDuration(String ownerUserId) async {
    final preferences = await SharedPreferences.getInstance();
    await preferences.remove(_key(ownerUserId));
  }
}
