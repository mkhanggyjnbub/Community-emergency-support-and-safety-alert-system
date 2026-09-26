import 'package:flutter/foundation.dart';

import '../data/repositories/user_repository.dart';

class UserProvider extends ChangeNotifier {
  UserProvider({this.repository});

  final UserRepository? repository;
}
