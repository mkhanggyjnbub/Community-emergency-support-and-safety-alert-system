import 'package:community_emergency_sos/data/repositories/map_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/checkpoint_model.dart';
import 'package:community_emergency_sos/models/location_model.dart';
import 'package:community_emergency_sos/providers/map_provider.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  const configuration = MapConfiguration(
    provider: 'Mapbox',
    apiKey: 'pk.test',
    styleUrl: 'mapbox://styles/mapbox/streets-v12',
    isConfigured: true,
  );
  const suggestion = LocationSuggestion(
    refId: 'osm:N123',
    name: 'FPT Shop',
    address: 'Cầu Giấy, Hà Nội',
    display: 'FPT Shop, Cầu Giấy, Hà Nội',
  );
  const detail = LocationDetail(
    display: 'FPT Shop, Cầu Giấy, Hà Nội',
    name: 'FPT Shop',
    address: 'Cầu Giấy, Hà Nội',
    street: 'Trần Quốc Hoàn',
    ward: 'Dịch Vọng Hậu',
    district: 'Cầu Giấy',
    city: 'Hà Nội',
    latitude: 21.0285,
    longitude: 105.7827,
  );

  test('initializes, searches and selects a location', () async {
    final repository = _FakeMapRepository(
      configuration: configuration,
      suggestions: const [suggestion],
      detail: detail,
    );
    final provider = MapProvider(repository);

    await provider.initialize();
    await provider.search('FPT');
    await provider.selectLocation(provider.suggestions.single);

    expect(provider.viewStatus, MapViewStatus.ready);
    expect(provider.searchStatus, MapSearchStatus.success);
    expect(provider.selectedLocation?.name, 'FPT Shop');
    expect(provider.suggestions, isEmpty);
  });

  test('rejects a search shorter than two characters', () async {
    final repository = _FakeMapRepository(
      configuration: configuration,
      suggestions: const [suggestion],
      detail: detail,
    );
    final provider = MapProvider(repository);

    await provider.search('F');

    expect(provider.searchStatus, MapSearchStatus.error);
    expect(provider.searchError, contains('at least 2'));
    expect(repository.searchCount, 0);
  });

  test('exposes repository failures as view state', () async {
    final provider = MapProvider(
      _FakeMapRepository(
        configurationFailure: const AppFailure(
          FailureKind.network,
          'API unavailable',
        ),
        suggestions: const [],
        detail: detail,
      ),
    );

    await provider.initialize();

    expect(provider.viewStatus, MapViewStatus.error);
    expect(provider.viewError, 'API unavailable');
  });
}

class _FakeMapRepository implements MapRepository {
  _FakeMapRepository({
    this.configuration,
    this.configurationFailure,
    required this.suggestions,
    required this.detail,
  });

  final MapConfiguration? configuration;
  final AppFailure? configurationFailure;
  final List<LocationSuggestion> suggestions;
  final LocationDetail detail;
  int searchCount = 0;

  @override
  Future<MapConfiguration> getConfiguration() async {
    if (configurationFailure case final failure?) throw failure;
    return configuration!;
  }

  @override
  Future<LocationDetail> getPlaceDetail(String refId) async => detail;

  @override
  Future<List<LocationSuggestion>> searchPlaces(String query) async {
    searchCount++;
    return suggestions;
  }

  @override
  Future<List<CheckpointModel>> getCheckpoints() async => const [];

  @override
  Future<CheckpointModel> createCheckpoint(CreateCheckpointInput input) =>
      throw UnimplementedError();
}
