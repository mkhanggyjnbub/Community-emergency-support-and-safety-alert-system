import 'package:community_emergency_sos/data/repositories/sos_countdown_timer_repository.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  setUp(() {
    SharedPreferences.setMockInitialValues({});
  });

  // Chức năng UC-7.1; UC-7.3; cấp độ Integration. Mục đích: kiểm tra hai người dùng lưu 30 và 90 giây trong SharedPreferences giả lập; kết quả mong đợi: mỗi người đọc lại đúng thời lượng của mình.
  // Arrange: chuẩn bị hai người dùng lưu 30 và 90 giây trong SharedPreferences giả lập; Act: gọi LocalSosCountdownTimerRepository.saveDurationSeconds; getDurationSeconds; Assert: mỗi người đọc lại đúng thời lượng của mình.
  test('[UT150-09] ViewSOSCountdownTimer_TwoOwners_ReadsOwnDuration', () async {
    const repository = LocalSosCountdownTimerRepository();

    await repository.saveDurationSeconds('user-1', 30);
    await repository.saveDurationSeconds('user-2', 90);

    expect(await repository.getDurationSeconds('user-1'), 30);
    expect(await repository.getDurationSeconds('user-2'), 90);
  });

  // Chức năng UC-7.5; cấp độ Integration. Mục đích: kiểm tra hai người dùng đã lưu thời lượng khác nhau; kết quả mong đợi: chỉ thời lượng chủ được chọn bị xóa.
  // Arrange: chuẩn bị hai người dùng đã lưu thời lượng khác nhau; Act: gọi LocalSosCountdownTimerRepository.deleteDuration; getDurationSeconds; Assert: chỉ thời lượng chủ được chọn bị xóa.
  test(
    '[UT150-10] DeleteSOSCountdownTimer_OneOwner_PreservesOtherOwner',
    () async {
      const repository = LocalSosCountdownTimerRepository();
      await repository.saveDurationSeconds('user-1', 30);
      await repository.saveDurationSeconds('user-2', 90);

      await repository.deleteDuration('user-1');

      expect(await repository.getDurationSeconds('user-1'), isNull);
      expect(await repository.getDurationSeconds('user-2'), 90);
    },
  );

  // Chức năng UC-7.3; cấp độ Integration. Mục đích: kiểm tra thử lưu 0 giây và 86401 giây; kết quả mong đợi: cả hai lần đều ném ArgumentError.
  // Arrange: chuẩn bị thử lưu 0 giây và 86401 giây; Act: gọi LocalSosCountdownTimerRepository.saveDurationSeconds; Assert: cả hai lần đều ném ArgumentError.
  test(
    '[UT150-11] CreateSOSCountdownTimer_OutsideValidDuration_RejectsInput',
    () async {
      const repository = LocalSosCountdownTimerRepository();

      await expectLater(
        repository.saveDurationSeconds('user-1', 0),
        throwsArgumentError,
      );
      await expectLater(
        repository.saveDurationSeconds('user-1', 86401),
        throwsArgumentError,
      );
    },
  );
}
