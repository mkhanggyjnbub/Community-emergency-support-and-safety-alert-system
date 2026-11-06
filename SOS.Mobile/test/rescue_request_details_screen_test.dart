import 'package:community_emergency_sos/app/routes.dart';
import 'package:community_emergency_sos/models/rescue_model.dart';
import 'package:community_emergency_sos/presentation/screens/rescue/rescue_request_details_screen.dart';
import 'package:community_emergency_sos/data/repositories/rescue_repository.dart';
import 'package:community_emergency_sos/providers/rescue_provider.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('shows protected rescue details after support is accepted', (
    tester,
  ) async {
    final detail = RescueDetail(
      rescueRequestId: 'rescue-1',
      sosRequestId: 'sos-1',
      requesterUserId: 'requester-1',
      requesterName: 'Nguyen An',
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
      ChangeNotifierProvider(
        create: (_) => RescueProvider(_FakeRescueRepository()),
        child: MaterialApp(
          routes: {
            AppRoutes.map: (_) => const Scaffold(body: Text('Map screen')),
          },
          home: RescueRequestDetailsScreen(detail: detail),
        ),
      ),
    );

    expect(find.text('View Rescue Request Details'), findsOneWidget);
    expect(find.text('Nguyen An'), findsOneWidget);
    expect(find.text('Need medical assistance'), findsOneWidget);
    expect(find.text('10.77690, 106.70090'), findsOneWidget);
    await tester.scrollUntilVisible(
      find.byKey(const ValueKey('open-rescue-detail-map')),
      250,
      scrollable: find.byType(Scrollable).first,
    );
    expect(
      find.byKey(const ValueKey('open-rescue-detail-map')),
      findsOneWidget,
    );
    expect(
      find.byKey(const ValueKey('create-additional-rescue-request')),
      findsOneWidget,
    );

    await tester.tap(find.byKey(const ValueKey('open-rescue-detail-map')));
    await tester.pumpAndSettle();
    expect(find.text('Map screen'), findsOneWidget);
  });

  testWidgets('requests more help from supporters and Dispatcher', (
    tester,
  ) async {
    final repository = _FakeRescueRepository();
    final detail = _detail();
    await tester.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => RescueProvider(repository),
        child: MaterialApp(home: RescueRequestDetailsScreen(detail: detail)),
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

    expect(find.text('Other nearby supporters'), findsOneWidget);
    expect(find.text('Dispatcher'), findsOneWidget);
    expect(find.text('Supporters and Dispatcher'), findsOneWidget);
    await tester.tap(find.byKey(const ValueKey('additional-audience-both')));
    await tester.pumpAndSettle();

    expect(repository.requestedAudience, 'both');
    expect(
      find.text(
        'Additional rescue request sent to 2 supporter(s) and 1 dispatcher(s).',
      ),
      findsOneWidget,
    );
  });

  testWidgets('does not expose fields when route detail is missing', (
    tester,
  ) async {
    await tester.pumpWidget(
      const MaterialApp(home: RescueRequestDetailsScreen(detail: null)),
    );

    expect(find.textContaining('protected rescue details'), findsOneWidget);
    expect(find.byKey(const ValueKey('open-rescue-detail-map')), findsNothing);
  });
}

RescueDetail _detail() => RescueDetail(
  rescueRequestId: 'rescue-1',
  sosRequestId: 'sos-1',
  requesterUserId: 'requester-1',
  requesterName: 'Nguyen An',
  message: 'Need medical assistance',
  latitude: 10.7769,
  longitude: 106.7009,
  locationCapturedAt: DateTime.utc(2026, 11, 5, 12),
  dangerLevel: 'high',
  sosStatus: 'active',
  supportStatus: 'accepted',
  triggeredAt: DateTime.utc(2026, 11, 5, 11, 58),
  assignedAt: DateTime.utc(2026, 11, 5, 12, 1),
);

class _FakeRescueRepository implements RescueRepository {
  String? requestedAudience;

  @override
  Future<AdditionalRescueRequestResult> createAdditionalRequest(
    String rescueRequestId,
    String audience,
  ) async {
    requestedAudience = audience;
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
  Future<RescueAcceptance> accept(String sosRequestId) =>
      throw UnimplementedError();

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
}
