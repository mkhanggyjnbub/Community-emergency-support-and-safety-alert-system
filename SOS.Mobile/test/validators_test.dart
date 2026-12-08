import 'package:community_emergency_sos/utils/validators.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "UT054-01 isRequired accepts a trimmed non-empty value": "[UT054-01] IsRequired_ATrimmedNonEmptyValue_AcceptsATrimmedNonEmptyValue",
  "UT054-02 isRequired rejects a whitespace-only value": "[UT054-02] IsRequired_AWhitespaceOnlyValue_RejectsAWhitespaceOnlyValue",
  "UT054-03 isRequired rejects null": "[UT054-03] IsRequired_Null_RejectsNull"
};


void main() {
  test(reportCaseTitle('UT054-01 isRequired accepts a trimmed non-empty value', reportTitles), () {
    expect(Validators.isRequired(' a '), isTrue);
  });

  test(reportCaseTitle('UT054-02 isRequired rejects a whitespace-only value', reportTitles), () {
    expect(Validators.isRequired(' \t '), isFalse);
  });

  test(reportCaseTitle('UT054-03 isRequired rejects null', reportTitles), () {
    expect(Validators.isRequired(null), isFalse);
  });
}
