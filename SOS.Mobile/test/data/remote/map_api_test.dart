import 'dart:convert';

import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/map_api.dart';
import 'package:community_emergency_sos/data/repositories/map_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/checkpoint_model.dart';
import 'package:community_emergency_sos/models/dangerous_route_model.dart';
import 'package:community_emergency_sos/models/safety_verification_model.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import '../../unit_case_titles.dart';

const reportTitles = {
  "public and owned checkpoints and routes retain separate endpoints": "[UT393-01] PublicAndOwnedCheckpointAndRouteRetrieval_PublicAndOwnedCheckpointsAndRoutesRetainSeparateEndpoints_PublicAndOwnedCheckpointsAndRoutesRetainSeparateEndpoints",
  "danger zones reject an invalid boundary and retain a published polygon": "[UT394-01] GetDangerZones_AnInvalidBoundaryAndRetainAPublishedPolygon_RejectAnInvalidBoundaryAndRetainAPublishedPolygon",
  "place lookup escapes the query and skips suggestions without identities": "[UT397-01] SearchPlaces_PlaceLookupEscapesTheQueryAndSkipsSuggestionsWithoutIdentities_PlaceLookupEscapesTheQueryAndSkipsSuggestionsWithoutIdentities",
  "checkpoint changes keep their resource identity and request status": "[UT395-01] RequestCheckpointUpdate_TheirResourceIdentityAndRequestStatus_KeepTheirResourceIdentityAndRequestStatus",
  "community route updates and removals use the pending moderation workflow": "[UT396-01] RequestDangerousRouteUpdate_AndRemovalsUseThePendingModerationWorkflow_UpdatesAndRemovalsUseThePendingModerationWorkflow",
  "safety verification preserves client identity across a retry": "[UT398-01] SubmitSafetyVerification_ClientIdentityAcrossARetry_PreservesClientIdentityAcrossARetry",
  "Map repository maps HTTP 400 to validation": "[UT413-01] RemoteFailureMapper_MapRepositoryMapsHTTP400ToValidation_MapRepositoryMapsHTTP400ToValidation",
  "Map repository maps HTTP 401 to unauthorized": "[UT413-02] RemoteFailureMapper_MapRepositoryMapsHTTP401ToUnauthorized_MapRepositoryMapsHTTP401ToUnauthorized",
  "Map repository maps HTTP 403 to unauthorized": "[UT413-03] RemoteFailureMapper_MapRepositoryMapsHTTP403ToUnauthorized_MapRepositoryMapsHTTP403ToUnauthorized",
  "Map repository maps HTTP 404 to notFound": "[UT413-04] RemoteFailureMapper_MapRepositoryMapsHTTP404ToNotFound_MapRepositoryMapsHTTP404ToNotFound",
  "Map repository maps HTTP 409 to conflict": "[UT413-05] RemoteFailureMapper_MapRepositoryMapsHTTP409ToConflict_MapRepositoryMapsHTTP409ToConflict",
  "Map repository maps HTTP 429 to network": "[UT413-06] RemoteFailureMapper_MapRepositoryMapsHTTP429ToNetwork_MapRepositoryMapsHTTP429ToNetwork",
  "Map repository maps HTTP 503 to server": "[UT413-07] RemoteFailureMapper_MapRepositoryMapsHTTP503ToServer_MapRepositoryMapsHTTP503ToServer"
};


const _checkpoint = {
  'checkpointId': 'checkpoint-1',
  'checkpointName': 'North entrance',
  'latitude': 10.77,
  'longitude': 106.69,
  'status': 'approved',
};
const _route = {
  'routeId': 'route-1',
  'routeName': 'Bridge approach',
  'startLatitude': 10.77,
  'startLongitude': 106.69,
  'endLatitude': 10.78,
  'endLongitude': 106.70,
};

void main() {
  test(
    reportCaseTitle('public and owned checkpoints and routes retain separate endpoints', reportTitles),
    () async {
      final paths = <String>[];
      final repository = _repository((request) {
        paths.add(request.url.path);
        final isCheckpoint = request.url.path.contains('checkpoints');
        return isCheckpoint
            ? [
                _checkpoint,
                {..._checkpoint, 'checkpointId': 'bad', 'latitude': 92},
              ]
            : [
                _route,
                {..._route, 'routeId': 'bad', 'endLongitude': 181},
              ];
      });

      expect((await repository.getCheckpoints()).single.id, 'checkpoint-1');
      expect(
        (await repository.getOwnedCheckpoints()).single.id,
        'checkpoint-1',
      );
      expect((await repository.getDangerousRoutes()).single.id, 'route-1');
      expect((await repository.getOwnedDangerousRoutes()).single.id, 'route-1');
      expect(paths, [
        '/api/map/checkpoints',
        '/api/map/checkpoints/mine',
        '/api/map/dangerous-routes',
        '/api/map/dangerous-routes/mine',
      ]);
    },
  );

  test(
    reportCaseTitle('danger zones reject an invalid boundary and retain a published polygon', reportTitles),
    () async {
      final repository = _repository((request) {
        expect(request.url.path, '/api/map/danger-zones');
        return [
          {
            'zoneId': 'square',
            'zoneName': 'Published hazard',
            'boundary': [
              {'latitude': 10, 'longitude': 106},
              {'latitude': 11, 'longitude': 106},
              {'latitude': 11, 'longitude': 107},
              {'latitude': 10, 'longitude': 107},
            ],
          },
          {'zoneId': 'bad', 'boundary': []},
        ];
      });

      final result = (await repository.getDangerZones()).single;
      expect(result.id, 'square');
      expect(result.distanceTo(10.5, 106.5), 0);
      expect(result.distanceTo(10.5, 107.1), greaterThan(1000));
    },
  );

  test(
    reportCaseTitle('place lookup escapes the query and skips suggestions without identities', reportTitles),
    () async {
      final repository = _repository((request) {
        if (request.url.path.endsWith('/search')) {
          expect(request.url.queryParameters['query'], 'Quận 1 & 3');
          return [
            {'refId': 'local&one', 'name': 'Town hall'},
            {'name': 'Malformed data'},
          ];
        }
        expect(request.url.path, '/api/map/places/detail');
        expect(request.url.queryParameters['refId'], 'local&one');
        return {'name': 'Town hall', 'latitude': 10.77, 'longitude': 106.69};
      });
      final place = (await repository.searchPlaces('Quận 1 & 3')).single;
      expect(place.refId, 'local&one');
      final detail = await repository.getPlaceDetail(place.refId);
      expect(detail.name, 'Town hall');
      expect(detail.longitude, 106.69);
    },
  );

  test(
    reportCaseTitle('checkpoint changes keep their resource identity and request status', reportTitles),
    () async {
      final methods = <String>[];
      final repository = _repository((request) {
        expect(request.url.path, '/api/map/checkpoints/checkpoint-1');
        methods.add(request.method);
        if (request.method == 'PUT') {
          expect(
            request.headers['content-type'],
            startsWith('multipart/form-data'),
          );
          expect(request.body, contains('New location label'));
          expect(request.body, contains('2030-11-26T02:00:00.000Z'));
        }
        return {
          'changeRequestId': 'request-${request.method}',
          'requestType': request.method == 'PUT' ? 'update' : 'delete',
          'status': 'pending',
          'checkpoint': _checkpoint,
        };
      });

      final update = await repository.requestCheckpointUpdate(
        'checkpoint-1',
        UpdateCheckpointInput(
          name: 'New location label',
          expiresAt: DateTime.utc(2030, 11, 26, 2),
        ),
      );
      final deletion = await repository.requestCheckpointDelete('checkpoint-1');
      expect(update.checkpoint.id, 'checkpoint-1');
      expect(update.status, 'pending');
      expect(deletion.requestType, 'delete');
      expect(methods, ['PUT', 'DELETE']);
    },
  );

  test(
    reportCaseTitle('community route updates and removals use the pending moderation workflow', reportTitles),
    () async {
      final repository = _repository((request) {
        expect(request.url.path, '/api/map/dangerous-routes/route-1');
        if (request.method == 'PUT') {
          final body = jsonDecode(request.body) as Map<String, dynamic>;
          expect(body['status'], 'pending');
          expect(body['routeName'], 'Bridge approach');
        }
        return {
          'changeRequestId': 'change',
          'requestType': request.method == 'PUT' ? 'update' : 'delete',
          'status': 'pending',
          'route': _route,
        };
      });

      final update = await repository.requestDangerousRouteUpdate(
        'route-1',
        const CreateDangerousRouteInput(
          name: 'Bridge approach',
          startLatitude: 10.77,
          startLongitude: 106.69,
          endLatitude: 10.78,
          endLongitude: 106.70,
          riskLevel: 'high',
        ),
      );
      final deletion = await repository.requestDangerousRouteDelete('route-1');
      expect(update.status, 'pending');
      expect(deletion.requestType, 'delete');
    },
  );

  test(
    reportCaseTitle('safety verification preserves client identity across a retry', reportTitles),
    () async {
      final responseIds = <String>[];
      final repository = _repository((request) {
        if (request.method == 'GET') {
          expect(request.url.path, '/api/map/safety-verifications/mine');
          return [
            {'targetType': 'checkpoint', 'targetId': 'checkpoint-1'},
            {'targetType': 'checkpoint'},
          ];
        }
        expect(request.url.path, '/api/map/safety-verifications');
        final body = jsonDecode(request.body) as Map<String, dynamic>;
        responseIds.add(body['clientResponseId'] as String);
        expect(body['response'], 'safe');
        expect(body['latitude'], 10.77);
        return {
          'verificationId': 'result-1',
          'targetType': body['targetType'],
          'targetId': body['targetId'],
          'response': body['response'],
          'safeCount': 1,
        };
      });
      Future<SafetyVerificationResult> submit() =>
          repository.submitSafetyVerification(
            clientResponseId: 'fixed-response-id',
            targetType: 'checkpoint',
            targetId: 'checkpoint-1',
            answer: SafetyVerificationAnswer.safe,
            latitude: 10.77,
            longitude: 106.69,
          );

      expect((await submit()).id, 'result-1');
      expect((await submit()).id, 'result-1');
      expect(responseIds, ['fixed-response-id', 'fixed-response-id']);
      expect(
        (await repository.getSubmittedSafetyVerifications()).single.key,
        'checkpoint:checkpoint-1',
      );
    },
  );

  for (final (status, failure) in [
    (400, FailureKind.validation),
    (401, FailureKind.unauthorized),
    (403, FailureKind.unauthorized),
    (404, FailureKind.notFound),
    (409, FailureKind.conflict),
    (429, FailureKind.network),
    (503, FailureKind.server),
  ]) {
    test(reportCaseTitle('Map repository maps HTTP $status to ${failure.name}', reportTitles), () async {
      final repository = _repository(
        (_) => {'message': 'Fixture rejection'},
        status: status,
      );
      await expectLater(
        repository.getOwnedCheckpoints(),
        throwsA(
          isA<AppFailure>().having((value) => value.kind, 'kind', failure),
        ),
      );
    });
  }
}

RemoteMapRepository _repository(
  Object Function(http.Request) respond, {
  int status = 200,
}) {
  final client = MockClient((request) async {
    return http.Response(
      jsonEncode(respond(request)),
      status,
      headers: {'content-type': 'application/json'},
    );
  });
  return RemoteMapRepository(
    MapApi(
      ApiClient(client: client, accessTokenProvider: () async => 'test-token'),
    ),
  );
}
