import 'dart:async';

import 'package:community_emergency_sos/services/sync_service.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('coalesces concurrent synchronization requests', () async {
    final operation = Completer<void>();
    var calls = 0;
    final service = SyncService()
      ..start(
        operation: () {
          calls++;
          return operation.future;
        },
        shouldSynchronize: () => true,
      );

    final first = service.synchronize();
    final second = service.synchronize();
    expect(calls, 1);

    operation.complete();
    await Future.wait([first, second]);
    service.dispose();
  });

  test('reconnect triggers synchronization when work is pending', () async {
    final connectivity = StreamController<bool>();
    var pending = true;
    var calls = 0;
    final service = SyncService(connectivityChanges: connectivity.stream)
      ..start(
        operation: () async {
          calls++;
          pending = false;
        },
        shouldSynchronize: () => pending,
      );

    connectivity.add(true);
    await Future<void>.delayed(Duration.zero);
    expect(calls, 1);

    await connectivity.close();
    service.dispose();
  });
}
