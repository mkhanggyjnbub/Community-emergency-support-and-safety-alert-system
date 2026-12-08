import 'package:community_emergency_sos/utils/uuid_v7.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "UT057-01 generate returns an RFC 9562 UUIDv7 value": "[UT520-01] UuidV7_AnRFC9562UUIDv7Value_ReturnsAnRFC9562UUIDv7Value",
  "UT057-02 generate preserves the timestamp prefix in the same ms": "[UT520-02] UuidV7_TheTimestampPrefixInTheSameMs_PreservesTheTimestampPrefixInTheSameMs"
};


void main() {
  test(reportCaseTitle('UT057-01 generate returns an RFC 9562 UUIDv7 value', reportTitles), () {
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

  test(reportCaseTitle('UT057-02 generate preserves the timestamp prefix in the same ms', reportTitles), () {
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
