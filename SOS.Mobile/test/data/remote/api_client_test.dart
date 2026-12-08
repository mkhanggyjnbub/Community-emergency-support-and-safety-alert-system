import 'dart:io';

import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import '../../unit_case_titles.dart';

const reportTitles = {
  "uploadFile includes custom headers in the multipart request": "[UT389-07] ApiClient_UploadFileIncludesCustomHeadersInTheMultipartRequest_UploadFileIncludesCustomHeadersInTheMultipartRequest"
};


void main() {
  test(reportCaseTitle('uploadFile includes custom headers in the multipart request', reportTitles), () async {
    late http.BaseRequest capturedRequest;
    final client = MockClient((request) async {
      capturedRequest = request;
      return http.Response('{"id":"checkpoint-1"}', 200);
    });
    final apiClient = ApiClient(client: client);
    final directory = await Directory.systemTemp.createTemp(
      'api-client-upload-test-',
    );
    final file = File('${directory.path}${Platform.pathSeparator}image.jpg');

    try {
      await file.writeAsBytes([1, 2, 3]);

      await apiClient.uploadFile(
        '/Map/checkpoints',
        filePath: file.path,
        fields: {'checkpointName': 'Flooded road'},
        headers: {'Idempotency-Key': 'request-123'},
      );

      expect(capturedRequest.headers['Idempotency-Key'], 'request-123');
    } finally {
      apiClient.close();
      await directory.delete(recursive: true);
    }
  });
}
