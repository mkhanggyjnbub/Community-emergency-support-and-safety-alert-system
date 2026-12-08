import 'dart:async';
import 'dart:io';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/profile_api.dart';
import 'package:community_emergency_sos/data/repositories/profile_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import '../../unit_case_titles.dart';

const reportTitles = {
  "profile maps ClientException to safe network feedback": "[UT405-01] ProfileReadFailureMapping_ProfileMapsClientExceptionToSafeNetworkFeedback_ProfileMapsClientExceptionToSafeNetworkFeedback",
  "profile maps SocketException to safe network feedback": "[UT405-02] ProfileReadFailureMapping_ProfileMapsSocketExceptionToSafeNetworkFeedback_ProfileMapsSocketExceptionToSafeNetworkFeedback",
  "profile maps TimeoutException to safe network feedback": "[UT405-03] ProfileReadFailureMapping_ProfileMapsTimeoutExceptionToSafeNetworkFeedback_ProfileMapsTimeoutExceptionToSafeNetworkFeedback"
};


void main() {
  for (final error in [
    http.ClientException(
      'Connection refused at http://127.0.0.1:5080/api/Profile',
    ),
    const SocketException('Connection refused'),
    TimeoutException('internal timeout'),
  ]) {
    test(
      reportCaseTitle('profile maps ${error.runtimeType} to safe network feedback', reportTitles),
      () async {
        final client = ApiClient(
          backgroundClient: MockClient((_) async => throw error),
        );
        addTearDown(client.close);
        final repository = RemoteProfileRepository(ProfileApi(client));
        await expectLater(
          repository.getProfile(),
          throwsA(
            isA<AppFailure>()
                .having((e) => e.kind, 'kind', FailureKind.network)
                .having(
                  (e) => e.message,
                  'safe message',
                  isNot(contains('127.0.0.1')),
                )
                .having((e) => e.message, 'action', contains('try again')),
          ),
        );
      },
    );
  }
}
