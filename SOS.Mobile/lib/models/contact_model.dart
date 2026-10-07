class ContactModel {
  const ContactModel({
    required this.contactId,
    required this.contactName,
    this.phoneNumber,
    this.email,
    required this.notifyOnSos,
    this.shareLocation = false,
    this.smsEnabled = false,
    this.callEnabled = false,
    required this.priorityOrder,
    required this.updatedAt,
  });

  final String contactId;
  final String contactName;
  final String? phoneNumber;
  final String? email;
  final bool notifyOnSos;
  final bool shareLocation;
  final bool smsEnabled;
  final bool callEnabled;
  final int priorityOrder;
  final DateTime updatedAt;

  factory ContactModel.fromJson(Map<String, dynamic> json) => ContactModel(
    contactId: json['contactId'] as String,
    contactName: json['contactName'] as String,
    phoneNumber: json['phoneNumber'] as String?,
    email: json['email'] as String?,
    notifyOnSos: json['notifyOnSos'] as bool,
    shareLocation: json['shareLocation'] as bool? ?? false,
    smsEnabled: json['smsEnabled'] as bool? ?? false,
    callEnabled: json['callEnabled'] as bool? ?? false,
    priorityOrder: json['priorityOrder'] as int,
    updatedAt: DateTime.parse(json['updatedAt'] as String),
  );

  ContactModel copyWith({
    bool? smsEnabled,
    bool? callEnabled,
    int? priorityOrder,
  }) => ContactModel(
    contactId: contactId,
    contactName: contactName,
    phoneNumber: phoneNumber,
    email: email,
    notifyOnSos: notifyOnSos,
    shareLocation: shareLocation,
    smsEnabled: smsEnabled ?? this.smsEnabled,
    callEnabled: callEnabled ?? this.callEnabled,
    priorityOrder: priorityOrder ?? this.priorityOrder,
    updatedAt: updatedAt,
  );
}
