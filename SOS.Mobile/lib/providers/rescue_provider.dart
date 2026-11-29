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
  int realtimeRevision = 0;
  String? lastRealtimeSosRequestId;
  String? lastRealtimeRescueRequestId;
  bool _realtimeHandlersAdded = false;
  bool _realtimeEnabled = false;
  bool _reloadPending = false;
  bool additionalRequestBusy = false;
  String? additionalRequestError;
  bool completionBusy = false;
  String? completionError;
  bool cancellationBusy = false;
  String? cancellationError;

  static const int _historyPageSize = 20;

  bool get hasMoreHistory => _historyPage < _historyTotalPages;

  bool isAccepting(String sosRequestId) => _accepting.contains(sosRequestId);

  void startRealtime() {
    _realtimeEnabled = true;
    final realtime = _realtime;
    if (realtime == null || _realtimeHandlersAdded) return;
    realtime.onSosStatus(_receiveRealtimeChange);
    realtime.onRescueUpdate(_receiveRealtimeChange);
    realtime.onReconnected(_receiveRealtimeReconnect);
    _realtimeHandlersAdded = true;
  }

  void _receiveRealtimeChange(List<Object?>? arguments) {
    final value = arguments == null || arguments.isEmpty
        ? null
        : arguments.first;
    final change = value is Map ? Map<String, dynamic>.from(value) : null;
    lastRealtimeSosRequestId = change?['sosRequestId']?.toString();
    lastRealtimeRescueRequestId = change?['rescueRequestId']?.toString();
    realtimeRevision++;
    notifyListeners();
    _refreshFromRealtime();
  }

  void _receiveRealtimeReconnect() {
    lastRealtimeSosRequestId = null;
    lastRealtimeRescueRequestId = null;
    realtimeRevision++;
    notifyListeners();
    _refreshFromRealtime();
  }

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
      final loaded = (await repository.getRescues())
          .where(
            (item) =>
                item.rescueRequestId == null ||
                item.supportStatus?.toLowerCase() != 'pending',
          )
          .toList(growable: false);
      if (revision == _revision) {
        final enriched = await Future.wait(
          loaded.map((item) async {
            final rescueRequestId = item.rescueRequestId;
            if (rescueRequestId == null) return item;
            try {
              final detail = await repository.getDetail(rescueRequestId);
              return item.copyWith(detail: detail);
            } catch (_) {
              return item;
            }
          }),
        );
        if (revision == _revision) requests = enriched;
      }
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
      RescueDetail? detail;
      try {
        detail = await repository.getDetail(accepted.rescueRequestId);
      } catch (_) {
        error = 'Support was accepted, but its details could not be loaded.';
      }
      if (revision != _revision) return;
      requests = requests
          .map(
            (item) => item.sosRequestId == sosRequestId
                ? item.copyWith(
                    rescueRequestId: accepted.rescueRequestId,
                    supportStatus: accepted.status,
                    detail: detail,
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

  Future<AdditionalRescueRequestResult> createAdditionalRequest(
    String rescueRequestId,
    String reason,
    int requestedSupporterCount,
  ) async {
    if (additionalRequestBusy) {
      throw StateError('An additional rescue request is already being sent.');
    }
    final normalizedReason = reason.trim();
    if (normalizedReason.isEmpty || normalizedReason.length > 500) {
      throw ArgumentError(
        'A reinforcement reason is required and must not exceed 500 characters.',
      );
    }
    if (requestedSupporterCount < 1 || requestedSupporterCount > 2) {
      throw ArgumentError('Choose one or two additional Supporters.');
    }
    final revision = _revision;
    additionalRequestBusy = true;
    additionalRequestError = null;
    notifyListeners();
    try {
      return await repository.createAdditionalRequest(
        rescueRequestId,
        normalizedReason,
        requestedSupporterCount,
      );
    } catch (failure) {
      if (revision == _revision) {
        additionalRequestError = failure is AppFailure
            ? failure.message
            : 'Unable to request additional rescue support.';
      }
      rethrow;
    } finally {
      if (revision == _revision) {
        additionalRequestBusy = false;
        notifyListeners();
      }
    }
  }

  Future<RescueDetail> getDetail(String rescueRequestId) async {
    try {
      return await repository.getDetail(rescueRequestId);
    } catch (failure) {
      error = failure is AppFailure
          ? failure.message
          : 'Unable to load the protected rescue details.';
      notifyListeners();
      rethrow;
    }
  }

  Future<RescueCancellation> cancel(
    String rescueRequestId,
    String reason,
  ) async {
    if (cancellationBusy) {
      throw StateError('A rescue cancellation is already being sent.');
    }
    final normalizedReason = reason.trim();
    if (normalizedReason.isEmpty || normalizedReason.length > 500) {
      throw ArgumentError(
        'A cancellation reason is required and must not exceed 500 characters.',
      );
    }
    final revision = _revision;
    cancellationBusy = true;
    cancellationError = null;
    notifyListeners();
    try {
      final result = await repository.cancel(rescueRequestId, normalizedReason);
      if (revision == _revision) {
        requests = requests
            .where((item) => item.rescueRequestId != rescueRequestId)
            .toList(growable: false);
        await loadHistory();
      }
      return result;
    } catch (failure) {
      if (revision == _revision) {
        cancellationError = failure is AppFailure
            ? failure.message
            : 'Unable to cancel this rescue response.';
      }
      rethrow;
    } finally {
      if (revision == _revision) {
        cancellationBusy = false;
        notifyListeners();
      }
    }
  }

  Future<RescueCompletionSubmission> submitCompletion(
    String rescueRequestId,
    String imagePath,
  ) async {
    if (completionBusy) {
      throw StateError('A rescue completion is already being submitted.');
    }
    final revision = _revision;
    completionBusy = true;
    completionError = null;
    notifyListeners();
    try {
      final result = await repository.submitCompletion(
        rescueRequestId,
        imagePath,
      );
      if (revision == _revision) {
        unawaited(loadHistory());
      }
      return result;
    } catch (failure) {
      if (revision == _revision) {
        completionError = failure is AppFailure
            ? failure.message
            : 'Unable to submit rescue completion.';
      }
      rethrow;
    } finally {
      if (revision == _revision) {
        completionBusy = false;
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
    lastRealtimeSosRequestId = null;
    lastRealtimeRescueRequestId = null;
    _reloadPending = false;
    additionalRequestBusy = false;
    additionalRequestError = null;
    completionBusy = false;
    completionError = null;
    cancellationBusy = false;
    cancellationError = null;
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
