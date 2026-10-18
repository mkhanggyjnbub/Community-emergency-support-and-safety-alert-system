import 'package:community_emergency_sos/models/checkpoint_model.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('accepts only finite coordinates inside geographic bounds', () {
    CheckpointModel checkpoint(double latitude, double longitude) {
      return CheckpointModel(
        id: 'checkpoint',
        name: 'Checkpoint',
        latitude: latitude,
        longitude: longitude,
        riskLevel: 'low',
        status: 'approved',
        createdAt: DateTime.utc(2026, 10, 15),
      );
    }

    expect(checkpoint(10.77, 106.70).hasValidCoordinates, isTrue);
    expect(checkpoint(double.nan, 106.70).hasValidCoordinates, isFalse);
    expect(checkpoint(91, 106.70).hasValidCoordinates, isFalse);
    expect(checkpoint(10.77, 181).hasValidCoordinates, isFalse);
  });
}
