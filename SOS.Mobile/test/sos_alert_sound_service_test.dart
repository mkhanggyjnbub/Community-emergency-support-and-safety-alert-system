import 'package:community_emergency_sos/services/sos_alert_sound_service.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('plays the ended sound for every SOS close notification type', () {
    expect(SosAlertSoundService.isSosEndedNotification('sos_safe'), isTrue);
    expect(
      SosAlertSoundService.isSosEndedNotification('sos_cancelled'),
      isTrue,
    );
    expect(SosAlertSoundService.isSosEndedNotification('sos_alert'), isFalse);
  });
}
