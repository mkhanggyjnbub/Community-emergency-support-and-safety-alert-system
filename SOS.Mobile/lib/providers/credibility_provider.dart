import 'package:flutter/foundation.dart';

import '../data/repositories/credibility_repository.dart';
import '../models/app_failure.dart';
import '../models/credibility_model.dart';

class CredibilityProvider extends ChangeNotifier {
  CredibilityProvider(this._repository);

  final CredibilityRepository _repository;
  int _currentRequestId = 0;
  int _historyRequestId = 0;
  bool _disposed = false;
  bool _isLoading = false;
  bool _isHistoryLoading = false;
  bool _isSubmittingRestore = false;
  bool _isCheckInLoading = false;
  String? _currentErrorMessage;
  String? _historyErrorMessage;
  String? _restoreErrorMessage;
  CredibilityModel? _credibilityData;
  CredibilityRestoreRequestModel? _lastRestoreRequest;
  CredibilityCheckInModel? _checkInData;
  List<CredibilityHistoryModel> _historyItems = [];
  int _historyPageNumber = 1;
  int _historyTotalPages = 1;

  bool get isLoading => _isLoading;
  bool get isHistoryLoading => _isHistoryLoading;
  bool get isSubmittingRestore => _isSubmittingRestore;
  bool get isCheckInLoading => _isCheckInLoading;
  String? get currentErrorMessage => _currentErrorMessage;
  String? get historyErrorMessage => _historyErrorMessage;
  String? get errorMessage => _currentErrorMessage ?? _historyErrorMessage;
  String? get restoreErrorMessage => _restoreErrorMessage;
  CredibilityModel? get credibilityData => _credibilityData;
  CredibilityRestoreRequestModel? get lastRestoreRequest => _lastRestoreRequest;
  CredibilityCheckInModel? get checkInData => _checkInData;
  List<CredibilityHistoryModel> get historyItems => _historyItems;
  int get historyPageNumber => _historyPageNumber;
  int get historyTotalPages => _historyTotalPages;

  Future<void> fetchCurrentCredibility({String? targetUserId}) async {
    final requestId = ++_currentRequestId;
    _isLoading = true;
    _currentErrorMessage = null;
    _notify();

    try {
      final data = await _repository.getCurrentCredibility(
        targetUserId: targetUserId,
      );
      if (!_isCurrentRequest(requestId)) return;
      _credibilityData = data;
    } catch (error) {
      if (!_isCurrentRequest(requestId)) return;
      _currentErrorMessage = _message(error);
    } finally {
      if (_isCurrentRequest(requestId)) {
        _isLoading = false;
        _notify();
      }
    }
  }

  Future<void> fetchCheckInStatus() async {
    if (_disposed) return;
    try {
      _checkInData = await _repository.getCheckInStatus();
      _notify();
    } catch (error) {
      if (_disposed) return;
      _currentErrorMessage = _message(error);
      _notify();
    }
  }

  Future<bool> checkIn() async {
    if (_disposed || _isCheckInLoading || _checkInData?.checkedInToday == true) {
      return false;
    }
    _isCheckInLoading = true;
    _currentErrorMessage = null;
    _notify();
    try {
      _checkInData = await _repository.checkIn();
      await fetchCurrentCredibility();
      return true;
    } catch (error) {
      if (_disposed) return false;
      _currentErrorMessage = _message(error);
      return false;
    } finally {
      if (!_disposed) {
        _isCheckInLoading = false;
        _notify();
      }
    }
  }

  Future<void> fetchCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) async {
    final requestId = ++_historyRequestId;
    _isHistoryLoading = true;
    _historyErrorMessage = null;
    _notify();

    try {
      final page = await _repository.getCredibilityHistory(
        targetUserId: targetUserId,
        pageNumber: pageNumber,
        pageSize: pageSize,
        searchReason: searchReason,
      );
      if (!_isCurrentHistoryRequest(requestId)) return;
      _historyItems = page.items;
      _historyPageNumber = page.pageNumber;
      _historyTotalPages = page.totalPages;
    } catch (error) {
      if (!_isCurrentHistoryRequest(requestId)) return;
      _historyErrorMessage = _message(error);
    } finally {
      if (_isCurrentHistoryRequest(requestId)) {
        _isHistoryLoading = false;
        _notify();
      }
    }
  }

  Future<bool> submitRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) async {
    if (_isSubmittingRestore || _disposed) return false;

    _isSubmittingRestore = true;
    _restoreErrorMessage = null;
    _lastRestoreRequest = null;
    _notify();

    try {
      final request = await _repository.createRestoreRequest(
        credibilityHistoryId: credibilityHistoryId,
        requestContent: requestContent.trim(),
      );
      if (_disposed) return false;
      _lastRestoreRequest = request;
      return true;
    } catch (error) {
      if (_disposed) return false;
      _restoreErrorMessage = _message(error);
      return false;
    } finally {
      if (!_disposed) {
        _isSubmittingRestore = false;
        _notify();
      }
    }
  }

  void clearRestoreState() {
    _restoreErrorMessage = null;
    _lastRestoreRequest = null;
  }

  bool _isCurrentRequest(int requestId) =>
      !_disposed && requestId == _currentRequestId;

  bool _isCurrentHistoryRequest(int requestId) =>
      !_disposed && requestId == _historyRequestId;

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  static String _message(Object error) {
    if (error is AppFailure) return error.message;
    return 'An error occurred. Please try again.';
  }

  @override
  void dispose() {
    _disposed = true;
    _currentRequestId++;
    _historyRequestId++;
    super.dispose();
  }
}
