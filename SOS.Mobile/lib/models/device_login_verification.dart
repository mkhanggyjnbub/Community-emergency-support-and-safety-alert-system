class DeviceLoginVerification implements Exception {
  const DeviceLoginVerification(this.accountId, this.verificationToken);

  final String accountId;
  final String verificationToken;

  Map<String, Object?> proof([String? otp]) => {
    'accountId': accountId,
    'verificationToken': verificationToken,
    'otp': ?otp,
  };
}

class PendingDeviceLogin {
  const PendingDeviceLogin(this.id, this.deviceName);

  final String id;
  final String deviceName;
}
