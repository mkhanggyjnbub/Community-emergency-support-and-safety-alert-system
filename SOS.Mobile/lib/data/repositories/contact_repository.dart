import '../../models/contact_model.dart';
import '../../models/user_model.dart';

abstract class ContactRepository {
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  });
}
