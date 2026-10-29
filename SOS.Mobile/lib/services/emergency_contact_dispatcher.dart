import '../data/repositories/contact_repository.dart';
import '../models/contact_model.dart';
import 'emergency_communication_service.dart';

class EmergencyContactDispatchResult {
  const EmergencyContactDispatchResult({
    required this.smsSent,
    required this.smsFailed,
    required this.callStarted,
    required this.smsPermissionDenied,
    required this.callPermissionDenied,
    required this.supported,
  });

  final int smsSent;
  final int smsFailed;
  final bool callStarted;
  final bool smsPermissionDenied;
  final bool callPermissionDenied;
  final bool supported;

  String? get userMessage {
    if (!supported) {
      return 'Automatic SMS and calling are only supported on Android.';
    }
    final parts = <String>[];
    if (smsSent > 0) parts.add('SMS sent to $smsSent contacts.');
    if (smsFailed > 0) parts.add('Failed to send $smsFailed SMS messages.');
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

    final smsMessage = _withLocation(message, latitude, longitude);
    var smsSent = 0;
    var smsFailed = 0;
    var callStarted = false;

    final smsFuture = permissions.smsGranted
        ? Future.wait(
            smsContacts.map((contact) async {
              try {
                await _gateway.sendSms(
                  phone: contact.phoneNumber!,
                  message: smsMessage,
                );
                smsSent++;
              } catch (_) {
                smsFailed++;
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

  String _withLocation(String message, double latitude, double longitude) {
    final coordinates =
        '${latitude.toStringAsFixed(6)},${longitude.toStringAsFixed(6)}';
    return '${message.trim()}\n\nCurrent location:\n'
        'https://www.google.com/maps/search/?api=1&query=$coordinates';
  }
}
