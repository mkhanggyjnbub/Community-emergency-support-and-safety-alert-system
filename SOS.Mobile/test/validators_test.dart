import 'package:community_emergency_sos/utils/validators.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('UT054-01 isRequired accepts a trimmed non-empty value', () {
    expect(Validators.isRequired(' a '), isTrue);
  });

  test('UT054-02 isRequired rejects a whitespace-only value', () {
    expect(Validators.isRequired(' \t '), isFalse);
  });

  test('UT054-03 isRequired rejects null', () {
    expect(Validators.isRequired(null), isFalse);
  });
}
