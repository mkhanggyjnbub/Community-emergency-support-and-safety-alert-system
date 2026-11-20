import 'dart:async';
import 'dart:io';

import '../../models/app_failure.dart';
import '../../models/report_model.dart';
import '../remote/api_client.dart';
import '../remote/report_api.dart';

class ReportRepository {
  const ReportRepository(this._api);
  final ReportApi _api;
  Future<ReportSubmissionAccess> access() => _request(
    () async => ReportSubmissionAccess.fromJson(await _api.getAccess()),
  );
  Future<SubmittedReport> submit({
    required ReportTarget target,
    required String behaviorId,
    required String reason,
    String? photoPath,
    bool Function()? isCurrent,
  }) => _request(() async {
    if (!target.isValid ||
        behaviorId.isEmpty ||
        reason.trim().isEmpty ||
        reason.trim().length > 1000) {
      throw const AppFailure(
        FailureKind.validation,
        'Check the target, violation behavior and reason.',
      );
    }
    if (target.requiresPhoto && photoPath == null) {
      throw const AppFailure(
        FailureKind.validation,
        'A report photo is required.',
      );
    }
    if (!target.requiresPhoto && photoPath != null) {
      throw const AppFailure(
        FailureKind.validation,
        'Comment reports do not accept a photo.',
      );
    }
    final mime = photoPath == null ? null : await validatePhoto(photoPath);
    if (isCurrent != null && !isCurrent()) {
      throw const AppFailure(
        FailureKind.unauthorized,
        'Your session changed. Please sign in again.',
      );
    }
    final result = SubmittedReport.fromJson(
      await _api.submit(
        targetType: target.type,
        targetId: target.id,
        behaviorId: behaviorId,
        reason: reason.trim(),
        photoPath: photoPath,
        mime: mime,
      ),
    );
    if (result.targetType != target.type ||
        result.targetId.toLowerCase() != target.id.toLowerCase()) {
      throw const FormatException('Report confirmation target does not match.');
    }
    return result;
  });
  // Check signature as well as extension; backend performs the final image validation.
  Future<String> validatePhoto(String path) async {
    final file = File(path);
    final size = await file.length();
    if (size <= 0 || size > 5 * 1024 * 1024) {
      throw const AppFailure(
        FailureKind.validation,
        'Choose a JPEG or PNG photo no larger than 5 MB.',
      );
    }
    final handle = await file.open();
    late List<int> bytes;
    try {
      bytes = await handle.read(8);
    } finally {
      await handle.close();
    }
    final name = path.toLowerCase();
    if ((name.endsWith('.jpg') || name.endsWith('.jpeg')) &&
        bytes.length >= 3 &&
        bytes[0] == 255 &&
        bytes[1] == 216 &&
        bytes[2] == 255) {
      return 'image/jpeg';
    }
    const png = [137, 80, 78, 71, 13, 10, 26, 10];
    if (name.endsWith('.png') &&
        bytes.length == 8 &&
        List.generate(8, (i) => bytes[i] == png[i]).every((v) => v)) {
      return 'image/png';
    }
    throw const AppFailure(
      FailureKind.validation,
      'Only genuine JPEG and PNG photos are accepted.',
    );
  }

  Future<T> _request<T>(Future<T> Function() run) async {
    try {
      return await run();
    } on AppFailure {
      rethrow;
    } on ApiException catch (e) {
      throw AppFailure(
        e.statusCode == 401
            ? FailureKind.unauthorized
            : e.statusCode == 409
            ? FailureKind.conflict
            : e.statusCode == 404
            ? FailureKind.notFound
            : e.statusCode >= 500
            ? FailureKind.server
            : FailureKind.validation,
        e.message,
        statusCode: e.statusCode,
        code: e.code,
        retryAfterSeconds: e.retryAfterSeconds,
      );
    } on TimeoutException {
      throw const AppFailure(
        FailureKind.network,
        'Request timed out. Submission may have reached the server; check before sending again.',
      );
    } on FormatException {
      throw const AppFailure(
        FailureKind.server,
        'The server returned an invalid response. Check before sending again.',
      );
    } on Exception {
      throw const AppFailure(
        FailureKind.network,
        'Could not connect or read the photo. Check before sending again.',
      );
    }
  }
}
