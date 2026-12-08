import 'package:community_emergency_sos/app/theme.dart';
import 'package:community_emergency_sos/presentation/screens/sos/sos_countdown_timer_screen.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  // Chức năng UC-7.1; UC-7.3; cấp độ Widget. Mục đích: kiểm tra màn hình chưa có thời lượng và người dùng nhấn thêm rồi lưu; kết quả mong đợi: hiện bộ chọn và lưu 30 giây với nút bắt đầu.
  // Arrange: chuẩn bị màn hình chưa có thời lượng và người dùng nhấn thêm rồi lưu; Act: gọi SosCountdownTimerScreen._editDuration; Assert: hiện bộ chọn và lưu 30 giây với nút bắt đầu.
  testWidgets(
    // Thiết kế nghiệm thu: UTD-07.03-02.
    '[UT150-01] CreateSOSCountdownTimer_EmptyState_SavesDefaultDuration',
    (tester) async {
      await tester.pumpWidget(
        _testApp(const SosCountdownTimerScreen(showBottomNavigation: false)),
      );

      expect(find.byKey(const Key('create-countdown-timer')), findsOneWidget);
      expect(find.byKey(const Key('start-countdown-timer')), findsNothing);

      await tester.tap(find.byKey(const Key('create-countdown-timer')));
      await tester.pumpAndSettle();
      expect(find.text('Create countdown timer'), findsOneWidget);
      expect(find.text('Hours'), findsOneWidget);
      expect(find.text('Minutes'), findsOneWidget);
      expect(find.text('Seconds'), findsOneWidget);

      await tester.tap(find.byKey(const Key('save-countdown-duration')));
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('saved-countdown-duration')), findsOneWidget);
      expect(find.text('00:00:30'), findsOneWidget);
      expect(find.byKey(const Key('start-countdown-timer')), findsOneWidget);
    },
  );

  // Chức năng UC-7.4; cấp độ Widget. Mục đích: kiểm tra đã có hẹn giờ 30 giây và người dùng tăng bánh chọn giờ; kết quả mong đợi: hiển thị 01:00:30 sau khi lưu.
  // Arrange: chuẩn bị đã có hẹn giờ 30 giây và người dùng tăng bánh chọn giờ; Act: gọi SosCountdownTimerScreen._editDuration; Assert: hiển thị 01:00:30 sau khi lưu.
  testWidgets(
    // Thiết kế nghiệm thu: UTD-07.04-01.
    '[UT150-02] UpdateSOSCountdownTimer_ExistingThirtySeconds_SavesHourChange',
    (tester) async {
      await tester.pumpWidget(
        _testApp(
          const SosCountdownTimerScreen(
            initialSeconds: 30,
            showBottomNavigation: false,
          ),
        ),
      );

      await tester.tap(find.byKey(const Key('edit-countdown-timer')));
      await tester.pumpAndSettle();
      await tester.drag(
        find.byKey(const Key('countdown-hours-wheel')),
        const Offset(0, -44),
      );
      await tester.pumpAndSettle();

      await tester.tap(find.byKey(const Key('save-countdown-duration')));
      await tester.pumpAndSettle();
      expect(find.text('01:00:30'), findsOneWidget);
    },
  );

  // Chức năng UC-7.5; cấp độ Widget. Mục đích: kiểm tra đã lưu hẹn giờ 30 giây và xác nhận xóa; kết quả mong đợi: ẩn nút bắt đầu, hiển thị 00:00:00 và cho phép tạo lại.
  // Arrange: chuẩn bị đã lưu hẹn giờ 30 giây và xác nhận xóa; Act: gọi SosCountdownTimerScreen._deleteTimer; Assert: ẩn nút bắt đầu, hiển thị 00:00:00 và cho phép tạo lại.
  testWidgets(
    // Thiết kế nghiệm thu: UTD-07.05-01.
    '[UT150-03] DeleteSOSCountdownTimer_ConfirmedDeletion_ReturnsToEmptyState',
    (tester) async {
      await tester.pumpWidget(
        _testApp(
          const SosCountdownTimerScreen(
            initialSeconds: 30,
            showBottomNavigation: false,
          ),
        ),
      );

      await tester.tap(find.byKey(const Key('delete-countdown-timer')));
      await tester.pumpAndSettle();

      expect(find.text('Delete countdown timer?'), findsOneWidget);
      expect(find.text('00:00:30'), findsOneWidget);

      await tester.tap(find.byKey(const Key('confirm-delete-countdown-timer')));
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('create-countdown-timer')), findsOneWidget);
      expect(find.text('00:00:00'), findsOneWidget);
      expect(find.byKey(const Key('saved-countdown-duration')), findsNothing);
      expect(find.byKey(const Key('start-countdown-timer')), findsNothing);
    },
  );

  // Chức năng UC-7.2; cấp độ Widget. Mục đích: kiểm tra bắt đầu từ ba giây rồi hủy sau một giây; kết quả mong đợi: không gọi SOS và phục hồi thời lượng ba giây.
  // Arrange: chuẩn bị bắt đầu từ ba giây rồi hủy sau một giây; Act: gọi SosCountdownTimerScreen._cancelCountdown; Assert: không gọi SOS và phục hồi thời lượng ba giây.
  testWidgets(
    // Thiết kế nghiệm thu: UTD-07.02-04.
    '[UT150-04] TriggerSOSCountdownTimer_CancelBeforeDeadline_DoesNotActivateSOS',
    (tester) async {
      var triggerCount = 0;
      await tester.pumpWidget(
        _testApp(
          SosCountdownTimerScreen(
            initialSeconds: 3,
            showBottomNavigation: false,
            onTimerElapsed: () => triggerCount++,
          ),
        ),
      );

      await tester.tap(find.byKey(const Key('start-countdown-timer')));
      await tester.pump(const Duration(seconds: 1));
      expect(find.text('00:00:02'), findsOneWidget);

      await tester.tap(find.byKey(const Key('cancel-countdown-timer')));
      await tester.pump(const Duration(seconds: 3));

      expect(triggerCount, 0);
      expect(find.text('00:00:03'), findsOneWidget);
      expect(find.byKey(const Key('start-countdown-timer')), findsOneWidget);
    },
  );

  // Chức năng UC-7.2; cấp độ Widget. Mục đích: kiểm tra bắt đầu hẹn giờ một giây và cho hết thời gian; kết quả mong đợi: gọi SOS đúng một lần rồi có thể bắt đầu lại.
  // Arrange: chuẩn bị bắt đầu hẹn giờ một giây và cho hết thời gian; Act: gọi SosCountdownTimerScreen._tick; _triggerSos; Assert: gọi SOS đúng một lần rồi có thể bắt đầu lại.
  testWidgets(
    // Thiết kế nghiệm thu: UTD-07.02-05.
    '[UT150-05] TriggerSOSCountdownTimer_ReachesZero_ActivatesSOSOnce',
    (tester) async {
      var triggerCount = 0;
      await tester.pumpWidget(
        _testApp(
          SosCountdownTimerScreen(
            initialSeconds: 1,
            showBottomNavigation: false,
            onTimerElapsed: () => triggerCount++,
          ),
        ),
      );

      await tester.tap(find.byKey(const Key('start-countdown-timer')));
      await tester.pump(const Duration(seconds: 1));
      await tester.pump();

      expect(triggerCount, 1);
      expect(find.byKey(const Key('start-countdown-timer')), findsOneWidget);
    },
  );

  // Chức năng UC-7.4; cấp độ Widget. Mục đích: kiểm tra hẹn giờ ban đầu đúng 24 giờ rồi mở bộ chỉnh sửa và lưu; kết quả mong đợi: giữ giá trị 24:00:00.
  // Arrange: chuẩn bị hẹn giờ ban đầu đúng 24 giờ rồi mở bộ chỉnh sửa và lưu; Act: gọi SosCountdownTimerScreen._editDuration; Assert: giữ giá trị 24:00:00.
  testWidgets(
    // Thiết kế nghiệm thu: UTD-07.04-02.
    '[UT150-06] UpdateSOSCountdownTimer_ExactlyTwentyFourHours_PreservesMaximum',
    (tester) async {
      await tester.pumpWidget(
        _testApp(
          const SosCountdownTimerScreen(
            initialSeconds: 86400,
            showBottomNavigation: false,
          ),
        ),
      );

      await tester.tap(find.byKey(const Key('edit-countdown-timer')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('save-countdown-duration')));
      await tester.pumpAndSettle();

      expect(find.text('24:00:00'), findsOneWidget);
    },
  );

  // Chức năng UC-7.2; cấp độ Widget. Mục đích: kiểm tra lần kích hoạt SOS đầu ném lỗi, lần hai thành công; kết quả mong đợi: hiển thị lỗi và phục hồi đồng hồ sau lần đầu, lần sau xóa lỗi.
  // Arrange: chuẩn bị lần kích hoạt SOS đầu ném lỗi, lần hai thành công; Act: gọi SosCountdownTimerScreen._triggerSos; Assert: hiển thị lỗi và phục hồi đồng hồ sau lần đầu, lần sau xóa lỗi.
  testWidgets(
    // Thiết kế nghiệm thu: UTD-07.02-06.
    '[UT150-08] TriggerSOSCountdownTimer_FirstActivationFails_RestoresAndRetries',
    (tester) async {
      var attempts = 0;
      await tester.pumpWidget(
        _testApp(
          SosCountdownTimerScreen(
            initialSeconds: 1,
            showBottomNavigation: false,
            onTimerElapsed: () async {
              attempts++;
              if (attempts == 1) throw StateError('SOS unavailable');
            },
          ),
        ),
      );
      final start = find.byKey(const Key('start-countdown-timer'));

      await tester.tap(start);
      await tester.pump(const Duration(seconds: 1));
      await tester.pumpAndSettle();

      expect(attempts, 1);
      expect(
        find.text('Unable to activate SOS. Please try again.'),
        findsOneWidget,
      );
      expect(find.text('00:00:01'), findsOneWidget);

      await tester.tap(start);
      await tester.pump(const Duration(seconds: 1));
      await tester.pumpAndSettle();

      expect(attempts, 2);
      expect(
        find.text('Unable to activate SOS. Please try again.'),
        findsNothing,
      );
    },
  );

  // Chức năng UC-7.1; cấp độ Widget. Mục đích: kiểm tra màn hình trống với vùng hiển thị 390 nhân 844; kết quả mong đợi: không lỗi bố cục và hiển thị nút tạo.
  // Arrange: chuẩn bị màn hình trống với vùng hiển thị 390 nhân 844; Act: gọi SosCountdownTimerScreen.build; Assert: không lỗi bố cục và hiển thị nút tạo.
  testWidgets(
    // Thiết kế nghiệm thu: UTD-07.01-01.
    '[UT150-07] ViewSOSCountdownTimer_NarrowViewport_RendersCreateControl',
    (tester) async {
      tester.view.physicalSize = const Size(390, 844);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);

      await tester.pumpWidget(
        _testApp(const SosCountdownTimerScreen(showBottomNavigation: false)),
      );

      expect(tester.takeException(), isNull);
      expect(
        find.byKey(const Key('create-countdown-timer-icon')),
        findsOneWidget,
      );
    },
  );
}

Widget _testApp(Widget home) => MaterialApp(theme: AppTheme.light, home: home);
