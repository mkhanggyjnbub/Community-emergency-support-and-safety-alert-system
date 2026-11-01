import 'dart:async';
import 'dart:io';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/profile_api.dart';
import 'package:community_emergency_sos/data/repositories/profile_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';

void main() {
  for (final error in [
    http.ClientException(
      'Connection refused at http://127.0.0.1:5080/api/Profile',
    ),
    const SocketException('Connection refused'),
    TimeoutException('internal timeout'),
  ]) {
    test(
      'profile maps ${error.runtimeType} to safe network feedback',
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
