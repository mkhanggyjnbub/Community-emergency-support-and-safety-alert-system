import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/repositories/remote_failure.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:flutter_test/flutter_test.dart';
import '../../unit_case_titles.dart';

const reportTitles = {
  "preserves rate-limit retry timing as a retryable app failure": "[UT413-08] RemoteFailureMapper_RateLimitRetryTimingAsARetryableAppFailure_PreservesRateLimitRetryTimingAsARetryableAppFailure"
};


void main() {
  test(
    reportCaseTitle('preserves rate-limit retry timing as a retryable app failure', reportTitles),
    () async {
      await expectLater(
        guardRemoteRequest<void>(
          () => throw const ApiException(
            429,
            '{"message":"Try again later."}',
            retryAfterSeconds: 37,
          ),
        ),
        throwsA(
          isA<AppFailure>()
              .having((failure) => failure.kind, 'kind', FailureKind.network)
              .having((failure) => failure.statusCode, 'statusCode', 429)
              .having(
                (failure) => failure.retryAfterSeconds,
                'retryAfterSeconds',
                37,
              )
              .having(
                (failure) => failure.message,
                'message',
                'Try again later.',
              ),
        ),
      );
    },
  );
}
