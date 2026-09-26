import '../../models/rescue_model.dart';

abstract interface class RescueRepository {
  Future<List<RescueModel>> getRescues();
}
