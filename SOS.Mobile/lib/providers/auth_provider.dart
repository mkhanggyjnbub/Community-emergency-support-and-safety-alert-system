import 'package:flutter/foundation.dart';

import '../data/repositories/auth_repository.dart';

class AuthProvider extends ChangeNotifier {
  AuthProvider({this.repository});

  final AuthRepository? repository;
}
