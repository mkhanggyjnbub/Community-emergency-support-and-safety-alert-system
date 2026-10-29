import 'dart:async';

import 'package:community_emergency_sos/data/repositories/supporter_performance_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/supporter_performance_model.dart';
import 'package:community_emergency_sos/providers/supporter_performance_provider.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('loads and preserves Support Point pagination metadata', () async {
    final repository = _FakeSupporterPerformanceRepository();
    final provider = SupporterPerformanceProvider(repository);

    await provider.loadHistory(pageNumber: 2);

    expect(repository.requestedPage, 2);
    expect(provider.historyPageNumber, 2);
    expect(provider.historyTotalPages, 3);
    expect(provider.historyTotalItems, 21);
    expect(provider.history.single.reason, 'Page 2');
  });

  test('ignores an older history response', () async {
    final repository = _DeferredSupporterPerformanceRepository();
    final provider = SupporterPerformanceProvider(repository);

    final first = provider.loadHistory(pageNumber: 1);
    final second = provider.loadHistory(pageNumber: 2);
    repository.completePage(2);
    await second;
    repository.completePage(1);
    await first;

    expect(provider.historyPageNumber, 2);
    expect(provider.history.single.reason, 'Page 2');
  });

  test('does not notify after disposal', () async {
    final repository = _DeferredSupporterPerformanceRepository();
    final provider = SupporterPerformanceProvider(repository);
    final request = provider.loadHistory();

    provider.dispose();
    repository.completePage(1);

    await request;
  });

  test('exposes a friendly repository failure', () async {
    final provider = SupporterPerformanceProvider(
      _FailingSupporterPerformanceRepository(),
    );

    await provider.loadHistory();

    expect(provider.historyErrorMessage, 'Unable to connect to the server.');
  });
}

class _FakeSupporterPerformanceRepository
    implements SupporterPerformanceRepository {
  int requestedPage = 0;

  @override
  Future<SupportPointHistoryPageModel> getHistory({
    int pageNumber = 1,
    int pageSize = 10,
  }) async {
    requestedPage = pageNumber;
    return SupportPointHistoryPageModel(
      items: [
        SupportPointHistoryModel(
          id: 'history-$pageNumber',
          pointDelta: 1,
          balanceAfter: 40,
          reason: 'Page $pageNumber',
          createdAt: DateTime(2026),
        ),
      ],
      pageNumber: pageNumber,
      totalPages: 3,
      totalItems: 21,
    );
  }

  @override
  Future<SupporterPerformanceModel> getPerformance() {
    throw UnimplementedError();
  }

  @override
  Future<void> requestRestore(String historyId, String content) {
    throw UnimplementedError();
  }
}

class _DeferredSupporterPerformanceRepository
    implements SupporterPerformanceRepository {
  final Map<int, Completer<SupportPointHistoryPageModel>> _requests = {};

  void completePage(int pageNumber) {
    _requests[pageNumber]!.complete(_page(pageNumber));
  }

  @override
  Future<SupportPointHistoryPageModel> getHistory({
    int pageNumber = 1,
    int pageSize = 10,
  }) {
    return (_requests[pageNumber] ??= Completer<SupportPointHistoryPageModel>())
        .future;
  }

  @override
  Future<SupporterPerformanceModel> getPerformance() =>
      throw UnimplementedError();

  @override
  Future<void> requestRestore(String historyId, String content) =>
      throw UnimplementedError();
}

class _FailingSupporterPerformanceRepository
    implements SupporterPerformanceRepository {
  @override
  Future<SupportPointHistoryPageModel> getHistory({
    int pageNumber = 1,
    int pageSize = 10,
  }) => throw const AppFailure(
    FailureKind.network,
    'Unable to connect to the server.',
  );

  @override
  Future<SupporterPerformanceModel> getPerformance() =>
      throw UnimplementedError();

  @override
  Future<void> requestRestore(String historyId, String content) =>
      throw UnimplementedError();
}

SupportPointHistoryPageModel _page(int pageNumber) =>
    SupportPointHistoryPageModel(
      items: [
        SupportPointHistoryModel(
          id: 'history-$pageNumber',
          pointDelta: 1,
          balanceAfter: 40,
          reason: 'Page $pageNumber',
          createdAt: DateTime(2026),
        ),
      ],
      pageNumber: pageNumber,
      totalPages: 3,
      totalItems: 21,
    );
