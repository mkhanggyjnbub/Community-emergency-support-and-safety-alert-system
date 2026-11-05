import 'dart:async';

import 'package:flutter/foundation.dart';

import '../data/repositories/rescue_repository.dart';
import '../models/app_failure.dart';
import '../models/rescue_model.dart';
import '../services/signalr_service.dart';

class RescueProvider extends ChangeNotifier {
  RescueProvider(this.repository, {SignalRService? realtime})
    : _realtime = realtime;

  final RescueRepository repository;
  final SignalRService? _realtime;
  List<RescueModel> requests = const [];
  bool loading = false;
  String? error;
  final Set<String> _accepting = <String>{};
  List<RescueHistoryItem> history = const [];
  bool historyLoading = false;
  bool historyLoadingMore = false;
  String? historyError;
  int historyTotalCount = 0;
  int _historyPage = 0;
  int _historyTotalPages = 0;
  int _revision = 0;
  bool _realtimeHandlersAdded = false;
  bool _realtimeEnabled = false;
  bool _reloadPending = false;

  static const int _historyPageSize = 20;

  bool get hasMoreHistory => _historyPage < _historyTotalPages;

  bool isAccepting(String sosRequestId) => _accepting.contains(sosRequestId);

  void startRealtime() {
    _realtimeEnabled = true;
    final realtime = _realtime;
    if (realtime == null || _realtimeHandlersAdded) return;
    realtime.onSosStatus(_receiveRealtimeChange);
    realtime.onRescueUpdate(_receiveRealtimeChange);
    realtime.onReconnected(_refreshFromRealtime);
    _realtimeHandlersAdded = true;
  }

  void _receiveRealtimeChange(List<Object?>? _) => _refreshFromRealtime();

  void _refreshFromRealtime() {
    if (!_realtimeEnabled) return;
    unawaited(load());
    if (history.isNotEmpty) unawaited(loadHistory());
  }

  Future<void> load() async {
    if (loading) {
      _reloadPending = true;
      return;
    }
    final revision = _revision;
    loading = true;
    error = null;
    notifyListeners();
    try {
      final loaded = await repository.getRescues();
      if (revision == _revision) requests = loaded;
    } catch (failure) {
      if (revision == _revision) {
        error = failure is AppFailure
            ? failure.message
            : 'Unable to load nearby SOS requests.';
      }
    } finally {
      if (revision == _revision) {
        loading = false;
        notifyListeners();
        if (_reloadPending) {
          _reloadPending = false;
          unawaited(load());
        }
      }
    }
  }

  Future<void> accept(String sosRequestId) async {
    if (!_accepting.add(sosRequestId)) return;
    final revision = _revision;
    error = null;
    notifyListeners();
    try {
      final accepted = await repository.accept(sosRequestId);
      if (revision != _revision) return;
      requests = requests
          .map(
            (item) => item.sosRequestId == sosRequestId
                ? item.copyWith(
                    rescueRequestId: accepted.rescueRequestId,
                    supportStatus: accepted.status,
                  )
                : item,
          )
          .toList(growable: false);
    } catch (failure) {
      if (revision == _revision) {
        error = failure is AppFailure
            ? failure.message
            : 'Unable to accept this SOS request.';
      }
      rethrow;
    } finally {
      if (revision == _revision) {
        _accepting.remove(sosRequestId);
        notifyListeners();
      }
    }
  }

  Future<void> loadHistory() async {
    if (historyLoading) return;
    final revision = _revision;
    historyLoading = true;
    historyError = null;
    notifyListeners();
    try {
      final result = await repository.getHistory(
        page: 1,
        pageSize: _historyPageSize,
      );
      if (revision != _revision) return;
      history = result.items;
      historyTotalCount = result.totalCount;
      _historyPage = result.page;
      _historyTotalPages = result.totalPages;
    } catch (failure) {
      if (revision == _revision) {
        historyError = failure is AppFailure
            ? failure.message
            : 'Unable to load rescue history.';
      }
    } finally {
      if (revision == _revision) {
        historyLoading = false;
        notifyListeners();
      }
    }
  }

  Future<void> loadMoreHistory() async {
    if (historyLoading || historyLoadingMore || !hasMoreHistory) return;
    final revision = _revision;
    historyLoadingMore = true;
    historyError = null;
    notifyListeners();
    try {
      final result = await repository.getHistory(
        page: _historyPage + 1,
        pageSize: _historyPageSize,
      );
      if (revision != _revision) return;
      final existingIds = history.map((item) => item.rescueRequestId).toSet();
      history = [
        ...history,
        ...result.items.where((item) => existingIds.add(item.rescueRequestId)),
      ];
      historyTotalCount = result.totalCount;
      _historyPage = result.page;
      _historyTotalPages = result.totalPages;
    } catch (failure) {
      if (revision == _revision) {
        historyError = failure is AppFailure
            ? failure.message
            : 'Unable to load more rescue history.';
      }
    } finally {
      if (revision == _revision) {
        historyLoadingMore = false;
        notifyListeners();
      }
    }
  }

  void clearSession() {
    _revision++;
    _realtimeEnabled = false;
    _reloadPending = false;
    requests = const [];
    loading = false;
    error = null;
    _accepting.clear();
    history = const [];
    historyLoading = false;
    historyLoadingMore = false;
    historyError = null;
    historyTotalCount = 0;
    _historyPage = 0;
    _historyTotalPages = 0;
    notifyListeners();
  }
}
