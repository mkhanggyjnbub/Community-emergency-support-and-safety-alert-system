import 'package:community_emergency_sos/presentation/components/sos_completion_confirmation_popup.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('supports the SOS requester flow for Customer and Supporter', () {
    expect(isSupportedSosRequesterRole('Customer'), isTrue);
    expect(isSupportedSosRequesterRole('Supporter'), isTrue);
  });

  test('normalizes role text and rejects non-user roles', () {
    expect(isSupportedSosRequesterRole(' supporter '), isTrue);
    expect(isSupportedSosRequesterRole('Dispatcher'), isFalse);
    expect(isSupportedSosRequesterRole(null), isFalse);
  });
}
