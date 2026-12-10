import 'package:community_emergency_sos/services/notification_permission_service.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "enabled Android app and channel do not show the guide": "[UT510-03] NotificationPermissionService_TheGuide_ShowTheGuide",
  "disabled app notifications open app settings": "[UT510-01] NotificationPermissionService_DisabledAppNotificationsOpenAppSettings_DisabledAppNotificationsOpenAppSettings",
  "disabled emergency channel opens channel settings": "[UT510-02] NotificationPermissionService_DisabledEmergencyChannelOpensChannelSettings_DisabledEmergencyChannelOpensChannelSettings"
};


void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  const channel = MethodChannel('test/notification_settings');
  final messenger =
      TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger;

  setUp(() {
    SharedPreferences.setMockInitialValues({
      'notification_settings_guide_opened': true,
    });
  });
  tearDown(() => messenger.setMockMethodCallHandler(channel, null));

  test(reportCaseTitle('enabled Android app and channel do not show the guide', reportTitles), () async {
    messenger.setMockMethodCallHandler(channel, (call) async => true);
    final service = NotificationPermissionService(
      settingsChannel: channel,
      isAndroid: true,
    );

    expect(await service.shouldGuide(), isFalse);
  });

  test(reportCaseTitle('disabled app notifications open app settings', reportTitles), () async {
    final methods = <String>[];
    messenger.setMockMethodCallHandler(channel, (call) async {
      methods.add(call.method);
      return call.method == 'openAppSettings';
    });
    final service = NotificationPermissionService(
      settingsChannel: channel,
      isAndroid: true,
    );

    expect(await service.shouldGuide(), isTrue);
    expect(await service.requestAndOpenSettings(), isTrue);
    expect(methods, contains('openAppSettings'));
    expect(methods, isNot(contains('openChannelSettings')));
  });

  test(reportCaseTitle('disabled emergency channel opens channel settings', reportTitles), () async {
    final methods = <String>[];
    messenger.setMockMethodCallHandler(channel, (call) async {
      methods.add(call.method);
      return call.method != 'isEmergencyChannelEnabled';
    });
    final service = NotificationPermissionService(
      settingsChannel: channel,
      isAndroid: true,
    );

    expect(await service.shouldGuide(), isTrue);
    expect(await service.requestAndOpenSettings(), isTrue);
    expect(methods, contains('openChannelSettings'));
  });
}
