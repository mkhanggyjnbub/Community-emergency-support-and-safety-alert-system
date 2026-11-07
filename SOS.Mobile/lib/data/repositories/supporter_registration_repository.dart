import '../../models/supporter_registration.dart';
import '../../models/app_failure.dart';
import '../remote/supporter_registration_api.dart';

abstract interface class SupporterRegistrationRepository {
  Future<SupporterRegistrationState> state();
  Future<void> create(String reason);
}

class RemoteSupporterRegistrationRepository
    implements SupporterRegistrationRepository {
  const RemoteSupporterRegistrationRepository(this.api);
  final SupporterRegistrationApi api;
  Map<String, dynamic> _data(Object? value) {
    if (value is Map<String, dynamic> &&
        value['success'] == true &&
        value['data'] is Map<String, dynamic>) {
      return value['data'] as Map<String, dynamic>;
    }
    throw const AppFailure(
      FailureKind.server,
      'Could not load your Supporter application. Please retry.',
    );
  }

  @override
  Future<SupporterRegistrationState> state() async =>
      SupporterRegistrationState.fromJson(_data(await api.state()));
  @override
  Future<void> create(String reason) async {
    _data(await api.create(reason));
  }
}
