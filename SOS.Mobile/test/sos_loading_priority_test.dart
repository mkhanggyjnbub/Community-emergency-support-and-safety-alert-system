import 'dart:async';
import 'package:flutter_test/flutter_test.dart';
import 'package:geolocator/geolocator.dart';
import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "SOS takes priority before waiting for local configuration and releases it on failure": "[UT494-01] PrioritizeSOSStartAndReleaseOnFailure_SOSTakesPriorityBeforeWaitingForLocalConfigurationAndReleasesItOnFailure_SOSTakesPriorityBeforeWaitingForLocalConfigurationAndReleasesItOnFailure"
};


void main() {
  test(
    reportCaseTitle('SOS takes priority before waiting for local configuration and releases it on failure', reportTitles),
    () async {
      final repository = HeldSosRepository();
      final priority = <bool>[];
      final provider = SosProvider(
        repository,
        NoLocation(),
        null,
        null,
        null,
        null,
        priority.add,
      );
      addTearDown(provider.dispose);
      final pending = provider.startTrigger();
      expect(priority, [true]);
      expect(provider.isCritical, true);
      expect(provider.triggerState, SosTriggerState.countingDown);
      expect(provider.syncState, SosSyncState.idle);
      repository.profile.complete(null);
      await pending;
      expect(provider.triggerState, SosTriggerState.error);
      expect(provider.syncState, isNot(SosSyncState.success));
      expect(provider.isCritical, false);
      expect(priority.last, false);
    },
  );
}

class HeldSosRepository implements SosRepository {
  final profile = Completer<UserModel?>();
  @override
  Future<UserModel?> getCurrentUser() => profile.future;
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class NoLocation extends LocationService {
  @override
  Future<Position?> getLastKnownPositionOrNull() async => null;
}
