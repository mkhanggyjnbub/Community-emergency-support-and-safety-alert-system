import 'package:flutter/foundation.dart';
import '../data/repositories/credibility_repository.dart';
import '../models/credibility_model.dart';

class CredibilityProvider extends ChangeNotifier {
  final CredibilityRepository _repository;

  CredibilityProvider({CredibilityRepository? repository})
      : _repository = repository ?? CredibilityRepository();

  bool _isLoading = false;
  bool _isHistoryLoading = false;
  String? _errorMessage;
  CredibilityModel? _credibilityData;
  List<CredibilityHistoryModel> _historyItems = [];

  bool get isLoading => _isLoading;
  bool get isHistoryLoading => _isHistoryLoading;
  String? get errorMessage => _errorMessage;
  CredibilityModel? get credibilityData => _credibilityData;
  List<CredibilityHistoryModel> get historyItems => _historyItems;

  Future<void> fetchCurrentCredibility(String token, {String? targetUserId}) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      _credibilityData = await _repository.getCurrentCredibility(token, targetUserId: targetUserId);
    } catch (e) {
      _errorMessage = e.toString().replaceFirst('Exception: ', '');
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  Future<void> fetchCredibilityHistory(
    String token, {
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
        token,
        targetUserId: targetUserId,
        pageNumber: pageNumber,
        pageSize: pageSize,
        searchReason: searchReason,
      );
    } catch (e) {
      _errorMessage = e.toString().replaceFirst('Exception: ', '');
    } finally {
      _isHistoryLoading = false;
      notifyListeners();
    }
  }
}
