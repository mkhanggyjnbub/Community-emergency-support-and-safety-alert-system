import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:path/path.dart' as path;
import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/profile_api.dart';
import 'package:community_emergency_sos/data/repositories/profile_repository.dart';
import '../../unit_case_titles.dart';

const reportTitles = {
  "profile upload sends authenticated multipart avatar and maps Cloudinary URL": "[UT404-02] ProfileAvatarUploadAndRetry_ProfileUploadSendsAuthenticatedMultipartAvatarAndMapsCloudinaryURL_ProfileUploadSendsAuthenticatedMultipartAvatarAndMapsCloudinaryURL",
  "expired-token retry rebuilds the avatar stream without losing file bytes": "[UT404-01] ProfileAvatarUploadAndRetry_ExpiredTokenRetryRebuildsTheAvatarStreamWithoutLosingFileBytes_ExpiredTokenRetryRebuildsTheAvatarStreamWithoutLosingFileBytes"
};


class _MultipartClient extends http.BaseClient {
  _MultipartClient(this.handle);
  final Future<http.StreamedResponse> Function(http.MultipartRequest) handle;
  @override
  Future<http.StreamedResponse> send(http.BaseRequest request) {
    expect(request, isA<http.MultipartRequest>());
    return handle(request as http.MultipartRequest);
  }
}

http.StreamedResponse response(int status, Object data) =>
    http.StreamedResponse(
      Stream.value(utf8.encode(jsonEncode(data))),
      status,
      headers: {'content-type': 'application/json'},
    );

void main() {
  late Directory directory;
  late File avatar;
  final png = base64Decode(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jCioAAAAASUVORK5CYII=',
  );
  const cloudUrl =
      'https://res.cloudinary.com/example/image/upload/avatars/new.png';
  final success = {
    'success': true,
    'data': {
      'id': 'owner',
      'fullName': 'Nguyễn Minh An',
      'email': 'test@example.com',
      'avatarUrl': cloudUrl,
    },
  };
  setUp(() async {
    directory = await Directory.systemTemp.createTemp(
      'sos-avatar-upload-test-',
    );
    avatar = await File(
      path.join(directory.path, 'avatar.png'),
    ).writeAsBytes(png);
  });
  tearDown(() async {
    final target = await directory.resolveSymbolicLinks();
    final temporaryRoot = await Directory.systemTemp.resolveSymbolicLinks();
    if (!path.isWithin(temporaryRoot, target) ||
        !path.basename(target).startsWith('sos-avatar-upload-test-')) {
      throw StateError('Refusing to remove a directory outside the fixture.');
    }
    await Directory(target).delete(recursive: true);
  });

  test(
    reportCaseTitle('profile upload sends authenticated multipart avatar and maps Cloudinary URL', reportTitles),
    () async {
      final transport = _MultipartClient((request) async {
        expect(request.method, 'PUT');
        expect(request.url.path, endsWith('/Profile'));
        expect(request.headers['Authorization'], 'Bearer test-token');
        expect(request.fields['fullName'], 'Nguyễn Minh An');
        expect(request.files.single.field, 'avatar');
        expect(request.files.single.filename, 'avatar.png');
        final wire = await request.finalize().toBytes();
        final text = utf8.decode(wire, allowMalformed: true);
        expect(text, contains('name="avatar"; filename="avatar.png"'));
        expect(text, contains('name="fullName"'));
        expect(wire, containsAllInOrder(png));
        return response(200, success);
      });
      final client = ApiClient(
        client: transport,
        accessTokenProvider: () async => 'test-token',
      );
      final user = await RemoteProfileRepository(
        ProfileApi(client),
      ).updateProfile({'fullName': 'Nguyễn Minh An'}, avatarPath: avatar.path);
      expect(user.avatarUrl, cloudUrl);
      expect(user.id, 'owner');
      expect(user.fullName, 'Nguyễn Minh An');
    },
  );

  test(
    reportCaseTitle('expired-token retry rebuilds the avatar stream without losing file bytes', reportTitles),
    () async {
      var calls = 0;
      var refreshes = 0;
      var token = 'expired-token';
      final transport = _MultipartClient((request) async {
        calls++;
        expect(request.files.single.field, 'avatar');
        final wire = await request.finalize().toBytes();
        expect(wire, containsAllInOrder(png));
        if (calls == 1) return response(401, {'message': 'Expired'});
        expect(request.headers['Authorization'], 'Bearer refreshed-token');
        return response(200, success);
      });
      final client = ApiClient(
        client: transport,
        accessTokenProvider: () async => token,
      );
      client.refreshSession = () async {
        refreshes++;
        token = 'refreshed-token';
        return true;
      };
      final user = await RemoteProfileRepository(
        ProfileApi(client),
      ).updateProfile({'fullName': 'Nguyễn Minh An'}, avatarPath: avatar.path);
      expect(user.avatarUrl, cloudUrl);
      expect(calls, 2);
      expect(refreshes, 1);
    },
  );
}
