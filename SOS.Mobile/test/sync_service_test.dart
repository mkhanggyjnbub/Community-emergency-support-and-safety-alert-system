import 'dart:async';

import 'package:community_emergency_sos/services/sync_service.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('UT060-01 synchronize runs one eligible operation', () async {
    var calls = 0;
    final service = SyncService()
      ..start(
        operation: () async => calls++,
        shouldSynchronize: () => true,
      );

    await service.synchronize();
    await service.synchronize();

    expect(calls, 2);
    service.dispose();
  });

  test('UT060-02 synchronize coalesces concurrent calls', () async {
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

    expect(identical(first, second), isTrue);
    expect(calls, 1);
    operation.complete();
    await first;
    service.dispose();
  });

  test('UT060-03 synchronize skips when predicate is false', () async {
    var calls = 0;
    final service = SyncService()
      ..start(
        operation: () async => calls++,
        shouldSynchronize: () => false,
      );

    await service.synchronize();

    expect(calls, 0);
    service.dispose();
  });

  test('UT060-04 synchronize skips after dispose', () async {
    var calls = 0;
    final service = SyncService()
      ..start(
        operation: () async => calls++,
        shouldSynchronize: () => true,
      )
      ..dispose();

    await service.synchronize();

    expect(calls, 0);
  });

  test('UT061-01 scheduleRetry invokes synchronize after its delay', () async {
    var calls = 0;
    final service = SyncService()
      ..start(
        operation: () async => calls++,
        shouldSynchronize: () => true,
      );

    service.scheduleRetry(delay: Duration.zero);
    await Future<void>.delayed(Duration.zero);

    expect(calls, 1);
    service.dispose();
  });

  test('UT061-02 scheduleRetry skips when synchronization is disabled', () async {
    var calls = 0;
    final service = SyncService()
      ..start(
        operation: () async => calls++,
        shouldSynchronize: () => false,
      );

    service.scheduleRetry(delay: Duration.zero);
    await Future<void>.delayed(Duration.zero);

    expect(calls, 0);
    service.dispose();
  });

  test('UT061-03 scheduleRetry replaces the previously scheduled timer', () async {
    var calls = 0;
    final service = SyncService()
      ..start(
        operation: () async => calls++,
        shouldSynchronize: () => true,
      );

    service.scheduleRetry(delay: const Duration(hours: 1));
    service.scheduleRetry(delay: Duration.zero);
    await Future<void>.delayed(Duration.zero);

    expect(calls, 1);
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
