import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/profile_api.dart';
import 'package:community_emergency_sos/data/repositories/profile_repository.dart';

void main() {
  for (final verified in [true, false]) {
    for (final available in [true, false]) {
      test('availability $available preserves eKYC $verified', () async {
        final client = ApiClient(
          client: MockClient((request) async {
            expect(request.method, 'PUT');
            expect(request.url.path, endsWith('/support-availability'));
            expect(jsonDecode(request.body), {
              'isAvailableForSupport': available,
            });
            return http.Response(
              jsonEncode({
                'success': true,
                'data': {
                  'id': 'supporter',
                  'email': 'supporter@example.test',
                  'role': 'Supporter',
                  'isAvailableForSupport': available,
                  'isEkycVerified': verified,
                },
              }),
              200,
              headers: {'content-type': 'application/json'},
            );
          }),
        );
        addTearDown(client.close);
        final profile = await RemoteProfileRepository(
          ProfileApi(client),
        ).updateSupportAvailability(available);
        expect(profile.isAvailableForSupport, available);
        expect(profile.isEkycVerified, verified);
      });
    }
  }
}
