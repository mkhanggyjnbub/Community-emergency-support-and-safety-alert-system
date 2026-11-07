import 'package:community_emergency_sos/data/repositories/rescue_repository.dart';
import 'package:community_emergency_sos/models/rescue_model.dart';
import 'package:community_emergency_sos/providers/rescue_provider.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('loads requests and records an accepted rescue', () async {
    final repository = _FakeRescueRepository();
    final provider = RescueProvider(repository);

    await provider.load();

    expect(provider.requests, hasLength(1));
    expect(provider.requests.single.isSupporting, isFalse);

    await provider.accept('sos-1');

    expect(provider.requests.single.isSupporting, isTrue);
    expect(provider.requests.single.supportStatus, 'accepted');
    provider.dispose();
  });
}

class _FakeRescueRepository implements RescueRepository {
  @override
  Future<List<RescueModel>> getRescues() async => [
    RescueModel(
      sosRequestId: 'sos-1',
      requesterUserId: 'requester-1',
      requesterName: 'Nguyen An',
      latitude: 10.77,
      longitude: 106.7,
      locationCapturedAt: DateTime.utc(2026, 11, 4, 8),
      dangerLevel: 'high',
      sosStatus: 'pending',
      triggeredAt: DateTime.utc(2026, 11, 4, 8),
    ),
  ];

  @override
  Future<RescueAcceptance> accept(String sosRequestId) async =>
      RescueAcceptance(
        rescueRequestId: 'rescue-1',
        sosRequestId: sosRequestId,
        status: 'accepted',
      );
}
