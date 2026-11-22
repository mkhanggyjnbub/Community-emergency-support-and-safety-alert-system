import 'package:community_emergency_sos/data/repositories/sos_countdown_timer_repository.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  setUp(() {
    SharedPreferences.setMockInitialValues({});
  });

  test('stores countdown durations separately for each user', () async {
    const repository = LocalSosCountdownTimerRepository();

    await repository.saveDurationSeconds('user-1', 30);
    await repository.saveDurationSeconds('user-2', 90);

    expect(await repository.getDurationSeconds('user-1'), 30);
    expect(await repository.getDurationSeconds('user-2'), 90);
  });

  test('deletes only the selected user countdown duration', () async {
    const repository = LocalSosCountdownTimerRepository();
    await repository.saveDurationSeconds('user-1', 30);
    await repository.saveDurationSeconds('user-2', 90);

    await repository.deleteDuration('user-1');

    expect(await repository.getDurationSeconds('user-1'), isNull);
    expect(await repository.getDurationSeconds('user-2'), 90);
  });

  test('rejects countdown durations outside one second to 24 hours', () async {
    const repository = LocalSosCountdownTimerRepository();

    await expectLater(
      repository.saveDurationSeconds('user-1', 0),
      throwsArgumentError,
    );
    await expectLater(
      repository.saveDurationSeconds('user-1', 86401),
      throwsArgumentError,
    );
  });
}
