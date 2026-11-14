import '../../models/rescue_model.dart';
import '../remote/rescue_api.dart';
import 'remote_failure.dart';

abstract interface class RescueRepository {
  Future<List<RescueModel>> getRescues();
  Future<RescueAcceptance> accept(String sosRequestId);
  Future<RescueDetail> getDetail(String rescueRequestId);
  Future<RescueCancellation> cancel(String rescueRequestId, String reason);
  Future<AdditionalRescueRequestResult> createAdditionalRequest(
    String rescueRequestId,
    String reason,
    int requestedSupporterCount,
  );
  Future<RescueHistoryPage> getHistory({
    required int page,
    required int pageSize,
  });
  Future<RescueCompletionSubmission> submitCompletion(
    String rescueRequestId,
    String imagePath,
  );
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
  Future<RescueDetail> getDetail(String rescueRequestId) =>
      guardRemoteRequest(() => _api.getDetail(rescueRequestId));

  @override
  Future<RescueCancellation> cancel(String rescueRequestId, String reason) =>
      guardRemoteRequest(() => _api.cancel(rescueRequestId, reason));

  @override
  Future<AdditionalRescueRequestResult> createAdditionalRequest(
    String rescueRequestId,
    String reason,
    int requestedSupporterCount,
  ) => guardRemoteRequest(
    () => _api.createAdditionalRequest(
      rescueRequestId,
      reason,
      requestedSupporterCount,
    ),
  );

  @override
  Future<RescueHistoryPage> getHistory({
    required int page,
    required int pageSize,
  }) =>
      guardRemoteRequest(() => _api.getHistory(page: page, pageSize: pageSize));

  @override
  Future<RescueCompletionSubmission> submitCompletion(
    String rescueRequestId,
    String imagePath,
  ) => guardRemoteRequest(
    () => _api.submitCompletion(rescueRequestId, imagePath),
  );
}
