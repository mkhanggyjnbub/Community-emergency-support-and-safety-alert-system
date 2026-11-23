import 'package:community_emergency_sos/models/sos_close_reason.dart';
import 'package:community_emergency_sos/presentation/components/sos_close_dialog.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('SOS close dialog returns a predefined reason', (tester) async {
    SosCloseReason? result;
    await tester.pumpWidget(
      MaterialApp(
        home: Builder(
          builder: (context) => TextButton(
            onPressed: () async {
              result = await showSosCloseReasonDialog(context);
            },
            child: const Text('Stop'),
          ),
        ),
      ),
    );

    await tester.tap(find.text('Stop'));
    await tester.pumpAndSettle();
    expect(find.text('Bạn có chắc muốn hủy SOS?'), findsOneWidget);

    await tester.tap(find.text('Tôi vô tình kích hoạt SOS'));
    await tester.tap(find.text('Xác nhận hủy'));
    await tester.pumpAndSettle();

    expect(result?.code, 'accidental');
    expect(result?.detail, isNull);
  });

  testWidgets('Other reason requires and returns detail', (tester) async {
    SosCloseReason? result;
    await tester.pumpWidget(
      MaterialApp(
        home: Builder(
          builder: (context) => TextButton(
            onPressed: () async {
              result = await showSosCloseReasonDialog(context);
            },
            child: const Text('Stop'),
          ),
        ),
      ),
    );

    await tester.tap(find.text('Stop'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Lý do khác'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Xác nhận hủy'));
    await tester.pump();
    expect(find.text('Vui lòng nhập lý do.'), findsOneWidget);

    await tester.enterText(
      find.byKey(const ValueKey('sos-close-reason-detail')),
      'Đã có người thân đến hỗ trợ',
    );
    await tester.tap(find.text('Xác nhận hủy'));
    await tester.pumpAndSettle();

    expect(tester.takeException(), isNull);
    expect(result?.code, 'other');
    expect(result?.detail, 'Đã có người thân đến hỗ trợ');
  });
}
