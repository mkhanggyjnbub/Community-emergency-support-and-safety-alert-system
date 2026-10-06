import 'package:community_emergency_sos/data/repositories/map_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/checkpoint_model.dart';
import 'package:community_emergency_sos/models/location_model.dart';
import 'package:community_emergency_sos/presentation/screens/map/map_screen.dart';
import 'package:community_emergency_sos/providers/map_provider.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('shows a useful error when map initialization fails', (
    tester,
  ) async {
    final provider = MapProvider(const _FailingMapRepository());
    addTearDown(provider.dispose);

    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: provider,
        child: const MaterialApp(home: MapScreen()),
      ),
    );
    await tester.pump();
    await tester.pump();

    expect(find.text('Map API unavailable'), findsOneWidget);
    expect(find.text('Try again'), findsOneWidget);
    expect(find.byKey(const ValueKey('map-search-field')), findsOneWidget);
  });
}

class _FailingMapRepository implements MapRepository {
  const _FailingMapRepository();

  @override
  Future<MapConfiguration> getConfiguration() {
    throw const AppFailure(FailureKind.network, 'Map API unavailable');
  }

  @override
  Future<LocationDetail> getPlaceDetail(String refId) =>
      throw UnimplementedError();

  @override
  Future<List<LocationSuggestion>> searchPlaces(String query) =>
      throw UnimplementedError();

  @override
  Future<List<CheckpointModel>> getCheckpoints() async => const [];

  @override
  Future<CheckpointModel> createCheckpoint(CreateCheckpointInput input) =>
      throw UnimplementedError();
}
