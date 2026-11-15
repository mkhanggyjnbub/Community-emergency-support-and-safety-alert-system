import '../../models/support_assignment.dart';
import '../remote/support_assignment_api.dart';
import 'remote_failure.dart';

abstract interface class SupportAssignmentRepository {
  Future<List<SupportAssignment>> pending();
  Future<void> respond(String id, bool accept);
}

class RemoteSupportAssignmentRepository implements SupportAssignmentRepository {
  const RemoteSupportAssignmentRepository(this.api);
  final SupportAssignmentApi api;
  Object? _data(Object? response) {
    if (response is Map && response['success'] == true) return response['data'];
    throw const FormatException('Could not load support requests.');
  }

  @override
  Future<List<SupportAssignment>> pending() => guardRemoteRequest(() async {
    final data = _data(await api.pending());
    if (data is! List) {
      throw const FormatException('Invalid support request list.');
    }
    return data
        .map(
          (item) => SupportAssignment.fromJson(
            Map<String, dynamic>.from(item as Map),
          ),
        )
        .toList(growable: false);
  });
  @override
  Future<void> respond(String id, bool accept) => guardRemoteRequest(() async {
    _data(await api.respond(id, accept));
  });
}
