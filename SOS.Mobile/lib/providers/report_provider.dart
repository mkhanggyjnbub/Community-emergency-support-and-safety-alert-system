import 'package:flutter/foundation.dart';

import '../data/repositories/report_repository.dart';
import '../models/app_failure.dart';
import '../models/report_model.dart';
import '../models/violation_behavior_model.dart';
import 'session_provider.dart';

enum ReportState { idle, loading, ready, submitting, success, error }

class ReportProvider extends ChangeNotifier {
  ReportProvider(this._repository, this.session, this.target)
    : _version = session.sessionVersion {
    session.addListener(_sessionChanged);
  }
  final ReportRepository _repository;
  final SessionProvider session;
  final ReportTarget target;
  final int _version;
  bool _disposed = false;
  bool _expired = false;
  bool get active =>
      !_disposed &&
      !_expired &&
      session.sessionVersion == _version &&
      session.hasAuthenticatedSession &&
      const ['Customer', 'Supporter'].contains(session.currentUser?.userType);
  ReportState state = ReportState.idle;
  ReportSubmissionAccess? access;
  String? accessError;
  String? error;
  String? photoPath;
  DateTime? retryAt;
  SubmittedReport? result;
  void _notify() {
    if (!_disposed) notifyListeners();
  }

  void _sessionChanged() {
    if (!active) {
      _expired = true;
      photoPath = null;
      access = null;
      result = null;
      error = 'Your session changed. Please close this form and sign in again.';
      state = ReportState.error;
      _notify();
    }
  }

  Future<void> loadAccess() async {
    if (!active || state == ReportState.submitting) return;
    state = ReportState.loading;
    accessError = null;
    _notify();
    try {
      final value = await _repository.access();
      if (active) access = value;
    } on AppFailure catch (e) {
      if (active) accessError = e.message;
    }
    if (active) {
      state = ReportState.ready;
      _notify();
    }
  }

  Future<void> choosePhoto(String path) async {
    if (!active || state == ReportState.submitting) return;
    try {
      await _repository.validatePhoto(path);
      if (active && state != ReportState.submitting) {
        photoPath = path;
        error = null;
      }
    } on AppFailure catch (e) {
      if (active) error = e.toString();
    } on Exception {
      if (active) {
        error = 'Could not read this photo. Please choose another image.';
      }
    }
    _notify();
  }

  void removePhoto() {
    if (state != ReportState.submitting) {
      photoPath = null;
      _notify();
    }
  }

  Future<bool> submit(ViolationBehaviorModel behavior, String reason) async {
    if (!active ||
        state == ReportState.submitting ||
        result != null ||
        (retryAt != null && DateTime.now().isBefore(retryAt!))) {
      return false;
    }
    if (!behavior.isActive ||
        reason.trim().isEmpty ||
        reason.trim().length + behavior.behaviorName.trim().length + 3 > 1000) {
      error = 'Select an active behavior and enter a valid reason.';
      _notify();
      return false;
    }
    state = ReportState.submitting;
    error = null;
    _notify();
    try {
      final value = await _repository.submit(
        target: target,
        behaviorId: behavior.behaviorId,
        reason: reason,
        photoPath: photoPath,
        isCurrent: () => active,
      );
      if (!active) return false;
      result = value;
      photoPath = null;
      state = ReportState.success;
      _notify();
      return true;
    } on AppFailure catch (e) {
      if (!active) return false;
      error = e.message;
      if (e.statusCode == 429) {
        retryAt = DateTime.now().add(
          Duration(seconds: e.retryAfterSeconds ?? 5),
        );
      }
      state = ReportState.error;
      _notify();
      return false;
    }
  }

  @override
  void dispose() {
    _disposed = true;
    session.removeListener(_sessionChanged);
    photoPath = null;
    super.dispose();
  }
}
