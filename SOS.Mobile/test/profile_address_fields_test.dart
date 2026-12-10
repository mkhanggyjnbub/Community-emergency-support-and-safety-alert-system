import 'package:community_emergency_sos/models/province_address_option.dart';
import 'package:community_emergency_sos/presentation/components/profile_address_fields.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "search matching handles Vietnamese accents without arbitrary ambiguous matches": "[UT422-01] ProfileAddressFields_SearchMatchingHandlesVietnameseAccentsWithoutArbitraryAmbiguousMatches_SearchMatchingHandlesVietnameseAccentsWithoutArbitraryAmbiguousMatches"
};


const options = [
  ProvinceAddressOption('Vĩnh Long', ['Trà Ôn', 'Long Hồ']),
  ProvinceAddressOption('Hà Nội', ['Hoàn Kiếm']),
];

void main() {
  final province = find.byKey(const ValueKey('address-province'));
  final ward = find.byKey(const ValueKey('address-ward'));
  Future<void> mount(
    WidgetTester tester,
    GlobalKey<FormState> form,
    ValueChanged<String?> changed, {
    String initial = '',
    bool fail = false,
  }) async {
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: SingleChildScrollView(
            child: Form(
              key: form,
              child: SizedBox(
                width: 320,
                child: ProfileAddressFields(
                  initialAddress: initial,
                  onChanged: changed,
                  loadOptions: () async {
                    if (fail) throw Exception('Offline');
                    return options;
                  },
                ),
              ),
            ),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();
  }

  testWidgets(
    reportCaseTitle('province first, exact typed match serializes without selecting a suggestion', reportTitles),
    (tester) async {
      final form = GlobalKey<FormState>();
      String? result;
      await mount(tester, form, (value) => result = value);
      expect(tester.widget<TextFormField>(ward).enabled, isFalse);
      await tester.enterText(province, 'vinh');
      await tester.pump();
      expect(form.currentState!.validate(), isFalse);
      await tester.enterText(province, 'vinh long');
      await tester.pumpAndSettle();
      expect(tester.widget<TextFormField>(ward).enabled, isTrue);
      await tester.enterText(ward, 'tra on');
      await tester.pump();
      expect(form.currentState!.validate(), isTrue);
      expect(result, 'Vĩnh Long - Trà Ôn');
      expect(tester.takeException(), isNull);
    },
  );

  testWidgets(reportCaseTitle('changing province clears ward and blocks cross-province text', reportTitles), (
    tester,
  ) async {
    final form = GlobalKey<FormState>();
    await mount(tester, form, (_) {}, initial: 'Vĩnh Long - Trà Ôn');
    await tester.enterText(province, 'Hà Nội');
    await tester.pumpAndSettle();
    expect(tester.widget<TextFormField>(ward).controller!.text, isEmpty);
    await tester.enterText(ward, 'Trà Ôn');
    await tester.pump();
    expect(form.currentState!.validate(), isFalse);
  });

  testWidgets(reportCaseTitle('legacy address and failed load do not emit an implicit clear', reportTitles), (
    tester,
  ) async {
    final form = GlobalKey<FormState>();
    var changes = 0;
    await mount(
      tester,
      form,
      (_) => changes++,
      initial: 'Old street',
      fail: true,
    );
    expect(form.currentState!.validate(), isFalse);
    expect(changes, 0);
    expect(find.text('Retry address options'), findsOneWidget);
  });

  testWidgets(reportCaseTitle('address is required and no clear address button is shown', reportTitles), (
    tester,
  ) async {
    final form = GlobalKey<FormState>();
    String? result = 'not changed';
    await mount(
      tester,
      form,
      (value) => result = value,
      initial: 'Vĩnh Long - Trà Ôn',
    );
    expect(result, 'Vĩnh Long - Trà Ôn');
    expect(find.text('Clear address'), findsNothing);
    await tester.enterText(province, '');
    await tester.pump();
    expect(result, '');
    expect(form.currentState!.validate(), isFalse);
  });

  test(
    reportCaseTitle('search matching handles Vietnamese accents without arbitrary ambiguous matches', reportTitles),
    () {
      expect(matchAddressOption(['Trà Ôn'], 'tra on'), 'Trà Ôn');
      expect(matchAddressOption(['Hòa', 'Hóa'], 'hoa'), isNull);
      expect(matchAddressOption(['Hòa', 'Hóa'], 'HÒA'), 'Hòa');
    },
  );
}
