import '../../models/location_model.dart';

abstract interface class MapRepository {
  Future<List<LocationModel>> getEmergencyLocations();
}
