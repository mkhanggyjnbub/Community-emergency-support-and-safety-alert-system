import 'package:community_emergency_sos/data/repositories/contact_repository.dart';
import 'package:community_emergency_sos/models/contact_model.dart';
import 'package:community_emergency_sos/services/emergency_communication_service.dart';
import 'package:community_emergency_sos/services/emergency_contact_dispatcher.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test(
    'sends configured SMS with location and calls contacts by priority',
    () async {
      final repository = _EmergencyContactRepositoryFake([
        _contact('second', '+84900000002', sms: true, call: true, priority: 2),
        _contact('first', '+84900000001', sms: true, call: true, priority: 1),
        _contact('disabled', '+84900000003', priority: 0),
      ]);
      final gateway = _EmergencyCommunicationGatewayFake(
        failingCalls: {'+84900000001'},
      );
      final dispatcher = DeviceEmergencyContactDispatcher(repository, gateway);

      final result = await dispatcher.dispatch(
        ownerUserId: 'user-1',
        message: 'I am in danger. Please help me!',
        latitude: 10.7769,
        longitude: 106.7009,
      );

      expect(result.smsSent, 2);
      expect(result.smsFailed, 0);
      expect(result.callStarted, isTrue);
      expect(gateway.calledPhones, ['+84900000001', '+84900000002']);
      expect(gateway.sentMessages, hasLength(2));
      expect(
        gateway.sentMessages.first,
        contains('I am in danger. Please help me!'),
      );
      expect(gateway.sentMessages.first, contains('10.776900,106.700900'));
    },
  );

  test('does not send or call when required permissions are denied', () async {
    final gateway = _EmergencyCommunicationGatewayFake(
      smsGranted: false,
      callGranted: false,
    );
    final dispatcher = DeviceEmergencyContactDispatcher(
      _EmergencyContactRepositoryFake([
        _contact('contact', '+84900000001', sms: true, call: true, priority: 1),
      ]),
      gateway,
    );

    final result = await dispatcher.dispatch(
      ownerUserId: 'user-1',
      message: 'Help',
      latitude: 10,
      longitude: 106,
    );

    expect(result.smsPermissionDenied, isTrue);
    expect(result.callPermissionDenied, isTrue);
    expect(gateway.sentMessages, isEmpty);
    expect(gateway.calledPhones, isEmpty);
  });
}

ContactModel _contact(
  String id,
  String phone, {
  bool sms = false,
  bool call = false,
  required int priority,
}) => ContactModel(
  contactId: id,
  contactName: id,
  phoneNumber: phone,
  notifyOnSos: sms || call,
  smsEnabled: sms,
  callEnabled: call,
  priorityOrder: priority,
  updatedAt: DateTime.utc(2026),
);

class _EmergencyContactRepositoryFake implements EmergencyContactRepository {
  const _EmergencyContactRepositoryFake(this.contacts);

  final List<ContactModel> contacts;

  @override
  Future<List<ContactModel>> getCachedEmergencyContacts(
    String ownerUserId,
  ) async => contacts;
}

class _EmergencyCommunicationGatewayFake
    implements EmergencyCommunicationGateway {
  _EmergencyCommunicationGatewayFake({
    this.smsGranted = true,
    this.callGranted = true,
    this.failingCalls = const {},
  });

  final bool smsGranted;
  final bool callGranted;
  final Set<String> failingCalls;
  final List<String> sentMessages = [];
  final List<String> calledPhones = [];

  @override
  Future<EmergencyCommunicationPermissions> requestPermissions({
    required bool sms,
    required bool call,
  }) async => EmergencyCommunicationPermissions(
    smsGranted: !sms || smsGranted,
    callGranted: !call || callGranted,
    supported: true,
  );

  @override
  Future<void> sendSms({required String phone, required String message}) async {
    sentMessages.add(message);
  }

  @override
  Future<void> placeCall(String phone) async {
    calledPhones.add(phone);
    if (failingCalls.contains(phone)) throw StateError('Call failed');
  }
}
