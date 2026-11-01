import 'package:community_emergency_sos/utils/uuid_v7.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('UT057-01 generate returns an RFC 9562 UUIDv7 value', () {
    final value = UuidV7.generate(
      DateTime.fromMillisecondsSinceEpoch(1750000000000, isUtc: true),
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

  test('UT057-02 generate preserves the timestamp prefix in the same ms', () {
    final now = DateTime.fromMillisecondsSinceEpoch(
      1750000000000,
      isUtc: true,
    );

    final first = UuidV7.generate(now);
    final second = UuidV7.generate(now);

    expect(first.substring(0, 13), second.substring(0, 13));
    expect(first[14], '7');
    expect(second[14], '7');
  });
}
