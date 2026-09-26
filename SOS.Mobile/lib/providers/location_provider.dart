import 'package:flutter/foundation.dart';

import '../services/location_service.dart';

class LocationProvider extends ChangeNotifier {
  LocationProvider({LocationService? service})
    : service = service ?? LocationService();

  final LocationService service;
}
