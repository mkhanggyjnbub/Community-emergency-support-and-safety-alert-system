import 'dart:async';

import 'package:community_emergency_sos/services/sync_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "UT060-01 synchronize runs one eligible operation": "[UT513-01] SyncService_SynchronizeRunsOneEligibleOperation_SynchronizeRunsOneEligibleOperation",
  "UT060-02 synchronize coalesces concurrent calls": "[UT513-02] SyncService_SynchronizeCoalescesConcurrentCalls_SynchronizeCoalescesConcurrentCalls",
  "UT060-03 synchronize skips when predicate is false": "[UT513-03] SyncService_SynchronizeSkipsWhenPredicateIsFalse_SynchronizeSkipsWhenPredicateIsFalse",
  "UT060-04 synchronize skips after dispose": "[UT513-04] SyncService_SynchronizeSkipsAfterDispose_SynchronizeSkipsAfterDispose",
  "UT061-01 scheduleRetry invokes synchronize after its delay": "[UT513-05] SyncService_ScheduleRetryInvokesSynchronizeAfterItsDelay_ScheduleRetryInvokesSynchronizeAfterItsDelay",
  "UT061-02 scheduleRetry skips when synchronization is disabled": "[UT513-06] SyncService_ScheduleRetrySkipsWhenSynchronizationIsDisabled_ScheduleRetrySkipsWhenSynchronizationIsDisabled",
  "UT061-03 scheduleRetry replaces the previously scheduled timer": "[UT513-07] SyncService_ScheduleRetryReplacesThePreviouslyScheduledTimer_ScheduleRetryReplacesThePreviouslyScheduledTimer",
  "reconnect triggers synchronization when work is pending": "[UT513-08] SyncService_ReconnectTriggersSynchronizationWhenWorkIsPending_ReconnectTriggersSynchronizationWhenWorkIsPending"
};


void main() {
  test(reportCaseTitle('UT060-01 synchronize runs one eligible operation', reportTitles), () async {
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

  test(reportCaseTitle('UT060-02 synchronize coalesces concurrent calls', reportTitles), () async {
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

  test(reportCaseTitle('UT060-03 synchronize skips when predicate is false', reportTitles), () async {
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

  test(reportCaseTitle('UT060-04 synchronize skips after dispose', reportTitles), () async {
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

  test(reportCaseTitle('UT061-01 scheduleRetry invokes synchronize after its delay', reportTitles), () async {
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

  test(reportCaseTitle('UT061-02 scheduleRetry skips when synchronization is disabled', reportTitles), () async {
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

  test(reportCaseTitle('UT061-03 scheduleRetry replaces the previously scheduled timer', reportTitles), () async {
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

  test(reportCaseTitle('reconnect triggers synchronization when work is pending', reportTitles), () async {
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
