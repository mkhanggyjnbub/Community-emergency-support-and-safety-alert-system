import 'dart:convert';

import 'package:community_emergency_sos/app/routes.dart';
import 'package:community_emergency_sos/models/rescue_model.dart';
import 'package:community_emergency_sos/models/location_model.dart';
import 'package:community_emergency_sos/presentation/screens/rescue/rescue_request_details_screen.dart';
import 'package:community_emergency_sos/data/repositories/rescue_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/providers/rescue_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/services/rescue_completion_photo_service.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "builds protected detail from a rescue history item": "[UT425-01] RescueRequestDetailsAndAvailableActions_BuildsProtectedDetailFromARescueHistoryItem_BuildsProtectedDetailFromARescueHistoryItem"
};


void main() {
  testWidgets(reportCaseTitle('shows protected rescue details after support is accepted', reportTitles), (
    tester,
  ) async {
    final detail = RescueDetail(
      rescueRequestId: 'rescue-1',
      sosRequestId: 'sos-1',
      requesterUserId: 'requester-1',
      requesterName: 'Nguyen An',
      requesterPhoneNumber: '0901234567',
      message: 'Need medical assistance',
      latitude: 10.7769,
      longitude: 106.7009,
      locationAccuracyM: 12,
      locationCapturedAt: DateTime.utc(2026, 11, 5, 12),
      dangerLevel: 'high',
      sosStatus: 'active',
      supportStatus: 'accepted',
      triggeredAt: DateTime.utc(2026, 11, 5, 11, 58),
      assignedAt: DateTime.utc(2026, 11, 5, 12, 1),
    );

    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider(
            create: (_) => RescueProvider(_FakeRescueRepository()),
          ),
          ChangeNotifierProvider(
            create: (_) => SessionProvider(_FakeSessionRepository()),
          ),
        ],
        child: MaterialApp(
          builder: _withHeaderAsset,
          routes: {
            AppRoutes.map: (context) {
              final destination =
                  ModalRoute.of(context)?.settings.arguments as LocationDetail;
              return Scaffold(
                body: Text(
                  '${destination.name}: ${destination.latitude}, ${destination.longitude}',
                ),
              );
            },
          },
          home: RescueRequestDetailsScreen(detail: detail),
        ),
      ),
    );

    expect(find.text('SOS request detail'), findsOneWidget);
    expect(find.text('Nguyen An'), findsOneWidget);
    expect(
      find.byKey(const ValueKey('rescue-requester-avatar')),
      findsOneWidget,
    );
    expect(find.text('0901234567'), findsOneWidget);
    expect(find.byKey(const ValueKey('call-rescue-customer')), findsOneWidget);
    expect(find.text('Need medical assistance'), findsOneWidget);
    expect(find.text('10.77690, 106.70090'), findsNothing);
    await tester.scrollUntilVisible(
      find.byKey(const ValueKey('open-rescue-detail-map')),
      250,
      scrollable: find.byType(Scrollable).first,
    );
    expect(
      find.byKey(const ValueKey('open-rescue-detail-map')),
      findsOneWidget,
    );
    await tester.scrollUntilVisible(
      find.byKey(const ValueKey('create-additional-rescue-request')),
      250,
      scrollable: find.byType(Scrollable).first,
    );
    expect(
      find.byKey(const ValueKey('create-additional-rescue-request')),
      findsOneWidget,
    );
    await tester.scrollUntilVisible(
      find.byKey(const ValueKey('open-rescue-detail-map')),
      -250,
      scrollable: find.byType(Scrollable).first,
    );

    await tester.tap(find.byKey(const ValueKey('open-rescue-detail-map')));
    await tester.pumpAndSettle();
    expect(find.text('SOS location: 10.7769, 106.7009'), findsOneWidget);
  });

  for (final sosStatus in ['active', 'resolved']) {
    testWidgets(
      reportCaseTitle('hides map directions for cancelled support on $sosStatus SOS', reportTitles),
      (tester) async {
        await tester.pumpWidget(
          MultiProvider(
            providers: [
              ChangeNotifierProvider(
                create: (_) => RescueProvider(_FakeRescueRepository()),
              ),
              ChangeNotifierProvider(
                create: (_) => SessionProvider(_FakeSessionRepository()),
              ),
            ],
            child: MaterialApp(
              builder: _withHeaderAsset,
              home: RescueRequestDetailsScreen(
                detail: _detail(
                  supportStatus: 'cancelled',
                  sosStatus: sosStatus,
                ),
              ),
            ),
          ),
        );
        await tester.pumpAndSettle();

        expect(find.text('SOS request detail'), findsOneWidget);
        expect(find.text('Nguyen An'), findsOneWidget);
        expect(
          find.byKey(const ValueKey('open-rescue-detail-map')),
          findsNothing,
        );
        expect(find.text('Get directions to SOS location'), findsNothing);
        expect(tester.takeException(), isNull);
      },
    );
  }

  test(reportCaseTitle('builds protected detail from a rescue history item', reportTitles), () {
    final detail = RescueDetail.fromHistory(
      RescueHistoryItem(
        rescueRequestId: 'rescue-history-1',
        sosRequestId: 'sos-history-1',
        requesterUserId: 'requester-history-1',
        requesterName: 'Tran Binh',
        message: 'History detail',
        dangerLevel: 'medium',
        sosStatus: 'completed',
        rescueStatus: 'completed',
        latitude: 10.1,
        longitude: 106.2,
        triggeredAt: DateTime.utc(2026, 11, 1, 8),
        assignedAt: DateTime.utc(2026, 11, 1, 8, 2),
        completionImageUrl: 'https://example.test/evidence.jpg',
      ),
    );

    expect(detail.rescueRequestId, 'rescue-history-1');
    expect(detail.requesterName, 'Tran Binh');
    expect(detail.supportStatus, 'completed');
    expect(detail.latitude, 10.1);
    expect(detail.completionImageUrl, 'https://example.test/evidence.jpg');
  });

  testWidgets(reportCaseTitle('requests more help from supporters and Dispatcher', reportTitles), (
    tester,
  ) async {
    final repository = _FakeRescueRepository();
    final detail = _detail();
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider(create: (_) => RescueProvider(repository)),
          ChangeNotifierProvider(
            create: (_) => SessionProvider(_FakeSessionRepository()),
          ),
        ],
        child: MaterialApp(
          builder: _withHeaderAsset,
          home: RescueRequestDetailsScreen(detail: detail),
        ),
      ),
    );

    await tester.scrollUntilVisible(
      find.byKey(const ValueKey('create-additional-rescue-request')),
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(
      find.byKey(const ValueKey('create-additional-rescue-request')),
    );
    await tester.pumpAndSettle();

    expect(find.text('Request reinforcement'), findsWidgets);
    await tester.enterText(
      find.byKey(const ValueKey('additional-support-reason')),
      'Need help moving the Customer',
    );
    await tester.enterText(
      find.byKey(const ValueKey('additional-support-count')),
      '2',
    );
    await tester.tap(
      find.byKey(const ValueKey('submit-additional-support-request')),
    );
    await tester.pumpAndSettle();

    expect(repository.requestedReason, 'Need help moving the Customer');
    expect(repository.requestedCount, 2);
    expect(
      find.text(
        'Additional rescue request sent to 2 supporter(s) and 1 dispatcher(s).',
      ),
      findsOneWidget,
    );
  });

  testWidgets(reportCaseTitle('requires a reason before cancelling an accepted rescue', reportTitles), (
    tester,
  ) async {
    final repository = _FakeRescueRepository();
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider(create: (_) => RescueProvider(repository)),
          ChangeNotifierProvider(
            create: (_) => SessionProvider(_FakeSessionRepository()),
          ),
        ],
        child: MaterialApp(
          builder: _withHeaderAsset,
          home: RescueRequestDetailsScreen(detail: _detail()),
        ),
      ),
    );

    await tester.scrollUntilVisible(
      find.byKey(const ValueKey('cancel-accepted-rescue')),
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(find.byKey(const ValueKey('cancel-accepted-rescue')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const ValueKey('confirm-rescue-cancellation')));
    await tester.pump();

    expect(find.text('Enter a reason before cancelling.'), findsOneWidget);

    await tester.enterText(
      find.byKey(const ValueKey('rescue-cancel-reason')),
      'I have an urgent personal issue',
    );
    await tester.tap(find.byKey(const ValueKey('confirm-rescue-cancellation')));
    await tester.pumpAndSettle();

    expect(tester.takeException(), isNull);
    expect(repository.cancellationReason, 'I have an urgent personal issue');
  });

  testWidgets(reportCaseTitle('camera permission failure does not close rescue details', reportTitles), (
    tester,
  ) async {
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider(
            create: (_) => RescueProvider(_FakeRescueRepository()),
          ),
          ChangeNotifierProvider(
            create: (_) => SessionProvider(_FakeSessionRepository()),
          ),
        ],
        child: MaterialApp(
          builder: _withHeaderAsset,
          home: RescueRequestDetailsScreen(
            detail: _detail(),
            completionPhotoService: _ThrowingCompletionPhotoService(),
          ),
        ),
      ),
    );

    await tester.scrollUntilVisible(
      find.byKey(const ValueKey('submit-rescue-completion')),
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(find.byKey(const ValueKey('submit-rescue-completion')));
    await tester.pump();

    expect(find.text('SOS request detail'), findsOneWidget);
    expect(find.textContaining('Camera access is required'), findsOneWidget);
  });

  testWidgets(reportCaseTitle('does not expose fields when route detail is missing', reportTitles), (
    tester,
  ) async {
    await tester.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => RescueProvider(_FakeRescueRepository()),
        child: const MaterialApp(
          builder: _withHeaderAsset,
          home: RescueRequestDetailsScreen(detail: null),
        ),
      ),
    );

    expect(find.textContaining('protected rescue details'), findsOneWidget);
    expect(find.byKey(const ValueKey('open-rescue-detail-map')), findsNothing);
  });

  testWidgets(reportCaseTitle('hides active mission actions after the SOS is resolved', reportTitles), (
    tester,
  ) async {
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider(
            create: (_) => RescueProvider(_FakeRescueRepository()),
          ),
          ChangeNotifierProvider(
            create: (_) => SessionProvider(_FakeSessionRepository()),
          ),
        ],
        child: MaterialApp(
          builder: _withHeaderAsset,
          home: RescueRequestDetailsScreen(
            detail: _detail(sosStatus: 'resolved'),
          ),
        ),
      ),
    );

    expect(
      find.byKey(const ValueKey('submit-rescue-completion')),
      findsNothing,
    );
    expect(
      find.byKey(const ValueKey('create-additional-rescue-request')),
      findsNothing,
    );
    expect(find.byKey(const ValueKey('cancel-accepted-rescue')), findsNothing);
    expect(
      find.byKey(const ValueKey('open-rescue-detail-map')),
      findsOneWidget,
    );
  });
}

RescueDetail _detail({
  String sosStatus = 'active',
  String supportStatus = 'accepted',
}) => RescueDetail(
  rescueRequestId: 'rescue-1',
  sosRequestId: 'sos-1',
  requesterUserId: 'requester-1',
  requesterName: 'Nguyen An',
  requesterPhoneNumber: '0901234567',
  message: 'Need medical assistance',
  latitude: 10.7769,
  longitude: 106.7009,
  locationCapturedAt: DateTime.utc(2026, 11, 5, 12),
  dangerLevel: 'high',
  sosStatus: sosStatus,
  supportStatus: supportStatus,
  triggeredAt: DateTime.utc(2026, 11, 5, 11, 58),
  assignedAt: DateTime.utc(2026, 11, 5, 12, 1),
);

class _FakeRescueRepository implements RescueRepository {
  String? requestedReason;
  int? requestedCount;
  String? cancellationReason;

  @override
  Future<AdditionalRescueRequestResult> createAdditionalRequest(
    String rescueRequestId,
    String reason,
    int requestedSupporterCount,
  ) async {
    requestedReason = reason;
    requestedCount = requestedSupporterCount;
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
  Future<RescueAcceptance> accept(String sosRequestId) =>
      throw UnimplementedError();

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

  @override
  Future<RescueDetail> getDetail(String rescueRequestId) =>
      throw UnimplementedError();

  @override
  Future<RescueHistoryPage> getHistory({
    required int page,
    required int pageSize,
  }) => throw UnimplementedError();

  @override
  Future<List<RescueModel>> getRescues() => throw UnimplementedError();

  @override
  Future<RescueCompletionSubmission> submitCompletion(
    String rescueRequestId,
    String imagePath,
  ) => throw UnimplementedError();
}

class _FakeSessionRepository implements SessionRepository {
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class _ThrowingCompletionPhotoService extends RescueCompletionPhotoService {
  @override
  Future<String?> capture() =>
      throw PlatformException(code: 'camera_access_denied');
}

Widget _withHeaderAsset(BuildContext context, Widget? child) =>
    DefaultAssetBundle(bundle: _HeaderAssetBundle(), child: child!);

class _HeaderAssetBundle extends CachingAssetBundle {
  @override
  Future<ByteData> load(String key) {
    if (key == 'assets/images/app_header_background.png') {
      return Future.value(
        ByteData.sublistView(
          base64Decode(
            'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aok0AAAAASUVORK5CYII=',
          ),
        ),
      );
    }
    return rootBundle.load(key);
  }
}
