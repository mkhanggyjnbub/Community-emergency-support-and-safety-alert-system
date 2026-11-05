import '../../models/rescue_model.dart';
import '../remote/rescue_api.dart';
import 'remote_failure.dart';

abstract interface class RescueRepository {
  Future<List<RescueModel>> getRescues();
  Future<RescueAcceptance> accept(String sosRequestId);
  Future<RescueHistoryPage> getHistory({
    required int page,
    required int pageSize,
  });
}

class RemoteRescueRepository implements RescueRepository {
  const RemoteRescueRepository(this._api);

  final RescueApi _api;

  @override
  Future<List<RescueModel>> getRescues() => guardRemoteRequest(_api.getAll);

  @override
  Future<RescueAcceptance> accept(String sosRequestId) =>
      guardRemoteRequest(() => _api.accept(sosRequestId));

  @override
  Future<RescueHistoryPage> getHistory({
    required int page,
    required int pageSize,
  }) =>
      guardRemoteRequest(() => _api.getHistory(page: page, pageSize: pageSize));
}
