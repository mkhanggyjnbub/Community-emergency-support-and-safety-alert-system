import 'dart:async';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import '../../unit_case_titles.dart';

const reportTitles = {
  "at most two background reads; SOS and writes bypass their queue": "[UT389-09] ApiClient_AtMostTwoBackgroundReadsSOSAndWritesBypassTheirQueue_AtMostTwoBackgroundReadsSOSAndWritesBypassTheirQueue",
  "SOS aborts active display reads and prevents queued or new reads until resumed": "[UT389-08] ApiClient_SOSAbortsActiveDisplayReadsAndPreventsQueuedOrNewReadsUntilResumed_SOSAbortsActiveDisplayReadsAndPreventsQueuedOrNewReadsUntilResumed",
  "session invalidation prevents queued request acquiring a new account token": "[UT389-10] ApiClient_SessionInvalidationPreventsQueuedRequestAcquiringANewAccountToken_SessionInvalidationPreventsQueuedRequestAcquiringANewAccountToken"
};


void main() {
  test(
    reportCaseTitle('at most two background reads; SOS and writes bypass their queue', reportTitles),
    () async {
      final background = HeldClient();
      final foreground = <String>[];
      final client = ApiClient(
        backgroundClient: background,
        client: MockClient((request) async {
          foreground.add(request.method);
          return http.Response('{"accepted":true}', 200);
        }),
      );
      addTearDown(client.close);
      final first = client.get('/profile', background: true);
      final second = client.get('/overview', background: true);
      final third = client.get('/memberships', background: true);
      await Future<void>.delayed(Duration.zero);
      expect(background.requests.length, 2);
      expect(await client.post('/sos', body: {'id': 'stable-id'}), {
        'accepted': true,
      });
      expect(
        await client.patch('/SafetyCircle/name', body: {'name': 'Saved'}),
        {'accepted': true},
      );
      expect(foreground, ['POST', 'PATCH']);
      background.finish(0);
      await first;
      await Future<void>.delayed(Duration.zero);
      expect(background.requests.length, 3);
      background.finish(1);
      background.finish(2);
      await Future.wait([second, third]);
    },
  );

  test(
    reportCaseTitle('SOS aborts active display reads and prevents queued or new reads until resumed', reportTitles),
    () async {
      final background = HeldClient();
      final client = ApiClient(
        backgroundClient: background,
        client: MockClient((_) async => http.Response('{}', 200)),
      );
      addTearDown(client.close);
      final pending = [
        for (var i = 0; i < 3; i++) client.get('/read/$i', background: true),
      ];
      final assertions = pending
          .map((p) => expectLater(p, throwsA(isA<BackgroundReadDeferred>())))
          .toList();
      await Future<void>.delayed(Duration.zero);
      client.setBackgroundPaused(true);
      await Future.wait(assertions);
      expect(background.requests.length, 2);
      await expectLater(
        client.get('/new', background: true),
        throwsA(isA<BackgroundReadDeferred>()),
      );
      await client.post('/sos');
      client.setBackgroundPaused(false);
      final resumed = client.get('/still-needed', background: true);
      await Future<void>.delayed(Duration.zero);
      background.finish(2);
      await resumed;
      expect(background.requests.length, 3);
    },
  );

  test(
    reportCaseTitle('session invalidation prevents queued request acquiring a new account token', reportTitles),
    () async {
      var token = 'A';
      final background = HeldClient();
      final client = ApiClient(
        backgroundClient: background,
        accessTokenProvider: () async => token,
      );
      addTearDown(client.close);
      final pending = [
        for (var i = 0; i < 3; i++) client.get('/read/$i', background: true),
      ];
      final assertions = pending
          .map((p) => expectLater(p, throwsA(isA<BackgroundReadDeferred>())))
          .toList();
      await Future<void>.delayed(Duration.zero);
      token = 'B';
      client.cancelBackgroundReads();
      await Future.wait(assertions);
      expect(background.requests.length, 2);
      expect(
        background.requests.every(
          (request) => request.headers['Authorization'] == 'Bearer A',
        ),
        true,
      );
    },
  );
}

class HeldClient extends http.BaseClient {
  final requests = <http.BaseRequest>[];
  final results = <Completer<http.StreamedResponse>>[];
  @override
  Future<http.StreamedResponse> send(http.BaseRequest request) {
    requests.add(request);
    final result = Completer<http.StreamedResponse>();
    results.add(result);
    return Future.any([
      result.future,
      (request as http.AbortableRequest).abortTrigger!
          .then<http.StreamedResponse>((_) {
            throw http.RequestAbortedException(request.url);
          }),
    ]);
  }

  void finish(int index) => results[index].complete(
    http.StreamedResponse(Stream.value([123, 125]), 200),
  );
}
