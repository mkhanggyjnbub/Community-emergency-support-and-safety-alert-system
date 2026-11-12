import 'package:flutter/foundation.dart';

import '../data/repositories/supporter_performance_repository.dart';
import '../models/app_failure.dart';
import '../models/supporter_performance_model.dart';

class SupporterPerformanceProvider extends ChangeNotifier {
  SupporterPerformanceProvider(this._repository);

  final SupporterPerformanceRepository _repository;
  int _performanceRequestId = 0;
  int _historyRequestId = 0;
  bool _disposed = false;
  bool _isPerformanceLoading = false;
  bool _isHistoryLoading = false;
  bool isSubmitting = false;
  String? performanceErrorMessage;
  String? historyErrorMessage;
  SupporterPerformanceModel? performance;
  List<SupportPointHistoryModel> history = const [];
  int historyPageNumber = 1;
  int historyTotalPages = 1;
  int historyTotalItems = 0;

  bool get isLoading => _isPerformanceLoading || _isHistoryLoading;
  String? get errorMessage => performanceErrorMessage ?? historyErrorMessage;

  Future<void> load() async {
    await Future.wait<void>([loadPerformance(), loadHistory()]);
  }

  Future<void> loadPerformance() async {
    final requestId = ++_performanceRequestId;
    _isPerformanceLoading = true;
    performanceErrorMessage = null;
    _notify();
    try {
      final result = await _repository.getPerformance();
      if (!_isCurrentPerformanceRequest(requestId)) return;
      performance = result;
    } catch (error) {
      if (!_isCurrentPerformanceRequest(requestId)) return;
      performanceErrorMessage = _message(error);
    } finally {
      if (_isCurrentPerformanceRequest(requestId)) {
        _isPerformanceLoading = false;
        _notify();
      }
    }
  }

  Future<void> loadHistory({int pageNumber = 1, int pageSize = 10}) async {
    final requestId = ++_historyRequestId;
    _isHistoryLoading = true;
    historyErrorMessage = null;
    _notify();
    try {
      final page = await _repository.getHistory(
        pageNumber: pageNumber,
        pageSize: pageSize,
      );
      if (!_isCurrentHistoryRequest(requestId)) return;
      history = page.items;
      historyPageNumber = page.pageNumber;
      historyTotalPages = page.totalPages;
      historyTotalItems = page.totalItems;
    } catch (error) {
      if (!_isCurrentHistoryRequest(requestId)) return;
      historyErrorMessage = _message(error);
    } finally {
      if (_isCurrentHistoryRequest(requestId)) {
        _isHistoryLoading = false;
        _notify();
      }
    }
  }

  Future<bool> requestRestore(String historyId, String content) async {
    if (isSubmitting || _disposed) return false;
    isSubmitting = true;
    historyErrorMessage = null;
    _notify();
    try {
      await _repository.requestRestore(historyId, content.trim());
      if (_disposed) return false;
      await loadHistory(pageNumber: historyPageNumber);
      return !_disposed && historyErrorMessage == null;
    } catch (error) {
      if (_disposed) return false;
      historyErrorMessage = _message(error);
      return false;
    } finally {
      if (!_disposed) {
        isSubmitting = false;
        _notify();
      }
    }
  }

  bool _isCurrentPerformanceRequest(int requestId) =>
      !_disposed && requestId == _performanceRequestId;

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
    _performanceRequestId++;
    _historyRequestId++;
    super.dispose();
  }
}
