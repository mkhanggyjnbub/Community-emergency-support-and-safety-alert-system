import 'package:community_emergency_sos/services/sos_alert_sound_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "plays the ended sound for every SOS close notification type": "[UT512-01] SosAlertSoundService_PlaysTheEndedSoundForEverySOSCloseNotificationType_PlaysTheEndedSoundForEverySOSCloseNotificationType"
};


void main() {
  test(reportCaseTitle('plays the ended sound for every SOS close notification type', reportTitles), () {
    expect(SosAlertSoundService.isSosEndedNotification('sos_safe'), isTrue);
    expect(
      SosAlertSoundService.isSosEndedNotification('sos_cancelled'),
      isTrue,
    );
    expect(SosAlertSoundService.isSosEndedNotification('sos_alert'), isFalse);
  });
}
