import 'dart:async';

import 'package:community_emergency_sos/data/repositories/connectivity_repository.dart';
import 'package:community_emergency_sos/providers/connectivity_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "reads initial connectivity and follows repository changes": "[UT433-01] ConnectivityProvider_ReadsInitialConnectivityAndFollowsRepositoryChanges_ReadsInitialConnectivityAndFollowsRepositoryChanges"
};


void main() {
  test(reportCaseTitle('reads initial connectivity and follows repository changes', reportTitles), () async {
    final repository = _FakeConnectivityRepository(initiallyOnline: false);
    final provider = ConnectivityProvider(repository);
    addTearDown(() async {
      provider.dispose();
      await repository.dispose();
    });

    await provider.initialize();
    expect(provider.isOnline, isFalse);

    repository.emit(true);
    await Future<void>.delayed(Duration.zero);
    expect(provider.isOnline, isTrue);
  });
}

class _FakeConnectivityRepository implements ConnectivityRepository {
  _FakeConnectivityRepository({required this.initiallyOnline});

  final bool initiallyOnline;
  final StreamController<bool> _controller = StreamController.broadcast();

  @override
  Future<bool> checkIsOnline() async => initiallyOnline;

  @override
  Stream<bool> get statusChanges => _controller.stream;

  void emit(bool value) => _controller.add(value);

  Future<void> dispose() => _controller.close();
}
