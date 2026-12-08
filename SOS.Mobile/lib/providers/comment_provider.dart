import 'dart:async';

import 'package:flutter/foundation.dart';

import '../data/repositories/comment_repository.dart';
import '../models/app_failure.dart';
import '../utils/credibility_access_error.dart';
import '../models/comment_model.dart';
import '../services/signalr_service.dart';

enum CommentLoadState { idle, loading, ready, error }

class CommentProvider extends ChangeNotifier {
  CommentProvider(
    this._repository, {
    SignalRService? realtime,
    bool Function()? canUseRealtime,
  }) : _realtime = realtime,
       _canUseRealtime = canUseRealtime ?? _alwaysAllowRealtime {
    _bindRealtime();
  }

  static const int pageSize = 5;
  final CommentRepository _repository;
  final SignalRService? _realtime;
  final bool Function() _canUseRealtime;
  CommentTarget? target;
  CommentLoadState state = CommentLoadState.idle;
  List<MapComment> comments = const [];
  int totalCount = 0;
  int currentPage = 0;
  int totalPages = 0;
  String sort = 'newest';
  String? errorMessage;
  String? loadMoreErrorMessage;
  bool isLoadingMore = false;
  bool isRefreshing = false;
  bool isSubmitting = false;
  int newCommentCount = 0;
  int visibleCommentCount = 0;
  int _revision = 0;
  bool _disposed = false;
  String? _watchingTargetKey;
  Future<void>? _realtimeSync;
  bool _paginationNeedsSync = false;
  final Set<String> _seenRealtimeEvents = <String>{};
  final Set<String> _processedDeletedCommentIds = <String>{};
  final Set<String> _pendingCreatedCommentIds = <String>{};
  Timer? _commentCooldownTimer;
  DateTime? _commentCooldownUntil;

  int get commentCooldownSeconds {
    final until = _commentCooldownUntil;
    if (until == null) return 0;
    final milliseconds = until.difference(DateTime.now()).inMilliseconds;
    return milliseconds <= 0 ? 0 : (milliseconds / 1000).ceil();
  }

  bool get isCommentCooldownActive => commentCooldownSeconds > 0;

  bool get hasMore => currentPage < totalPages;
  bool get canLoadMore =>
      visibleCommentCount < comments.length ||
      hasMore ||
      comments.length < totalCount;
  bool get canCollapse =>
      visibleCommentCount > pageSize &&
      !hasMore &&
      comments.length >= totalCount;
  List<MapComment> get visibleComments =>
      comments.take(visibleCommentCount).toList(growable: false);

  void reset() {
    final previous = target;
    if (previous != null) unawaited(_leaveTarget(previous));
    _revision++;
    target = null;
    state = CommentLoadState.idle;
    comments = const [];
    totalCount = 0;
    currentPage = 0;
    totalPages = 0;
    errorMessage = null;
    loadMoreErrorMessage = null;
    isLoadingMore = false;
    isRefreshing = false;
    isSubmitting = false;
    newCommentCount = 0;
    visibleCommentCount = 0;
    sort = 'newest';
    _seenRealtimeEvents.clear();
    _processedDeletedCommentIds.clear();
    _pendingCreatedCommentIds.clear();
    _paginationNeedsSync = false;
    _clearCommentCooldown();
    _notify();
  }

  Future<void> open(CommentTarget nextTarget) async {
    if (target?.key == nextTarget.key && state != CommentLoadState.idle) return;
    final previous = target;
    if (previous != null && previous.key != nextTarget.key) {
      await _leaveTarget(previous);
    }
    target = nextTarget;
    comments = const [];
    totalCount = 0;
    currentPage = 0;
    totalPages = 0;
    errorMessage = null;
    loadMoreErrorMessage = null;
    isLoadingMore = false;
    isRefreshing = false;
    isSubmitting = false;
    newCommentCount = 0;
    visibleCommentCount = 0;
    sort = 'newest';
    _seenRealtimeEvents.clear();
    _processedDeletedCommentIds.clear();
    _pendingCreatedCommentIds.clear();
    _paginationNeedsSync = false;
    state = CommentLoadState.loading;
    final revision = ++_revision;
    _notify();
    unawaited(_watchTarget(nextTarget));
    await _loadPage(1, revision, append: false);
  }

  Future<void> close(CommentTarget closingTarget) async {
    if (target?.key != closingTarget.key) return;
    _revision++;
    await _leaveTarget(closingTarget);
    if (_disposed || target?.key != closingTarget.key) return;
    target = null;
    state = CommentLoadState.idle;
    comments = const [];
    totalCount = 0;
    currentPage = 0;
    totalPages = 0;
    errorMessage = null;
    loadMoreErrorMessage = null;
    isRefreshing = false;
    newCommentCount = 0;
    visibleCommentCount = 0;
    _paginationNeedsSync = false;
    _pendingCreatedCommentIds.clear();
    _notify();
  }

  Future<void> retry() async {
    final current = target;
    if (current == null) return;
    state = CommentLoadState.loading;
    errorMessage = null;
    loadMoreErrorMessage = null;
    newCommentCount = 0;
    visibleCommentCount = 0;
    _pendingCreatedCommentIds.clear();
    final revision = ++_revision;
    _notify();
    await _loadPage(1, revision, append: false);
  }

  Future<void> changeSort(String value) async {
    if (value == sort ||
        (value != 'newest' && value != 'oldest') ||
        isRefreshing ||
        isLoadingMore ||
        isSubmitting) {
      return;
    }
    final current = target;
    if (current == null) return;
    final previousSort = sort;
    sort = value;
    isRefreshing = true;
    errorMessage = null;
    loadMoreErrorMessage = null;
    final pendingCreatedAtStart = Set<String>.of(_pendingCreatedCommentIds);
    final revision = ++_revision;
    _notify();
    try {
      final response = await _repository.list(
        current,
        page: 1,
        pageSize: pageSize,
        sort: value,
      );
      if (_disposed || revision != _revision || target?.key != current.key) {
        return;
      }
      comments = _deduplicate(response.items);
      totalCount = response.totalCount;
      currentPage = response.page;
      totalPages = response.totalPages;
      visibleCommentCount = comments.length.clamp(0, pageSize).toInt();
      _pendingCreatedCommentIds.removeAll(pendingCreatedAtStart);
      newCommentCount = _pendingCreatedCommentIds.length;
      _paginationNeedsSync = _pendingCreatedCommentIds.isNotEmpty;
      state = CommentLoadState.ready;
    } catch (error) {
      if (!_disposed && revision == _revision) {
        sort = previousSort;
        errorMessage = error.toString();
      }
    } finally {
      if (!_disposed && revision == _revision) {
        isRefreshing = false;
        _notify();
        _schedulePendingRealtimeSync();
      }
    }
  }

  Future<void> loadMore() async {
    if (!canLoadMore ||
        isLoadingMore ||
        isRefreshing ||
        state != CommentLoadState.ready) {
      return;
    }
    loadMoreErrorMessage = null;
    if (visibleCommentCount < comments.length) {
      visibleCommentCount = (visibleCommentCount + pageSize)
          .clamp(0, comments.length)
          .toInt();
      _notify();
      return;
    }
    isLoadingMore = true;
    final revision = _revision;
    final targetKey = target?.key;
    _notify();
    if (_paginationNeedsSync) {
      await _resyncLoadedPages(showAllLoaded: true);
    } else if (hasMore) {
      await _loadPage(currentPage + 1, revision, append: true);
    } else {
      await _resyncLoadedPages(showAllLoaded: true);
    }
    if (!_disposed && target?.key == targetKey) {
      isLoadingMore = false;
      _notify();
      _schedulePendingRealtimeSync();
    }
  }

  void collapse() {
    if (!canCollapse) return;
    visibleCommentCount = comments.length < pageSize
        ? comments.length
        : pageSize;
    _notify();
  }

  Future<bool> create(String value) async {
    final current = target;
    final content = value.trim();
    if (current == null ||
        content.isEmpty ||
        content.length > 1000 ||
        isSubmitting ||
        isRefreshing ||
        isCommentCooldownActive) {
      return false;
    }
    isSubmitting = true;
    errorMessage = null;
    final revision = _revision;
    _notify();
    try {
      final created = await _repository.create(current, content);
      if (revision != _revision || target?.key != current.key) return false;
      if (created.status != 'published') {
        _startCommentCooldown(created.cooldownSeconds ?? 10);
        errorMessage =
            'Your comment was saved but hidden for violating community guidelines.';
        return true;
      }
      final realtimeAlreadyCounted = _pendingCreatedCommentIds.remove(
        created.id,
      );
      final totalBeforeCreate = realtimeAlreadyCounted
          ? (totalCount > 0 ? totalCount - 1 : 0)
          : totalCount;
      final hadLoadedAllComments = comments.length >= totalBeforeCreate;
      if (!realtimeAlreadyCounted) totalCount++;
      newCommentCount = _pendingCreatedCommentIds.length;
      final withoutCreated = comments
          .where((comment) => comment.id != created.id)
          .toList(growable: false);
      if (sort == 'newest') {
        comments = [created, ...withoutCreated];
        if (!hadLoadedAllComments) {
          final loadedCapacity = (currentPage < 1 ? 1 : currentPage) * pageSize;
          if (comments.length > loadedCapacity) {
            comments = comments.take(loadedCapacity).toList(growable: false);
          }
        }
        if (hadLoadedAllComments && visibleCommentCount >= totalBeforeCreate) {
          visibleCommentCount++;
        } else if (visibleCommentCount == 0) {
          visibleCommentCount = 1;
        }
      } else if (hadLoadedAllComments) {
        comments = [...withoutCreated, created];
        if (visibleCommentCount >= totalBeforeCreate) {
          visibleCommentCount++;
        }
      }
      visibleCommentCount = visibleCommentCount
          .clamp(0, comments.length)
          .toInt();
      totalPages = totalCount == 0
          ? 0
          : (totalCount + pageSize - 1) ~/ pageSize;
      if (hadLoadedAllComments) currentPage = totalPages;
      _paginationNeedsSync = _pendingCreatedCommentIds.isNotEmpty;
      _startCommentCooldown(created.cooldownSeconds ?? 10);
      isSubmitting = false;
      errorMessage = null;
      _notify();
      return true;
    } on AppFailure catch (error) {
      if (revision == _revision) {
        final credibilityMessage = credibilityAccessMessage(
          error.code,
          retryAfterSeconds: error.retryAfterSeconds,
        );
        if (credibilityMessage != null) {
          errorMessage = credibilityMessage;
        } else if (error.statusCode == 429) {
          final retryAfter = error.retryAfterSeconds ?? 1;
          _startCommentCooldown(retryAfter);
          errorMessage =
              'You are posting comments too quickly. Please try again in $retryAfter ${retryAfter == 1 ? 'second' : 'seconds'}.';
        } else if (error.statusCode == 409 &&
            error.code == 'DUPLICATE_COMMENT') {
          errorMessage =
              'You already submitted this comment at this location. Please edit it before trying again.';
        } else {
          errorMessage = error.toString();
        }
      }
      return false;
    } catch (error) {
      if (revision == _revision) errorMessage = error.toString();
      return false;
    } finally {
      if (revision == _revision) {
        isSubmitting = false;
        _notify();
        _schedulePendingRealtimeSync();
      }
    }
  }

  Future<bool> delete(MapComment comment) async {
    if (!comment.canDelete || isSubmitting || isRefreshing) return false;
    isSubmitting = true;
    errorMessage = null;
    final revision = _revision;
    _notify();
    try {
      await _repository.delete(comment.id);
      if (revision != _revision) return false;
      if (_processedDeletedCommentIds.add(comment.id)) {
        comments = comments
            .where((item) => item.id != comment.id)
            .toList(growable: false);
        totalCount = totalCount > 0 ? totalCount - 1 : 0;
        totalPages = totalCount == 0
            ? 0
            : (totalCount + pageSize - 1) ~/ pageSize;
        visibleCommentCount = visibleCommentCount
            .clamp(0, comments.length)
            .toInt();
        _paginationNeedsSync =
            currentPage < totalPages ||
            comments.length < totalCount ||
            _pendingCreatedCommentIds.isNotEmpty;
      }
      _notify();
      return true;
    } catch (error) {
      if (revision == _revision) errorMessage = error.toString();
      return false;
    } finally {
      if (revision == _revision) {
        isSubmitting = false;
        _notify();
        _schedulePendingRealtimeSync();
      }
    }
  }

  Future<bool> report(MapComment comment, String reason) async {
    final normalized = reason.trim();
    if (!comment.canReport ||
        normalized.isEmpty ||
        normalized.length > 1000 ||
        isSubmitting ||
        isRefreshing) {
      return false;
    }
    isSubmitting = true;
    errorMessage = null;
    final revision = _revision;
    _notify();
    try {
      await _repository.report(comment.id, normalized);
      return revision == _revision;
    } catch (error) {
      if (revision == _revision) errorMessage = error.toString();
      return false;
    } finally {
      if (revision == _revision) {
        isSubmitting = false;
        _notify();
        _schedulePendingRealtimeSync();
      }
    }
  }

  Future<void> _loadPage(int page, int revision, {required bool append}) async {
    final current = target;
    if (current == null) return;
    try {
      final response = await _repository.list(
        current,
        page: page,
        pageSize: pageSize,
        sort: sort,
      );
      if (revision != _revision || target?.key != current.key || _disposed)
        return;
      comments = _deduplicate(
        append ? [...comments, ...response.items] : response.items,
      );
      totalCount = response.totalCount;
      currentPage = response.page;
      totalPages = response.totalPages;
      visibleCommentCount = append
          ? comments.length
          : comments.length.clamp(0, pageSize).toInt();
      state = CommentLoadState.ready;
      errorMessage = null;
      loadMoreErrorMessage = null;
      _paginationNeedsSync = false;
    } catch (error) {
      if (revision != _revision || _disposed) return;
      if (append) {
        loadMoreErrorMessage = error.toString();
      } else {
        state = CommentLoadState.error;
        errorMessage = error.toString();
      }
    }
    _notify();
    _schedulePendingRealtimeSync();
  }

  void _bindRealtime() {
    final realtime = _realtime;
    if (realtime == null) return;
    realtime.onCommentCreated(_handleCommentCreated);
    realtime.onCommentDeleted(_handleCommentDeleted);
    realtime.onReconnected(() => unawaited(_handleReconnected()));
  }

  Future<void> _watchTarget(CommentTarget watchedTarget) async {
    final realtime = _realtime;
    if (realtime == null || _disposed || !_canUseRealtime()) return;
    try {
      await realtime.joinCommentGroup(watchedTarget.type, watchedTarget.id);
      if (_disposed || target?.key != watchedTarget.key) {
        await realtime.leaveCommentGroup(watchedTarget.type, watchedTarget.id);
        return;
      }
      _watchingTargetKey = watchedTarget.key;
    } catch (_) {
      // REST remains authoritative when realtime is unavailable.
    }
  }

  Future<void> _leaveTarget(CommentTarget previous) async {
    if (_watchingTargetKey != previous.key) return;
    _watchingTargetKey = null;
    try {
      await _realtime?.leaveCommentGroup(previous.type, previous.id);
    } catch (_) {
      // A closed connection has already discarded its server-side groups.
    }
  }

  void _handleCommentCreated(List<Object?>? arguments) {
    final change = _readChange(arguments);
    final current = target;
    if (change == null ||
        current == null ||
        current.key !=
            '${change.targetType.toLowerCase()}:${change.targetId.toLowerCase()}')
      return;
    if (!_rememberEvent('created:${change.eventId}:${change.commentId}') ||
        comments.any((comment) => comment.id == change.commentId)) {
      return;
    }
    totalCount++;
    totalPages = (totalCount + pageSize - 1) ~/ pageSize;
    _pendingCreatedCommentIds.add(change.commentId);
    newCommentCount = _pendingCreatedCommentIds.length;
    _paginationNeedsSync = true;
    _notify();
    _schedulePendingRealtimeSync();
  }

  void _schedulePendingRealtimeSync() {
    if (_disposed ||
        _pendingCreatedCommentIds.isEmpty ||
        isSubmitting ||
        isRefreshing ||
        isLoadingMore ||
        state == CommentLoadState.loading) {
      return;
    }
    unawaited(_refreshAfterRealtimeCreate());
  }

  Future<void> _refreshAfterRealtimeCreate() async {
    await _resyncLoadedPages();
    if (!_disposed && _pendingCreatedCommentIds.isNotEmpty) {
      await _resyncLoadedPages();
    }
  }

  void _handleCommentDeleted(List<Object?>? arguments) {
    final change = _readChange(arguments);
    final current = target;
    if (change == null ||
        current == null ||
        current.key !=
            '${change.targetType.toLowerCase()}:${change.targetId.toLowerCase()}')
      return;
    if (!_rememberEvent('deleted:${change.eventId}:${change.commentId}') ||
        !_processedDeletedCommentIds.add(change.commentId)) {
      return;
    }
    if (_pendingCreatedCommentIds.remove(change.commentId)) {
      newCommentCount = _pendingCreatedCommentIds.length;
    }
    comments = comments
        .where((comment) => comment.id != change.commentId)
        .toList(growable: false);
    totalCount = totalCount > 0 ? totalCount - 1 : 0;
    totalPages = totalCount == 0 ? 0 : (totalCount + pageSize - 1) ~/ pageSize;
    visibleCommentCount = visibleCommentCount.clamp(0, comments.length).toInt();
    _paginationNeedsSync =
        currentPage < totalPages ||
        comments.length < totalCount ||
        _pendingCreatedCommentIds.isNotEmpty;
    _notify();
  }

  Future<void> _handleReconnected() async {
    final current = target;
    if (current == null || _disposed) return;
    _watchingTargetKey = null;
    await _watchTarget(current);
    if (target?.key == current.key &&
        !_disposed &&
        state != CommentLoadState.loading &&
        !isLoadingMore) {
      await _resyncLoadedPages();
    }
  }

  Future<void> _resyncLoadedPages({bool showAllLoaded = false}) {
    final inFlight = _realtimeSync;
    if (inFlight != null) return inFlight;
    final current = target;
    if (current == null) return Future<void>.value();
    if (state == CommentLoadState.loading ||
        (isLoadingMore && !showAllLoaded)) {
      return Future<void>.value();
    }
    final pagesToLoad = currentPage < 1 ? 1 : currentPage;
    final previousVisibleCount = visibleCommentCount;
    final pendingCreatedAtStart = Set<String>.of(_pendingCreatedCommentIds);
    final revision = ++_revision;
    return _realtimeSync = (() async {
      try {
        final merged = <MapComment>[];
        CommentPage? latest;
        for (var page = 1; page <= pagesToLoad; page++) {
          final response = await _repository.list(
            current,
            page: page,
            pageSize: pageSize,
            sort: sort,
          );
          if (_disposed || revision != _revision || target?.key != current.key)
            return;
          latest = response;
          merged.addAll(response.items);
          if (page >= response.totalPages) break;
        }
        if (latest == null || _disposed || revision != _revision) return;
        comments = _deduplicate(merged);
        totalCount = latest.totalCount;
        totalPages = latest.totalPages;
        currentPage = latest.page;
        visibleCommentCount = showAllLoaded
            ? comments.length
            : previousVisibleCount.clamp(0, comments.length).toInt();
        if (visibleCommentCount == 0 && comments.isNotEmpty) {
          visibleCommentCount = comments.length.clamp(0, pageSize).toInt();
        }
        state = CommentLoadState.ready;
        errorMessage = null;
        loadMoreErrorMessage = null;
        _pendingCreatedCommentIds.removeAll(pendingCreatedAtStart);
        newCommentCount = _pendingCreatedCommentIds.length;
        _paginationNeedsSync = _pendingCreatedCommentIds.isNotEmpty;
        _notify();
      } catch (error) {
        if (!_disposed && revision == _revision) {
          if (showAllLoaded) {
            loadMoreErrorMessage = error.toString();
          } else {
            errorMessage = error.toString();
          }
          _notify();
        }
      }
    })().whenComplete(() => _realtimeSync = null);
  }

  static List<MapComment> _deduplicate(List<MapComment> values) {
    final ids = <String>{};
    return values
        .where((comment) => ids.add(comment.id))
        .toList(growable: false);
  }

  CommentRealtimeChange? _readChange(List<Object?>? arguments) {
    if (arguments == null || arguments.isEmpty || arguments.first is! Map)
      return null;
    final change = CommentRealtimeChange.fromJson(
      Map<String, dynamic>.from(arguments.first! as Map),
    );
    if (change.eventId.isEmpty ||
        change.targetType.isEmpty ||
        change.targetId.isEmpty ||
        change.commentId.isEmpty) {
      return null;
    }
    return change;
  }

  bool _rememberEvent(String key) {
    if (!_seenRealtimeEvents.add(key)) return false;
    if (_seenRealtimeEvents.length > 200)
      _seenRealtimeEvents.remove(_seenRealtimeEvents.first);
    return true;
  }

  static bool _alwaysAllowRealtime() => true;

  void _startCommentCooldown(int seconds) {
    final nextUntil = DateTime.now().add(
      Duration(seconds: seconds < 1 ? 1 : seconds),
    );
    final currentUntil = _commentCooldownUntil;
    if (currentUntil == null || nextUntil.isAfter(currentUntil)) {
      _commentCooldownUntil = nextUntil;
    }
    _commentCooldownTimer ??= Timer.periodic(
      const Duration(milliseconds: 250),
      (_) {
        if (_disposed) return;
        if (commentCooldownSeconds <= 0) {
          _clearCommentCooldown();
        }
        _notify();
      },
    );
  }

  void _clearCommentCooldown() {
    _commentCooldownTimer?.cancel();
    _commentCooldownTimer = null;
    _commentCooldownUntil = null;
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    final current = target;
    if (current != null) unawaited(_leaveTarget(current));
    _disposed = true;
    _clearCommentCooldown();
    super.dispose();
  }
}
