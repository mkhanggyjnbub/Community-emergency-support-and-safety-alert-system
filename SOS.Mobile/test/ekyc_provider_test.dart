import 'dart:async';
import 'dart:typed_data';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:mocktail/mocktail.dart';
import 'package:community_emergency_sos/providers/ekyc_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/data/repositories/ekyc_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/models/ekyc_model.dart';
import 'package:community_emergency_sos/presentation/screens/ekyc/ekyc_screen.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "submission is consent-gated, duplicate taps do not send twice and demo remains unverified": "[UT441-02] EkycProvider_SubmissionIsConsentGatedDuplicateTapsDoNotSendTwiceAndDemoRemainsUnverified_SubmissionIsConsentGatedDuplicateTapsDoNotSendTwiceAndDemoRemainsUnverified",
  "late response after account change cannot populate the next account": "[UT441-01] EkycProvider_LateResponseAfterAccountChangeCannotPopulateTheNextAccount_LateResponseAfterAccountChangeCannotPopulateTheNextAccount"
};


class _SessionRepo extends Mock implements SessionRepository {}

class _Session extends SessionProvider {
  _Session() : super(_SessionRepo()) {
    state = SessionState.authenticated;
  }
  int generation = 0;
  @override
  int get sessionVersion => generation;
  void changeAccount() {
    generation++;
    notifyListeners();
  }
}

const demo = EkycResult(
  id: 'server-id',
  provider: 'Mock',
  processingState: 'completed',
  checkOutcome: 'DemoOnly',
  decisionState: 'demo_only',
  isVerified: false,
  guidance: 'Demo only. Not verified.',
  steps: [
    EkycStep('ocr', 'DemoOnly'),
    EkycStep('face-compare', 'Inconclusive'),
  ],
);

class _Repository implements EkycRepository {
  _Repository({this.real = false});
  final bool real;
  int creates = 0, uploads = 0;
  EkycResult? result;
  Completer<void>? upload;
  @override
  Future<EkycConfiguration> configuration() async => EkycConfiguration(
    provider: real ? 'VNPT' : 'Mock',
    demoOnly: !real,
    available: true,
    consentVersion: 'v1',
    notice: 'Consent notice',
  );
  @override
  Future<EkycResult?> get(String? id) async => result;
  @override
  Future<EkycResult> create(
    String key,
    String version,
    String expectedProvider,
  ) async {
    creates++;
    return const EkycResult(
      id: 'server-id',
      provider: 'Mock',
      processingState: 'draft',
      checkOutcome: 'DemoOnly',
      decisionState: 'demo_only',
      isVerified: false,
      guidance: 'Draft',
      steps: [],
    );
  }

  @override
  Future<void> submit(String id, Map<String, List<int>> photos) async {
    uploads++;
    await upload?.future;
    result = demo;
  }
}

void main() {
  test(
    reportCaseTitle('submission is consent-gated, duplicate taps do not send twice and demo remains unverified', reportTitles),
    () async {
      final session = _Session(), repo = _Repository();
      final p = EkycProvider(repo, session);
      await p.open();
      expect(p.canSubmit, false);
      p.setConsent(true);
      for (final slot in ['front', 'back', 'selfie']) {
        p.setPhoto(slot, Uint8List.fromList([255, 216, 255, 0]));
      }
      repo.upload = Completer<void>();
      final pending = p.submit();
      await Future<void>.delayed(Duration.zero);
      await p.submit();
      expect(repo.uploads, 1);
      expect(p.locked, true);
      repo.upload!.complete();
      await pending;
      expect(p.result!.checkOutcome, 'DemoOnly');
      expect(p.result!.isVerified, false);
      expect(p.photos, isEmpty);
      p.dispose();
      session.dispose();
    },
  );
  test(
    reportCaseTitle('late response after account change cannot populate the next account', reportTitles),
    () async {
      final session = _Session(), repo = _Repository();
      final p = EkycProvider(repo, session);
      await p.open();
      p.setConsent(true);
      for (final slot in ['front', 'back', 'selfie']) {
        p.setPhoto(slot, Uint8List.fromList([255, 216, 255, 0]));
      }
      repo.upload = Completer<void>();
      final pending = p.submit();
      await Future<void>.delayed(Duration.zero);
      session.changeAccount();
      repo.upload!.complete();
      await pending;
      expect(p.result, isNull);
      expect(p.photos, isEmpty);
      expect(p.consent, false);
      p.dispose();
      session.dispose();
    },
  );
  testWidgets(reportCaseTitle('result distinguishes demo and unknown from successful checks', reportTitles), (
    tester,
  ) async {
    await tester.pumpWidget(
      const MaterialApp(
        home: Scaffold(body: EkycResultView(result: demo)),
      ),
    );
    expect(find.text('Mock · Demo only'), findsOneWidget);
    expect(find.text('Inconclusive'), findsOneWidget);
    expect(find.text('Passed'), findsNothing);
  });
  testWidgets(
    reportCaseTitle('VNPT capture is available on the existing schema without staff review', reportTitles),
    (tester) async {
      final session = _Session();
      final p = EkycProvider(_Repository(real: true), session);
      await tester.pumpWidget(
        ChangeNotifierProvider.value(
          value: p,
          child: const MaterialApp(home: EkycScreen()),
        ),
      );
      await tester.pumpAndSettle();
      expect(find.textContaining('Automatic verification'), findsOneWidget);
      expect(find.textContaining('setup is pending'), findsNothing);
      expect(find.textContaining('Manual review'), findsNothing);
      expect(find.text('Privacy and verification details'), findsOneWidget);
      final consent = tester.widget<CheckboxListTile>(
        find.byType(CheckboxListTile),
      );
      expect(consent.onChanged, isNotNull);
      await tester.pumpWidget(const SizedBox.shrink());
      p.dispose();
      session.dispose();
    },
  );
}
