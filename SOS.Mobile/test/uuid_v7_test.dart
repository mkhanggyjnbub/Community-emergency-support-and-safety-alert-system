import 'package:community_emergency_sos/utils/uuid_v7.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('generates an RFC 9562 UUID version 7 with RFC variant', () {
    final value = UuidV7.generate(
      DateTime.fromMillisecondsSinceEpoch(1_750_000_000_000, isUtc: true),
    );

    expect(
      value,
      matches(
        RegExp(
          r'^[0-9a-f]{8}-[0-9a-f]{4}-7[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$',
        ),
      ),
    );
  });
}
