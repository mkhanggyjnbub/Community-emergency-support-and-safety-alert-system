import 'package:flutter/foundation.dart';

import '../data/repositories/map_repository.dart';

class MapProvider extends ChangeNotifier {
  MapProvider({this.repository});

  final MapRepository? repository;
}
