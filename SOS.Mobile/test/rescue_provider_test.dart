import 'package:community_emergency_sos/data/repositories/rescue_repository.dart';
import 'package:community_emergency_sos/models/rescue_model.dart';
import 'package:community_emergency_sos/providers/rescue_provider.dart';
import 'package:community_emergency_sos/services/signalr_service.dart';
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

  test('loads paginated rescue history without duplicate rows', () async {
    final repository = _FakeRescueRepository();
    final provider = RescueProvider(repository);

    await provider.loadHistory();

    expect(provider.history.map((item) => item.rescueRequestId), ['rescue-1']);
    expect(provider.historyTotalCount, 2);
    expect(provider.hasMoreHistory, isTrue);

    await provider.loadMoreHistory();

    expect(provider.history.map((item) => item.rescueRequestId), [
      'rescue-1',
      'rescue-2',
    ]);
    expect(provider.hasMoreHistory, isFalse);

    provider.clearSession();
    expect(provider.history, isEmpty);
    expect(provider.historyTotalCount, 0);
    provider.dispose();
  });

  test('parses the rescue history API contract', () {
    final result = RescueHistoryPage.fromJson({
      'items': [
        {
          'rescueRequestId': 'rescue-1',
          'sosRequestId': 'sos-1',
          'requesterUserId': 'requester-1',
          'requesterName': 'Nguyen An',
          'requesterAvatarUrl': null,
          'message': 'Need assistance',
          'dangerLevel': 'high',
          'sosStatus': 'resolved',
          'rescueStatus': 'completed',
          'latitude': 10.77,
          'longitude': 106.7,
          'triggeredAt': '2026-11-04T08:00:00Z',
          'assignedAt': '2026-11-04T08:05:00Z',
          'respondedAt': '2026-11-04T08:06:00Z',
          'completedAt': '2026-11-04T09:00:00Z',
          'cancelReason': null,
        },
      ],
      'totalCount': 1,
      'page': 1,
      'pageSize': 20,
      'totalPages': 1,
    });

    expect(result.items.single.requesterName, 'Nguyen An');
    expect(result.items.single.rescueStatus, 'completed');
    expect(result.items.single.completedAt, DateTime.utc(2026, 11, 4, 9));
  });

  test('reloads active requests when SOS realtime status changes', () async {
    final repository = _FakeRescueRepository();
    final realtime = _FakeSignalRService();
    final provider = RescueProvider(repository, realtime: realtime);
    provider.startRealtime();
    await provider.load();
    expect(provider.requests, hasLength(1));

    repository.activeRequests = const [];
    realtime.emitSosUpdated();
    await Future<void>.delayed(Duration.zero);

    expect(provider.requests, isEmpty);

    repository.activeRequests = null;
    realtime.emitRescueUpdated();
    await Future<void>.delayed(Duration.zero);
    expect(provider.requests, hasLength(1));

    repository.activeRequests = const [];
    realtime.emitReconnected();
    await Future<void>.delayed(Duration.zero);
    expect(provider.requests, isEmpty);
    provider.dispose();
  });
}

class _FakeRescueRepository implements RescueRepository {
  List<RescueModel>? activeRequests;

  @override
  Future<List<RescueModel>> getRescues() async =>
      activeRequests ??
      [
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

  @override
  Future<RescueHistoryPage> getHistory({
    required int page,
    required int pageSize,
  }) async => RescueHistoryPage(
    items: [_historyItem(page == 1 ? 'rescue-1' : 'rescue-2')],
    totalCount: 2,
    page: page,
    pageSize: pageSize,
    totalPages: 2,
  );

  RescueHistoryItem _historyItem(String id) => RescueHistoryItem(
    rescueRequestId: id,
    sosRequestId: 'sos-$id',
    requesterUserId: 'requester-$id',
    requesterName: 'Nguyen An',
    message: 'Need assistance',
    dangerLevel: 'high',
    sosStatus: 'resolved',
    rescueStatus: 'completed',
    latitude: 10.77,
    longitude: 106.7,
    triggeredAt: DateTime.utc(2026, 11, 4, 8),
    assignedAt: DateTime.utc(2026, 11, 4, 8, 5),
  );
}

class _FakeSignalRService extends SignalRService {
  RealtimeHandler? _sosHandler;
  RealtimeHandler? _rescueHandler;
  void Function()? _reconnectedHandler;

  @override
  void onSosStatus(RealtimeHandler handler) => _sosHandler = handler;

  @override
  void onRescueUpdate(RealtimeHandler handler) => _rescueHandler = handler;

  @override
  void onReconnected(void Function() handler) => _reconnectedHandler = handler;

  void emitSosUpdated() => _sosHandler?.call([
    {'sosRequestId': 'sos-1', 'status': 'resolved'},
  ]);

  void emitRescueUpdated() => _rescueHandler?.call([
    {'sosRequestId': 'sos-1', 'status': 'accepted'},
  ]);

  void emitReconnected() => _reconnectedHandler?.call();
}
