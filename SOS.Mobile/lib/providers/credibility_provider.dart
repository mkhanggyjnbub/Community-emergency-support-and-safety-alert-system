import 'package:flutter/widgets.dart';

import '../data/repositories/credibility_repository.dart';
import '../models/app_failure.dart';
import '../models/credibility_model.dart';
import '../services/signalr_service.dart';

class CredibilityProvider extends ChangeNotifier with WidgetsBindingObserver {
  CredibilityProvider(this._repository, {SignalRService? realtime}) {
    WidgetsBinding.instance.addObserver(this);
    if (realtime != null) {
      _realtimeSubscriptions.add(
        realtime.onCredibilityChanged((_) => _refreshLoadedData()),
      );
      _realtimeSubscriptions.add(
        realtime.onSupporterLifecycleChanged((_) => _refreshLoadedData()),
      );
      _realtimeSubscriptions.add(
        realtime.onRestoreRequestChanged((arguments) {
          if (_pointType(arguments)?.toLowerCase() == 'credibility') {
            _refreshLoadedData();
          }
        }),
      );
      _realtimeSubscriptions.add(
        realtime.onDomainReconnected(_refreshLoadedData),
      );
    }
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) _refreshLoadedData();
  }

  final CredibilityRepository _repository;
  PenaltyAppealRepository? get penaltyAppeals =>
      _repository is PenaltyAppealRepository
      ? _repository as PenaltyAppealRepository
      : null;
  final List<RealtimeSubscription> _realtimeSubscriptions = [];
  int _currentRequestId = 0;
  int _historyRequestId = 0;
  int _accessRequestId = 0;
  String? _accessTargetUserId;
  bool _disposed = false;
  bool _isLoading = false;
  bool _isHistoryLoading = false;
  bool _hasLoadedCurrent = false;
  bool _hasLoadedHistory = false;
  bool _hasLoadedAccess = false;
  bool _isAccessLoading = false;
  bool _isSubmittingRestore = false;
  bool _isCheckInLoading = false;
  String? _currentErrorMessage;
  String? _historyErrorMessage;
  String? _restoreErrorMessage;
  String? _accessErrorMessage;
  CredibilityModel? _credibilityData;
  CredibilityRestoreRequestModel? _lastRestoreRequest;
  CredibilityCheckInModel? _checkInData;
  CredibilityAccessStatusModel? _accessStatus;
  List<CredibilityHistoryModel> _historyItems = [];
  int _historyPageNumber = 1;
  int _historyTotalPages = 1;

  bool get isLoading => _isLoading;
  bool get isHistoryLoading => _isHistoryLoading;
  bool get isSubmittingRestore => _isSubmittingRestore;
  bool get isCheckInLoading => _isCheckInLoading;
  bool get isAccessLoading => _isAccessLoading;
  String? get currentErrorMessage => _currentErrorMessage;
  String? get historyErrorMessage => _historyErrorMessage;
  String? get errorMessage => _currentErrorMessage ?? _historyErrorMessage;
  String? get restoreErrorMessage => _restoreErrorMessage;
  String? get accessErrorMessage => _accessErrorMessage;
  CredibilityModel? get credibilityData => _credibilityData;
  CredibilityRestoreRequestModel? get lastRestoreRequest => _lastRestoreRequest;
  CredibilityCheckInModel? get checkInData => _checkInData;
  CredibilityAccessStatusModel? get accessStatus => _accessStatus;
  List<CredibilityHistoryModel> get historyItems => _historyItems;
  int get historyPageNumber => _historyPageNumber;
  int get historyTotalPages => _historyTotalPages;

  CredibilityFeatureAccessModel? accessFor(String featureCode) =>
      _accessStatus?.feature(featureCode);

  Future<void> fetchAccessStatus({String? targetUserId}) async {
    final normalizedTarget = targetUserId?.trim();
    final requestedTarget = normalizedTarget == null || normalizedTarget.isEmpty
        ? null
        : normalizedTarget;
    if (_accessTargetUserId != requestedTarget) {
      // Do not render the previously viewed account while a different
      // account's access status is loading.
      _accessStatus = null;
    }
    _accessTargetUserId = requestedTarget;
    _hasLoadedAccess = true;
    final requestId = ++_accessRequestId;
    _isAccessLoading = true;
    _accessErrorMessage = null;
    _notify();

    try {
      final data = await _repository.getAccessStatus(
        targetUserId: requestedTarget,
      );
      if (_disposed || requestId != _accessRequestId) return;
      _accessStatus = data;
    } catch (error) {
      if (_disposed || requestId != _accessRequestId) return;
      _accessErrorMessage = _message(error);
    } finally {
      if (!_disposed && requestId == _accessRequestId) {
        _isAccessLoading = false;
        _notify();
      }
    }
  }

  Future<void> fetchCurrentCredibility({String? targetUserId}) async {
    _hasLoadedCurrent = true;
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
    if (_disposed ||
        _isCheckInLoading ||
        _checkInData?.checkedInToday == true) {
      return false;
    }
    _isCheckInLoading = true;
    _currentErrorMessage = null;
    _notify();
    try {
      _checkInData = await _repository.checkIn();
      await Future.wait([fetchCurrentCredibility(), fetchAccessStatus()]);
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
    _hasLoadedHistory = true;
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

  void _refreshLoadedData() {
    if (_disposed) return;
    if (_hasLoadedCurrent) {
      fetchCurrentCredibility();
      fetchCheckInStatus();
    }
    if (_hasLoadedHistory) {
      fetchCredibilityHistory(pageNumber: _historyPageNumber);
    }
    if (_hasLoadedAccess) {
      fetchAccessStatus(targetUserId: _accessTargetUserId);
    }
  }

  static String? _pointType(List<Object?>? arguments) {
    final payload = arguments?.isNotEmpty == true ? arguments!.first : null;
    return payload is Map ? payload['pointType']?.toString() : null;
  }

  static String _message(Object error) {
    if (error is AppFailure) return error.message;
    return 'An error occurred. Please try again.';
  }

  @override
  void dispose() {
    _disposed = true;
    WidgetsBinding.instance.removeObserver(this);
    _currentRequestId++;
    _historyRequestId++;
    _accessRequestId++;
    for (final unsubscribe in _realtimeSubscriptions) {
      unsubscribe();
    }
    _realtimeSubscriptions.clear();
    super.dispose();
  }
}
