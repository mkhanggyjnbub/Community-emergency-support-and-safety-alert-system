import 'package:flutter/foundation.dart';

import '../data/repositories/rescue_repository.dart';

class RescueProvider extends ChangeNotifier {
  RescueProvider({this.repository});

  final RescueRepository? repository;
}
