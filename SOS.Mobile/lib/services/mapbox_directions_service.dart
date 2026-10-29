import 'dart:convert';

import 'package:http/http.dart' as http;

import '../models/dangerous_route_model.dart';

class MapboxDirectionsService {
  MapboxDirectionsService({http.Client? client})
    : _client = client ?? http.Client();

  final http.Client _client;

  Future<List<DangerousRoutePoint>> getDrivingPath({
    required String accessToken,
    required double startLatitude,
    required double startLongitude,
    required double endLatitude,
    required double endLongitude,
  }) async {
    final coordinates =
        '$startLongitude,$startLatitude;'
        '$endLongitude,$endLatitude';
    final uri =
        Uri.parse(
          'https://api.mapbox.com/directions/v5/mapbox/driving/$coordinates',
        ).replace(
          queryParameters: {
            'access_token': accessToken,
            'alternatives': 'false',
            'geometries': 'geojson',
            'overview': 'full',
          },
        );
    final response = await _client
        .get(uri)
        .timeout(const Duration(seconds: 15));
    if (response.statusCode < 200 || response.statusCode >= 300) {
      throw StateError('Mapbox could not calculate a road route.');
    }
    final body = jsonDecode(response.body);
    if (body is! Map ||
        body['routes'] is! List ||
        (body['routes'] as List).isEmpty) {
      throw const FormatException(
        'No road route was found between the selected points.',
      );
    }
    final route = (body['routes'] as List).first;
    final geometry = route is Map ? route['geometry'] : null;
    final coordinatesJson = geometry is Map ? geometry['coordinates'] : null;
    if (coordinatesJson is! List) {
      throw const FormatException('Mapbox returned an invalid route geometry.');
    }
    final points = coordinatesJson
        .whereType<List>()
        .where((point) => point.length >= 2)
        .map(
          (point) => DangerousRoutePoint(
            longitude: (point[0] as num).toDouble(),
            latitude: (point[1] as num).toDouble(),
          ),
        )
        .toList(growable: false);
    if (points.length < 2) {
      throw const FormatException(
        'No road route was found between the selected points.',
      );
    }
    return points;
  }
}
