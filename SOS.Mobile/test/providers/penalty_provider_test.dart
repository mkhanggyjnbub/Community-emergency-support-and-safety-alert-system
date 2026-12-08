import 'package:community_emergency_sos/data/repositories/penalty_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/penalty_model.dart';
import 'package:community_emergency_sos/providers/penalty_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import '../unit_case_titles.dart';

const reportTitles = {
  "loads active penalties and normalizes search": "[UT472-02] ReadAndFilterActivePenalties_LoadsActivePenaltiesAndNormalizesSearch_LoadsActivePenaltiesAndNormalizesSearch",
  "exposes repository failure": "[UT472-01] ReadAndFilterActivePenalties_RepositoryFailure_ExposesRepositoryFailure"
};


void main() {
  test(reportCaseTitle('loads active penalties and normalizes search', reportTitles), () async {
    final repository = _FakeRepository(
      result: PenaltyListModel(
        totalItems: 2,
        items: [_penalty(isActive: true), _penalty(isActive: false)],
      ),
    );
    final provider = PenaltyProvider(repository);

    await provider.load(search: '  false  ', audience: ' CUSTOMER ');

    expect(provider.status, PenaltyStatus.ready);
    expect(provider.items, hasLength(1));
    expect(repository.search, 'false');
    expect(repository.audience, 'customer');
  });

  test(reportCaseTitle('exposes repository failure', reportTitles), () async {
    final provider = PenaltyProvider(
      _FakeRepository(
        failure: const AppFailure(FailureKind.network, 'Không thể kết nối.'),
      ),
    );

    await provider.load();

    expect(provider.status, PenaltyStatus.error);
    expect(provider.errorMessage, 'Không thể kết nối.');
  });
}

PenaltyModel _penalty({required bool isActive}) => PenaltyModel(
  penaltyId: isActive ? 'active-id' : 'inactive-id',
  behaviorId: 'behavior-1',
  behaviorCode: 'FALSE_SOS',
  behaviorName: 'Báo SOS giả',
  penaltyName: 'Hình phạt báo SOS giả',
  credibilityDeduction: 50,
  supportPointDeduction: 0,
  suspensionMinutes: 10080,
  isActive: isActive,
);

class _FakeRepository implements PenaltyRepository {
  _FakeRepository({this.result, this.failure});

  final PenaltyListModel? result;
  final AppFailure? failure;
  String? search;
  String? audience;

  @override
  Future<PenaltyListModel> list({
    String? search,
    String? behaviorId,
    String? audience,
  }) async {
    this.search = search;
    this.audience = audience;
    if (failure != null) throw failure!;
    return result ?? const PenaltyListModel(totalItems: 0, items: []);
  }
}
