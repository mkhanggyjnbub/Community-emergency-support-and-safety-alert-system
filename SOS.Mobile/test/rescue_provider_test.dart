import 'dart:async';

import 'package:community_emergency_sos/data/repositories/rescue_repository.dart';
import 'package:community_emergency_sos/models/rescue_model.dart';
import 'package:community_emergency_sos/providers/rescue_provider.dart';
import 'package:community_emergency_sos/services/signalr_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "loads requests and records an accepted rescue": "[UT479-03] Load_LoadsRequestsAndRecordsAnAcceptedRescue_LoadsRequestsAndRecordsAnAcceptedRescue",
  "keeps pending Dispatcher assignments out of the general rescue list": "[UT479-02] Load_PendingDispatcherAssignmentsOutOfTheGeneralRescueList_KeepsPendingDispatcherAssignmentsOutOfTheGeneralRescueList",
  "loads paginated rescue history without duplicate rows": "[UT481-01] LoadHistory_LoadsPaginatedRescueHistoryWithoutDuplicateRows_LoadsPaginatedRescueHistoryWithoutDuplicateRows",
  "parses the rescue history API contract": "[UT477-01] RescueHistoryResponseContract_ParsesTheRescueHistoryAPIContract_ParsesTheRescueHistoryAPIContract",
  "reloads active requests when SOS realtime status changes": "[UT480-01] Load_ReloadsActiveRequestsWhenSOSRealtimeStatusChanges_ReloadsActiveRequestsWhenSOSRealtimeStatusChanges",
  "creates a reinforcement request with reason and requested count": "[UT478-01] CreateAdditionalRequest_AReinforcementRequestWithReasonAndRequestedCount_CreatesAReinforcementRequestWithReasonAndRequestedCount",
  "submit completion forwards the image and clears busy state": "[UT482-01] SubmitCompletion_SubmitCompletionForwardsTheImageAndClearsBusyState_SubmitCompletionForwardsTheImageAndClearsBusyState",
  "cancels an accepted rescue with a required reason": "[UT479-01] Load_CancelsAnAcceptedRescueWithARequiredReason_CancelsAnAcceptedRescueWithARequiredReason"
};


void main() {
  test(reportCaseTitle('loads requests and records an accepted rescue', reportTitles), () async {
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

  test(
    reportCaseTitle('keeps pending Dispatcher assignments out of the general rescue list', reportTitles),
    () async {
      final repository = _FakeRescueRepository()
        ..activeRequests = [
          RescueModel(
            sosRequestId: 'sos-dispatcher',
            dangerLevel: 'high',
            sosStatus: 'active',
            triggeredAt: DateTime.utc(2026, 11, 16, 8),
            distanceBand: 'Nearby',
            rescueRequestId: 'assignment-1',
            supportStatus: 'pending',
          ),
          RescueModel(
            sosRequestId: 'sos-accepted',
            dangerLevel: 'high',
            sosStatus: 'active',
            triggeredAt: DateTime.utc(2026, 11, 16, 8),
            distanceBand: 'Nearby',
            rescueRequestId: 'rescue-accepted',
            supportStatus: 'accepted',
          ),
        ];
      final provider = RescueProvider(repository);

      await provider.load();

      expect(provider.requests.map((item) => item.sosRequestId), [
        'sos-accepted',
      ]);
      provider.dispose();
    },
  );

  test(reportCaseTitle('loads paginated rescue history without duplicate rows', reportTitles), () async {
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

  test(reportCaseTitle('parses the rescue history API contract', reportTitles), () {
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
          'locationCapturedAt': '2026-11-04T08:45:00Z',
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
    expect(
      RescueDetail.fromHistory(result.items.single).locationCapturedAt,
      DateTime.utc(2026, 11, 4, 8, 45),
    );
    expect(result.items.single.completedAt, DateTime.utc(2026, 11, 4, 9));
  });

  test(reportCaseTitle('reloads active requests when SOS realtime status changes', reportTitles), () async {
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
    expect(provider.lastRealtimeSosRequestId, 'sos-1');
    expect(provider.lastRealtimeRescueRequestId, 'rescue-1');
    expect(provider.realtimeRevision, greaterThan(0));

    repository.activeRequests = const [];
    realtime.emitReconnected();
    await Future<void>.delayed(Duration.zero);
    expect(provider.requests, isEmpty);
    provider.dispose();
  });

  test(
    reportCaseTitle('creates a reinforcement request with reason and requested count', reportTitles),
    () async {
      final repository = _FakeRescueRepository();
      final provider = RescueProvider(repository);

      final result = await provider.createAdditionalRequest(
        'rescue-1',
        'Need help moving the Customer',
        2,
      );

      expect(
        repository.additionalRequestReason,
        'Need help moving the Customer',
      );
      expect(repository.additionalRequestCount, 2);
      expect(result.supporterRecipientCount, 2);
      expect(result.dispatcherRecipientCount, 1);
      expect(provider.additionalRequestBusy, isFalse);
      expect(provider.additionalRequestError, isNull);
      provider.dispose();
    },
  );

  test(reportCaseTitle('submit completion forwards the image and clears busy state', reportTitles), () async {
    final historyGate = Completer<void>();
    final repository = _FakeRescueRepository()..historyGate = historyGate;
    final provider = RescueProvider(repository);

    final result = await provider
        .submitCompletion('rescue-1', 'proof.jpg')
        .timeout(const Duration(seconds: 2));

    expect(repository.completionImagePath, 'proof.jpg');
    expect(result.status, 'reserved');
    expect(provider.completionBusy, isFalse);
    expect(provider.completionError, isNull);
    expect(provider.historyLoading, isTrue);
    historyGate.complete();
    await Future<void>.delayed(Duration.zero);
    expect(provider.historyLoading, isFalse);
    provider.dispose();
  });

  test(reportCaseTitle('cancels an accepted rescue with a required reason', reportTitles), () async {
    final repository = _FakeRescueRepository();
    final provider = RescueProvider(repository);
    await provider.load();
    await provider.accept('sos-1');

    final result = await provider.cancel('rescue-1', '  Personal emergency  ');

    expect(repository.cancellationReason, 'Personal emergency');
    expect(result.status, 'cancelled');
    expect(provider.requests, isEmpty);
    expect(provider.cancellationBusy, isFalse);
    expect(provider.cancellationError, isNull);
    provider.dispose();
  });
}

class _FakeRescueRepository implements RescueRepository {
  Completer<void>? historyGate;
  List<RescueModel>? activeRequests;
  String? additionalRequestReason;
  int? additionalRequestCount;
  String? completionImagePath;
  String? cancellationReason;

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
    String reason,
    int requestedSupporterCount,
  ) async {
    additionalRequestReason = reason;
    additionalRequestCount = requestedSupporterCount;
    return AdditionalRescueRequestResult(
      additionalRescueRequestId: 'additional-1',
      rescueRequestId: rescueRequestId,
      sosRequestId: 'sos-1',
      reason: reason,
      requestedSupporterCount: requestedSupporterCount,
      status: 'active',
      supporterRecipientCount: 2,
      dispatcherRecipientCount: 1,
      requestedAt: DateTime.utc(2026, 11, 5, 12),
    );
  }

  @override
  Future<RescueHistoryPage> getHistory({
    required int page,
    required int pageSize,
  }) async {
    await historyGate?.future;
    return RescueHistoryPage(
      items: [_historyItem(page == 1 ? 'rescue-1' : 'rescue-2')],
      totalCount: 2,
      page: page,
      pageSize: pageSize,
      totalPages: 2,
    );
  }

  @override
  Future<RescueCompletionSubmission> submitCompletion(
    String rescueRequestId,
    String imagePath,
  ) async {
    completionImagePath = imagePath;
    return RescueCompletionSubmission(
      rescueRequestId: rescueRequestId,
      status: 'reserved',
      completionImageUrl: 'https://example.test/proof.jpg',
      submittedAt: DateTime.utc(2026, 11, 11, 8),
    );
  }

  @override
  Future<RescueCancellation> cancel(
    String rescueRequestId,
    String reason,
  ) async {
    cancellationReason = reason;
    return RescueCancellation(
      rescueRequestId: rescueRequestId,
      sosRequestId: 'sos-1',
      status: 'cancelled',
      cancelReason: reason,
      cancelledAt: DateTime.utc(2026, 11, 14, 8),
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
    {
      'sosRequestId': 'sos-1',
      'rescueRequestId': 'rescue-1',
      'status': 'accepted',
    },
  ]);

  void emitReconnected() => _reconnectedHandler?.call();
}
