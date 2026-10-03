import 'package:flutter/foundation.dart';

import '../data/repositories/location_repository.dart';

class LocationProvider extends ChangeNotifier {
  LocationProvider(this.repository);

  factory LocationProvider.device() =>
      LocationProvider(DeviceLocationRepository());

  final LocationRepository repository;
}
