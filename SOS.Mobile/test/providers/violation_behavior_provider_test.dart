import 'package:community_emergency_sos/data/repositories/violation_behavior_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/violation_behavior_model.dart';
import 'package:community_emergency_sos/providers/violation_behavior_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import '../unit_case_titles.dart';

const reportTitles = {
  "loads active behaviors and normalizes filters": "[UT504-02] ReadAndFilterActiveViolationBehaviors_LoadsActiveBehaviorsAndNormalizesFilters_LoadsActiveBehaviorsAndNormalizesFilters",
  "exposes repository failure": "[UT504-01] ReadAndFilterActiveViolationBehaviors_RepositoryFailure_ExposesRepositoryFailure"
};


void main() {
  test(reportCaseTitle('loads active behaviors and normalizes filters', reportTitles), () async {
    final repository = _FakeRepository(
      result: ViolationBehaviorListModel(
        totalItems: 2,
        items: [_behavior(isActive: true), _behavior(isActive: false)],
      ),
    );
    final provider = ViolationBehaviorProvider(repository);

    await provider.load(
      search: '  report  ',
      severity: ' HIGH ',
      audience: ' CUSTOMER ',
    );

    expect(provider.status, ViolationBehaviorStatus.ready);
    expect(provider.items, hasLength(1));
    expect(repository.search, 'report');
    expect(repository.severity, 'high');
    expect(repository.audience, 'customer');
  });

  test(reportCaseTitle('exposes repository failure', reportTitles), () async {
    final provider = ViolationBehaviorProvider(
      _FakeRepository(
        failure: const AppFailure(
          FailureKind.network,
          'Unable to connect to the server. Please try again.',
        ),
      ),
    );

    await provider.load();

    expect(provider.status, ViolationBehaviorStatus.error);
    expect(provider.items, isEmpty);
    expect(
      provider.errorMessage,
      'Unable to connect to the server. Please try again.',
    );
  });
}

ViolationBehaviorModel _behavior({required bool isActive}) =>
    ViolationBehaviorModel(
      behaviorId: isActive ? 'active-id' : 'inactive-id',
      behaviorCode: 'FALSE_SOS_REPORT',
      behaviorName: 'Báo cáo SOS giả',
      description: 'Cố ý tạo yêu cầu SOS không có thật.',
      severity: 'high',
      isActive: isActive,
    );

class _FakeRepository implements ViolationBehaviorRepository {
  _FakeRepository({this.result, this.failure});

  final ViolationBehaviorListModel? result;
  final AppFailure? failure;
  String? search;
  String? severity;
  String? audience;

  @override
  Future<ViolationBehaviorListModel> list({
    String? search,
    String? severity,
    String? audience,
  }) async {
    this.search = search;
    this.severity = severity;
    this.audience = audience;
    if (failure != null) throw failure!;
    return result ?? const ViolationBehaviorListModel(totalItems: 0, items: []);
  }
}
