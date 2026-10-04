import 'dart:io';

import 'package:flutter/services.dart';

class EmergencyCommunicationPermissions {
  const EmergencyCommunicationPermissions({
    required this.smsGranted,
    required this.callGranted,
    required this.supported,
  });

  final bool smsGranted;
  final bool callGranted;
  final bool supported;
}

abstract interface class EmergencyCommunicationGateway {
  Future<EmergencyCommunicationPermissions> requestPermissions({
    required bool sms,
    required bool call,
  });

  Future<void> sendSms({required String phone, required String message});

  Future<void> placeCall(String phone);
}

class AndroidEmergencyCommunicationService
    implements EmergencyCommunicationGateway {
  const AndroidEmergencyCommunicationService();

  static const _channel = MethodChannel(
    'community_emergency_sos/emergency_communication',
  );

  @override
  Future<EmergencyCommunicationPermissions> requestPermissions({
    required bool sms,
    required bool call,
  }) async {
    if (!Platform.isAndroid) {
      return const EmergencyCommunicationPermissions(
        smsGranted: false,
        callGranted: false,
        supported: false,
      );
    }
    final result = await _channel.invokeMapMethod<String, Object?>(
      'requestPermissions',
      {'sms': sms, 'call': call},
    );
    return EmergencyCommunicationPermissions(
      smsGranted: !sms || result?['smsGranted'] == true,
      callGranted: !call || result?['callGranted'] == true,
      supported: true,
    );
  }

  @override
  Future<void> sendSms({required String phone, required String message}) async {
    if (!Platform.isAndroid) {
      throw PlatformException(
        code: 'unsupported_platform',
        message: 'Direct SMS is only available on Android.',
      );
    }
    await _channel.invokeMethod<void>('sendSms', {
      'phone': phone,
      'message': message,
    });
  }

  @override
  Future<void> placeCall(String phone) async {
    if (!Platform.isAndroid) {
      throw PlatformException(
        code: 'unsupported_platform',
        message: 'Direct calls are only available on Android.',
      );
    }
    await _channel.invokeMethod<void>('placeCall', {'phone': phone});
  }
}
