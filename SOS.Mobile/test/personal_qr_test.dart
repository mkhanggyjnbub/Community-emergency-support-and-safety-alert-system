import 'dart:convert';

import 'package:community_emergency_sos/app/routes.dart';
import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/data/repositories/profile_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/presentation/components/notification_bell.dart';
import 'package:community_emergency_sos/presentation/components/personal_qr.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:community_emergency_sos/providers/profile_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:qr_flutter/qr_flutter.dart';

const user = UserModel(
  id: 'A',
  fullName: 'Nguyễn Văn An',
  email: 'private@example.test',
  connectionCode: 'CODE1234',
);
String token() =>
    'e30.${base64Url.encode(utf8.encode(jsonEncode({'sub': 'A', 'exp': DateTime.now().millisecondsSinceEpoch ~/ 1000 + 3600})))}.test';

class Profiles implements ProfileRepository {
  bool fail = false;
  @override
  Future<UserModel> getProfile() async {
    if (fail) throw Exception('Unable to load profile');
    return user;
  }

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class Sessions implements SessionRepository, MutableSessionRepository {
  @override
  Future<void> establishSession(UserModel user, String token) async {}
  @override
  Future<void> writeCurrentUser(UserModel user) async {}
  @override
  Future<void> clearSession() async {}
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class Notifications implements NotificationRepository {
  @override
  Future<void> deleteNotification(String id) => throw UnimplementedError();

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

void main() {
  late SessionProvider session;
  late ProfileProvider profile;
  late NotificationProvider notifications;
  late Profiles repository;
  Object? scannerArguments;
  Future<void> mount(WidgetTester tester, {bool cached = true}) async {
    session = SessionProvider(Sessions());
    await session.establishSession(
      cached
          ? user
          : const UserModel(
              id: 'A',
              fullName: 'Nguyễn Văn An',
              email: 'private@example.test',
            ),
      token(),
    );
    repository = Profiles();
    profile = ProfileProvider(repository, session);
    notifications = NotificationProvider(Notifications());
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider.value(value: session),
          ChangeNotifierProvider.value(value: profile),
          ChangeNotifierProvider.value(value: notifications),
        ],
        child: MaterialApp(
          home: const Scaffold(appBar: AppBarForTest()),
          routes: {
            AppRoutes.safetyCircleJoin: (context) {
              scannerArguments = ModalRoute.of(context)?.settings.arguments;
              return const Scaffold(
                body: Text('Existing Safety Circle scanner flow'),
              );
            },
          },
        ),
      ),
    );
  }

  tearDown(() {
    profile.dispose();
    session.dispose();
    notifications.dispose();
  });

  // Mục đích: nút QR cá nhân xuất hiện ở vị trí dễ thấy trên header dùng chung.
  testWidgets('[UT096-03] ViewPersonalQr_SharedHeader_PlacesQrBeforeNotifications', (
    tester,
  ) async {
    // Arrange: Tạo màn hình có phiên đăng nhập và header chung.
    // Act: Mở widget màn hình.
    await mount(tester);
    // Assert: Nút QR nằm bên trái thông báo và không có lỗi layout.
    expect(
      tester.getCenter(find.byTooltip('View Personal QR')).dx,
      lessThan(tester.getCenter(find.byIcon(Icons.notifications_outlined)).dx),
    );
    expect(tester.takeException(), isNull);
  });
  // Mục đích: QR chỉ chứa connection code, không tiết lộ email cá nhân.
  testWidgets(
    '[UT096-04] ViewPersonalQr_OpenDialog_ShowsCodeWithoutPrivateEmail',
    (tester) async {
      // Arrange: Profile có tên, connection code và email riêng tư.
      await mount(tester);
      // Act: Mở hộp QR.
      await tester.tap(find.byTooltip('View Personal QR'));
      await tester.pumpAndSettle();
      // Assert: Chỉ tên và connection code xuất hiện trong payload QR.
      expect(find.byType(AlertDialog), findsOneWidget);
      expect(find.text('Nguyễn Văn An'), findsOneWidget);
      expect(
        tester
            .widget<PersonalQrImage>(find.byType(PersonalQrImage))
            .connectionCode,
        'CODE1234',
      );
      expect(find.text('private@example.test'), findsNothing);
      await tester.tap(find.byTooltip('Close'));
      await tester.pumpAndSettle();
      expect(find.byType(AlertDialog), findsNothing);
    },
  );
  // Mục đích: thao tác quét từ hộp QR dùng lại luồng Safety Circle hiện hành.
  testWidgets(
    '[UT096-05] ViewPersonalQr_ScanAction_OpensExistingScannerFlow',
    (tester) async {
      // Arrange: Mở hộp QR trong phiên đăng nhập hợp lệ.
      await mount(tester);
      await tester.tap(find.byTooltip('View Personal QR'));
      await tester.pumpAndSettle();
      // Act: Nhấn Scan QR Code.
      await tester.tap(find.text('Scan QR Code'));
      await tester.pumpAndSettle();
      // Assert: Hộp QR đóng và luồng quét hiện hữu được mở.
      expect(find.byType(AlertDialog), findsNothing);
      expect(find.text('Existing Safety Circle scanner flow'), findsOneWidget);
      expect(scannerArguments, isTrue);
      expect(tester.takeException(), isNull);
    },
  );
  // Mục đích: hộp QR và nút quét vẫn vừa màn hình điện thoại nhỏ.
  testWidgets('[UT096-06] ViewPersonalQr_CompactViewport_KeepsQrAndScanVisible', (
    tester,
  ) async {
    // Arrange: Cấu hình viewport 320x480.
    tester.view.physicalSize = const Size(320, 480);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    // Act: Mở hộp QR và cuộn tới nút quét.
    await mount(tester);
    await tester.tap(find.byTooltip('View Personal QR'));
    await tester.pumpAndSettle();
    final scan = find.text('Scan QR Code');
    await tester.ensureVisible(scan);
    // Assert: Nút quét nhìn thấy và QR không vượt chiều rộng giới hạn.
    expect(scan, findsOneWidget);
    expect(
      tester.getSize(find.byType(PersonalQrImage)).width,
      lessThanOrEqualTo(220),
    );
    expect(tester.takeException(), isNull);
  });
  // Mục đích: thử lại khi thiếu mã QR và đóng dữ liệu nhạy cảm sau logout.
  testWidgets('[UT096-07] ViewPersonalQr_MissingCodeRetryAndLogout_ClosesDialog', (
    tester,
  ) async {
    // Arrange: Phiên chưa có mã cache và repository tạm lỗi.
    await mount(tester, cached: false);
    repository.fail = true;
    // Act: Mở hộp QR rồi thử lại khi repository phục hồi.
    await tester.tap(find.byTooltip('View Personal QR'));
    await tester.pumpAndSettle();
    // Assert: Lỗi được hiển thị; retry khôi phục QR rồi logout đóng hộp.
    expect(find.textContaining('Unable to load profile'), findsOneWidget);
    expect(find.byType(QrImageView), findsNothing);
    repository.fail = false;
    await tester.tap(find.text('Retry'));
    await tester.pumpAndSettle();
    expect(
      tester
          .widget<PersonalQrImage>(find.byType(PersonalQrImage))
          .connectionCode,
      'CODE1234',
    );
    await session.signOut();
    await tester.pumpAndSettle();
    expect(find.byType(AlertDialog), findsNothing);
    expect(find.byType(QrImageView), findsNothing);
    expect(tester.takeException(), isNull);
  });
}

class AppBarForTest extends StatelessWidget implements PreferredSizeWidget {
  const AppBarForTest({super.key});
  @override
  Size get preferredSize => const Size.fromHeight(kToolbarHeight);
  @override
  Widget build(BuildContext context) => AppBar(
    title: const Text('Community SOS'),
    actions: const [NotificationBell()],
  );
}
