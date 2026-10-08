import 'package:flutter/foundation.dart';

import '../data/repositories/credibility_repository.dart';
import '../models/app_failure.dart';
import '../models/credibility_model.dart';

class CredibilityProvider extends ChangeNotifier {
  CredibilityProvider(this._repository);

  final CredibilityRepository _repository;

  bool _isLoading = false;
  bool _isHistoryLoading = false;
  bool _isSubmittingRestore = false;
  String? _errorMessage;
  String? _restoreErrorMessage;
  CredibilityModel? _credibilityData;
  CredibilityRestoreRequestModel? _lastRestoreRequest;
  List<CredibilityHistoryModel> _historyItems = [];

  bool get isLoading => _isLoading;
  bool get isHistoryLoading => _isHistoryLoading;
  bool get isSubmittingRestore => _isSubmittingRestore;
  String? get errorMessage => _errorMessage;
  String? get restoreErrorMessage => _restoreErrorMessage;
  CredibilityModel? get credibilityData => _credibilityData;
  CredibilityRestoreRequestModel? get lastRestoreRequest => _lastRestoreRequest;
  List<CredibilityHistoryModel> get historyItems => _historyItems;

  Future<void> fetchCurrentCredibility({String? targetUserId}) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      _credibilityData = await _repository.getCurrentCredibility(
        targetUserId: targetUserId,
      );
    } catch (error) {
      _errorMessage = _message(error);
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  Future<void> fetchCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) async {
    _isHistoryLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      _historyItems = await _repository.getCredibilityHistory(
        targetUserId: targetUserId,
        pageNumber: pageNumber,
        pageSize: pageSize,
        searchReason: searchReason,
      );
    } catch (error) {
      _errorMessage = _message(error);
    } finally {
      _isHistoryLoading = false;
      notifyListeners();
    }
  }

  Future<bool> submitRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) async {
    if (_isSubmittingRestore) return false;

    _isSubmittingRestore = true;
    _restoreErrorMessage = null;
    _lastRestoreRequest = null;
    notifyListeners();

    try {
      _lastRestoreRequest = await _repository.createRestoreRequest(
        credibilityHistoryId: credibilityHistoryId,
        requestContent: requestContent.trim(),
      );
      return true;
    } catch (error) {
      _restoreErrorMessage = _message(error);
      return false;
    } finally {
      _isSubmittingRestore = false;
      notifyListeners();
    }
  }

  void clearRestoreState() {
    _restoreErrorMessage = null;
    _lastRestoreRequest = null;
  }

  static String _message(Object error) {
    if (error is AppFailure) return error.message;
    return 'Đã xảy ra lỗi. Vui lòng thử lại.';
  }
}
