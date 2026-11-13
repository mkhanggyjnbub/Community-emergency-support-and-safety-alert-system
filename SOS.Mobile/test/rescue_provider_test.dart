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
    expect(provider.requests.single.detail?.requesterName, 'Nguyen An');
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

  test(
    'creates an additional rescue request for the selected audience',
    () async {
      final repository = _FakeRescueRepository();
      final provider = RescueProvider(repository);

      final result = await provider.createAdditionalRequest('rescue-1', 'both');

      expect(repository.additionalRequestAudience, 'both');
      expect(result.supporterRecipientCount, 2);
      expect(result.dispatcherRecipientCount, 1);
      expect(provider.additionalRequestBusy, isFalse);
      expect(provider.additionalRequestError, isNull);
      provider.dispose();
    },
  );

  test('submit completion forwards the image and clears busy state', () async {
    final repository = _FakeRescueRepository();
    final provider = RescueProvider(repository);

    final result = await provider.submitCompletion('rescue-1', 'proof.jpg');

    expect(repository.completionImagePath, 'proof.jpg');
    expect(result.status, 'pending_review');
    expect(provider.completionBusy, isFalse);
    expect(provider.completionError, isNull);
    provider.dispose();
  });
}

class _FakeRescueRepository implements RescueRepository {
  List<RescueModel>? activeRequests;
  String? additionalRequestAudience;
  String? completionImagePath;

  @override
  Future<List<RescueModel>> getRescues() async =>
      activeRequests ??
      [
        RescueModel(
          sosRequestId: 'sos-1',
          dangerLevel: 'high',
          sosStatus: 'pending',
          triggeredAt: DateTime.utc(2026, 11, 4, 8),
          distanceBand: 'About 1–3 km away',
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
  Future<RescueDetail> getDetail(String rescueRequestId) async => RescueDetail(
    rescueRequestId: rescueRequestId,
    sosRequestId: 'sos-1',
    requesterUserId: 'requester-1',
    requesterName: 'Nguyen An',
    message: 'Need assistance',
    latitude: 10.77,
    longitude: 106.7,
    locationCapturedAt: DateTime.utc(2026, 11, 4, 8),
    dangerLevel: 'high',
    sosStatus: 'active',
    supportStatus: 'accepted',
    triggeredAt: DateTime.utc(2026, 11, 4, 8),
    assignedAt: DateTime.utc(2026, 11, 4, 8, 5),
  );

  @override
  Future<AdditionalRescueRequestResult> createAdditionalRequest(
    String rescueRequestId,
    String audience,
  ) async {
    additionalRequestAudience = audience;
    return AdditionalRescueRequestResult(
      notificationId: 'notification-1',
      rescueRequestId: rescueRequestId,
      sosRequestId: 'sos-1',
      audience: audience,
      supporterRecipientCount: 2,
      dispatcherRecipientCount: 1,
      requestedAt: DateTime.utc(2026, 11, 5, 12),
    );
  }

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

  @override
  Future<RescueCompletionSubmission> submitCompletion(
    String rescueRequestId,
    String imagePath,
  ) async {
    completionImagePath = imagePath;
    return RescueCompletionSubmission(
      rescueRequestId: rescueRequestId,
      status: 'pending_review',
      completionImageUrl: 'https://example.test/proof.jpg',
      submittedAt: DateTime.utc(2026, 11, 11, 8),
    );
  }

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
