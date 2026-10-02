class ContactModel {
  const ContactModel({
    required this.contactId,
    required this.contactName,
    this.phoneNumber,
    this.email,
    required this.notifyOnSos,
    required this.priorityOrder,
    required this.updatedAt,
  });

  final String contactId;
  final String contactName;
  final String? phoneNumber;
  final String? email;
  final bool notifyOnSos;
  final int priorityOrder;
  final DateTime updatedAt;

  factory ContactModel.fromJson(Map<String, dynamic> json) => ContactModel(
    contactId: json['contactId'] as String,
    contactName: json['contactName'] as String,
    phoneNumber: json['phoneNumber'] as String?,
    email: json['email'] as String?,
    notifyOnSos: json['notifyOnSos'] as bool,
    priorityOrder: json['priorityOrder'] as int,
    updatedAt: DateTime.parse(json['updatedAt'] as String),
  );
}
