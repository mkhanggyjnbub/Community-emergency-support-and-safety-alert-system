import 'package:community_emergency_sos/data/repositories/contact_repository.dart';
import 'package:community_emergency_sos/models/contact_model.dart';
import 'package:community_emergency_sos/services/emergency_communication_service.dart';
import 'package:community_emergency_sos/services/emergency_contact_dispatcher.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "sends configured SMS with location and calls contacts by priority": "[UT506-04] DeviceEmergencyContactDispatcherDispatch_SendsConfiguredSMSWithLocationAndCallsContactsByPriority_SendsConfiguredSMSWithLocationAndCallsContactsByPriority",
  "keeps short SOS text and location in one SMS": "[UT506-03] DeviceEmergencyContactDispatcherDispatch_ShortSOSTextAndLocationInOneSMS_KeepsShortSOSTextAndLocationInOneSMS",
  "still sends SOS text if the separate location SMS fails": "[UT506-06] DeviceEmergencyContactDispatcherDispatch_StillSendsSOSTextIfTheSeparateLocationSMSFails_StillSendsSOSTextIfTheSeparateLocationSMSFails",
  "does not send or call when required permissions are denied": "[UT506-01] DeviceEmergencyContactDispatcherDispatch_DoesNotSendOrCallWhenRequiredPermissionsAreDenied_DoesNotSendOrCallWhenRequiredPermissionsAreDenied",
  "separates failed sends from sends without Android confirmation": "[UT506-05] DeviceEmergencyContactDispatcherDispatch_SeparatesFailedSendsFromSendsWithoutAndroidConfirmation_SeparatesFailedSendsFromSendsWithoutAndroidConfirmation",
  "explains missing default SMS SIM": "[UT506-02] DeviceEmergencyContactDispatcherDispatch_ExplainsMissingDefaultSMSSIM_ExplainsMissingDefaultSMSSIM"
};


void main() {
  test(
    reportCaseTitle('sends configured SMS with location and calls contacts by priority', reportTitles),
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
      expect(gateway.sentMessages, hasLength(4));
      expect(gateway.sentMessages.first, contains('\nVị trí hiện tại:\n'));
      expect(gateway.sentMessages.first, contains('10.77690,106.70090'));
      expect(gateway.sentMessages.first.length, lessThanOrEqualTo(70));
      expect(
        gateway.sentMessages.where(
          (item) => item == 'I am in danger. Please help me!',
        ),
        hasLength(2),
      );
    },
  );

  test(reportCaseTitle('keeps short SOS text and location in one SMS', reportTitles), () async {
    final gateway = _EmergencyCommunicationGatewayFake();
    final result =
        await DeviceEmergencyContactDispatcher(
          _EmergencyContactRepositoryFake([
            _contact('one', '0900000001', sms: true, priority: 1),
          ]),
          gateway,
        ).dispatch(
          ownerUserId: 'user-1',
          message: 'SOS',
          latitude: 10.7769,
          longitude: 106.7009,
        );

    expect(result.smsSent, 1);
    expect(gateway.sentMessages, hasLength(1));
    expect(gateway.sentMessages.single, startsWith('SOS\nVị trí hiện tại:'));
  });

  test(reportCaseTitle('still sends SOS text if the separate location SMS fails', reportTitles), () async {
    final gateway = _EmergencyCommunicationGatewayFake(
      failingMessageContains: 'Vị trí hiện tại:',
    );
    final result =
        await DeviceEmergencyContactDispatcher(
          _EmergencyContactRepositoryFake([
            _contact('one', '0900000001', sms: true, priority: 1),
          ]),
          gateway,
        ).dispatch(
          ownerUserId: 'user-1',
          message: 'Tôi đang gặp nguy hiểm',
          latitude: 10.7769,
          longitude: 106.7009,
        );

    expect(result.smsFailed, 1);
    expect(gateway.sentMessages.last, 'Tôi đang gặp nguy hiểm');
  });

  test(reportCaseTitle('does not send or call when required permissions are denied', reportTitles), () async {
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

  test(
    reportCaseTitle('separates failed sends from sends without Android confirmation', reportTitles),
    () async {
      final gateway = _EmergencyCommunicationGatewayFake(
        failingSms: {'0900000001'},
        unconfirmedSms: {'0900000002'},
      );
      final dispatcher = DeviceEmergencyContactDispatcher(
        _EmergencyContactRepositoryFake([
          _contact('failed', '0900000001', sms: true, priority: 1),
          _contact('unknown', '0900000002', sms: true, priority: 2),
        ]),
        gateway,
      );

      final result = await dispatcher.dispatch(
        ownerUserId: 'user-1',
        message: 'SOS',
        latitude: 10,
        longitude: 106,
      );

      expect(result.smsSent, 0);
      expect(result.smsFailed, 1);
      expect(result.smsUnconfirmed, 1);
      expect(result.userMessage, contains('unconfirmed'));
    },
  );

  test(reportCaseTitle('explains missing default SMS SIM', reportTitles), () async {
    final gateway = _EmergencyCommunicationGatewayFake(
      noDefaultSimSms: {'0900000001'},
    );
    final result =
        await DeviceEmergencyContactDispatcher(
          _EmergencyContactRepositoryFake([
            _contact('sim', '0900000001', sms: true, priority: 1),
          ]),
          gateway,
        ).dispatch(
          ownerUserId: 'user-1',
          message: 'SOS',
          latitude: 10,
          longitude: 106,
        );

    expect(result.smsNeedsDefaultSim, isTrue);
    expect(result.userMessage, contains('default SMS SIM'));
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
    this.failingSms = const {},
    this.unconfirmedSms = const {},
    this.noDefaultSimSms = const {},
    this.failingMessageContains,
  });

  final bool smsGranted;
  final bool callGranted;
  final Set<String> failingCalls;
  final Set<String> failingSms;
  final Set<String> unconfirmedSms;
  final Set<String> noDefaultSimSms;
  final String? failingMessageContains;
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
    if (failingSms.contains(phone) ||
        (failingMessageContains != null &&
            message.contains(failingMessageContains!))) {
      throw PlatformException(code: 'sms_send_failed');
    }
    if (unconfirmedSms.contains(phone)) {
      throw PlatformException(code: 'sms_status_unknown');
    }
    if (noDefaultSimSms.contains(phone)) {
      throw PlatformException(
        code: 'sms_no_default_sim',
        message: 'No default SMS SIM is selected.',
      );
    }
  }

  @override
  Future<void> placeCall(String phone) async {
    calledPhones.add(phone);
    if (failingCalls.contains(phone)) throw StateError('Call failed');
  }
}
