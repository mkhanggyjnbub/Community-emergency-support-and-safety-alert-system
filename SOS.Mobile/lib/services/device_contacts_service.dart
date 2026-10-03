import 'package:flutter_contacts/flutter_contacts.dart';

class DeviceContactChoice {
  const DeviceContactChoice(this.name, this.phone);
  final String name;
  final String phone;
}

class ContactsPermissionDenied implements Exception {}

class DeviceContactsService {
  static String? normalizePhone(String value) {
    var phone = value.trim().replaceAll(RegExp(r'[\s().-]'), '');
    if (phone.startsWith('00')) {
      phone = '+${phone.substring(2)}';
    } else if (RegExp(r'^0[35789][0-9]{8}$').hasMatch(phone)) {
      phone = '+84${phone.substring(1)}';
    } else if (RegExp(r'^84[35789][0-9]{8}$').hasMatch(phone)) {
      phone = '+$phone';
    }
    return RegExp(r'^\+[1-9][0-9]{7,14}$').hasMatch(phone) ? phone : null;
  }

  Future<List<DeviceContactChoice>> readContacts() async {
    final permission = await FlutterContacts.permissions.request(
      PermissionType.read,
    );
    if (permission != PermissionStatus.granted &&
        permission != PermissionStatus.limited) {
      throw ContactsPermissionDenied();
    }
    final contacts = await FlutterContacts.getAll(
      properties: {ContactProperty.name, ContactProperty.phone},
    );
    final choices = <DeviceContactChoice>[];
    for (final contact in contacts) {
      final name = (contact.displayName ?? '').trim();
      if (name.isEmpty) continue;
      final seen = <String>{};
      for (final phone in contact.phones) {
        final usable =
            normalizePhone(phone.normalizedNumber ?? phone.number) ??
            normalizePhone(phone.number);
        if (usable != null && seen.add(usable)) {
          choices.add(DeviceContactChoice(name, usable));
        }
      }
    }
    return choices;
  }

  List<DeviceContactChoice> familySuggestions(
    List<DeviceContactChoice> contacts,
  ) => contacts.where((item) => isFamilyName(item.name)).toList();

  bool isFamilyName(String name) {
    final normalized = _fold(name);
    final words = normalized
        .split(RegExp(r'[^a-z]+'))
        .where((item) => item.isNotEmpty)
        .toList();
    const singleWords = {
      'ba',
      'bo',
      'cha',
      'baba',
      'me',
      'ma',
      'mama',
      'ong',
      'anh',
      'chi',
      'em',
      'vo',
      'chong',
      'co',
      'di',
      'chu',
      'cau',
      'duong',
      'mo',
      'dad',
      'daddy',
      'father',
      'mom',
      'mommy',
      'mother',
      'mum',
      'mummy',
      'wife',
      'husband',
      'brother',
      'sister',
      'grandpa',
      'grandfather',
      'grandma',
      'grandmother',
      'uncle',
      'aunt',
    };
    return words.any(singleWords.contains);
  }

  String _fold(String value) {
    const source = [
      'àáạảãâầấậẩẫăằắặẳẵ',
      'èéẹẻẽêềếệểễ',
      'ìíịỉĩ',
      'òóọỏõôồốộổỗơờớợởỡ',
      'ùúụủũưừứựửữ',
      'ỳýỵỷỹ',
      'đ',
    ];
    const target = ['a', 'e', 'i', 'o', 'u', 'y', 'd'];
    var folded = value.toLowerCase();
    for (var i = 0; i < source.length; i++) {
      for (final rune in source[i].runes) {
        folded = folded.replaceAll(String.fromCharCode(rune), target[i]);
      }
    }
    return folded;
  }
}
