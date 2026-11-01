import 'package:flutter/services.dart';

import '../data/repositories/contact_repository.dart';
import '../models/contact_model.dart';
import 'emergency_communication_service.dart';

class EmergencyContactDispatchResult {
  const EmergencyContactDispatchResult({
    required this.smsSent,
    required this.smsFailed,
    this.smsUnconfirmed = 0,
    this.smsNeedsDefaultSim = false,
    required this.callStarted,
    required this.smsPermissionDenied,
    required this.callPermissionDenied,
    required this.supported,
  });

  final int smsSent;
  final int smsFailed;
  final int smsUnconfirmed;
  final bool smsNeedsDefaultSim;
  final bool callStarted;
  final bool smsPermissionDenied;
  final bool callPermissionDenied;
  final bool supported;

  String? get userMessage {
    if (!supported) {
      return 'Automatic SMS and calling are only supported on Android.';
    }
    final parts = <String>[];
    if (smsSent > 0) {
      parts.add('Android confirmed SMS was sent to $smsSent contacts.');
    }
    if (smsFailed > 0) parts.add('Failed to send SMS to $smsFailed contacts.');
    if (smsNeedsDefaultSim) {
      parts.add('Select a default SMS SIM in your phone settings.');
    }
    if (smsUnconfirmed > 0) {
      parts.add(
        'SMS status is unconfirmed for $smsUnconfirmed contacts. Check your Messages app.',
      );
    }
    if (smsPermissionDenied) parts.add('SMS permission has not been granted.');
    if (callPermissionDenied) {
      parts.add('Phone call permission has not been granted.');
    }
    if (callStarted) {
      parts.add('A call to the highest-priority contact has started.');
    }
    return parts.isEmpty ? null : parts.join(' ');
  }
}

abstract interface class EmergencyContactDispatcher {
  Future<EmergencyContactDispatchResult> dispatch({
    required String ownerUserId,
    required String message,
    required double latitude,
    required double longitude,
  });
}

class DeviceEmergencyContactDispatcher implements EmergencyContactDispatcher {
  const DeviceEmergencyContactDispatcher(this._repository, this._gateway);

  final EmergencyContactRepository _repository;
  final EmergencyCommunicationGateway _gateway;

  @override
  Future<EmergencyContactDispatchResult> dispatch({
    required String ownerUserId,
    required String message,
    required double latitude,
    required double longitude,
  }) async {
    final contacts = await _repository.getCachedEmergencyContacts(ownerUserId);
    final smsContacts = contacts
        .where((item) => item.smsEnabled && _hasPhone(item))
        .toList(growable: false);
    final callContacts = contacts
        .where((item) => item.callEnabled && _hasPhone(item))
        .toList();
    callContacts.sort(
      (first, second) => first.priorityOrder.compareTo(second.priorityOrder),
    );

    if (smsContacts.isEmpty && callContacts.isEmpty) {
      return const EmergencyContactDispatchResult(
        smsSent: 0,
        smsFailed: 0,
        callStarted: false,
        smsPermissionDenied: false,
        callPermissionDenied: false,
        supported: true,
      );
    }

    final permissions = await _gateway.requestPermissions(
      sms: smsContacts.isNotEmpty,
      call: callContacts.isNotEmpty,
    );
    if (!permissions.supported) {
      return const EmergencyContactDispatchResult(
        smsSent: 0,
        smsFailed: 0,
        callStarted: false,
        smsPermissionDenied: false,
        callPermissionDenied: false,
        supported: false,
      );
    }

    final smsMessages = _smsMessages(message, latitude, longitude);
    var smsSent = 0;
    var smsFailed = 0;
    var smsUnconfirmed = 0;
    var smsNeedsDefaultSim = false;
    var callStarted = false;

    final smsFuture = permissions.smsGranted
        ? Future.wait(
            smsContacts.map((contact) async {
              var failed = false;
              var unconfirmed = false;
              for (final smsMessage in smsMessages) {
                try {
                  await _gateway.sendSms(
                    phone: contact.phoneNumber!,
                    message: smsMessage,
                  );
                } on PlatformException catch (error) {
                  if (error.code == 'sms_status_unknown') {
                    unconfirmed = true;
                  } else {
                    failed = true;
                    if (error.code == 'sms_no_default_sim') {
                      smsNeedsDefaultSim = true;
                      break;
                    }
                  }
                } catch (_) {
                  failed = true;
                }
              }
              if (failed) {
                smsFailed++;
              } else if (unconfirmed) {
                smsUnconfirmed++;
              } else {
                smsSent++;
              }
            }),
          )
        : Future<void>.value();

    final callFuture = permissions.callGranted
        ? _callFirstAvailable(callContacts).then((value) {
            callStarted = value;
          })
        : Future<void>.value();

    await Future.wait([smsFuture, callFuture]);
    return EmergencyContactDispatchResult(
      smsSent: smsSent,
      smsFailed: smsFailed,
      smsUnconfirmed: smsUnconfirmed,
      smsNeedsDefaultSim: smsNeedsDefaultSim,
      callStarted: callStarted,
      smsPermissionDenied: smsContacts.isNotEmpty && !permissions.smsGranted,
      callPermissionDenied: callContacts.isNotEmpty && !permissions.callGranted,
      supported: true,
    );
  }

  Future<bool> _callFirstAvailable(List<ContactModel> contacts) async {
    for (final contact in contacts) {
      try {
        await _gateway.placeCall(contact.phoneNumber!);
        return true;
      } catch (_) {
        // Try the next configured contact only when this call could not start.
      }
    }
    return false;
  }

  bool _hasPhone(ContactModel contact) =>
      contact.phoneNumber != null && contact.phoneNumber!.trim().isNotEmpty;

  List<String> _smsMessages(String message, double latitude, double longitude) {
    final coordinates =
        '${latitude.toStringAsFixed(5)},${longitude.toStringAsFixed(5)}';
    final location =
        'Vị trí hiện tại:\nhttps://maps.google.com/?q=$coordinates';
    final body = message.trim();
    final combined = '$body\n$location';
    if (combined.length <= 70) return [combined];

    // Keep the location in one Unicode SMS when the combined text would be multipart.
    return ['SOS\n$location', body];
  }
}
