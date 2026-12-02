class MapConfiguration {
  const MapConfiguration({
    required this.provider,
    required this.apiKey,
    required this.styleUrl,
    required this.isConfigured,
  });

  factory MapConfiguration.fromJson(Map<String, Object?> json) {
    return MapConfiguration(
      provider: json['provider'] as String? ?? '',
      apiKey: json['apiKey'] as String? ?? '',
      styleUrl: json['styleUrl'] as String? ?? '',
      isConfigured: json['isConfigured'] as bool? ?? false,
    );
  }

  final String provider;
  final String apiKey;
  final String styleUrl;
  final bool isConfigured;
}

class LocationSuggestion {
  const LocationSuggestion({
    required this.refId,
    required this.name,
    required this.address,
    required this.display,
  });

  factory LocationSuggestion.fromJson(Map<String, Object?> json) {
    return LocationSuggestion(
      refId: json['refId'] as String? ?? '',
      name: json['name'] as String? ?? '',
      address: json['address'] as String? ?? '',
      display: json['display'] as String? ?? '',
    );
  }

  final String refId;
  final String name;
  final String address;
  final String display;
}

class LocationDetail {
  const LocationDetail({
    required this.display,
    required this.name,
    required this.address,
    required this.street,
    required this.ward,
    required this.district,
    required this.city,
    required this.latitude,
    required this.longitude,
    this.sosRequestId,
  });

  factory LocationDetail.fromJson(Map<String, Object?> json) {
    return LocationDetail(
      sosRequestId: json['sosRequestId'] as String?,
      display: json['display'] as String? ?? '',
      name: json['name'] as String? ?? '',
      address: json['address'] as String? ?? '',
      street: json['street'] as String? ?? '',
      ward: json['ward'] as String? ?? '',
      district: json['district'] as String? ?? '',
      city: json['city'] as String? ?? '',
      latitude: (json['latitude'] as num?)?.toDouble() ?? double.nan,
      longitude: (json['longitude'] as num?)?.toDouble() ?? double.nan,
    );
  }

  final String? sosRequestId;
  final String display;
  final String name;
  final String address;
  final String street;
  final String ward;
  final String district;
  final String city;
  final double latitude;
  final double longitude;

  bool get hasValidCoordinates =>
      latitude.isFinite &&
      longitude.isFinite &&
      latitude >= -90 &&
      latitude <= 90 &&
      longitude >= -180 &&
      longitude <= 180;
}
