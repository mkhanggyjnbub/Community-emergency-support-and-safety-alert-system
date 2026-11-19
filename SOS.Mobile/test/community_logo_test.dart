import 'package:community_emergency_sos/presentation/components/community_logo.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('brand asset loads without tint or cropping at supported sizes', (
    tester,
  ) async {
    for (final size in <double>[24, 32, 36, 48, 56, 64, 76]) {
      await tester.pumpWidget(
        MaterialApp(
          home: Center(child: CommunityLogo(size: size)),
        ),
      );
      await tester.pumpAndSettle();
      final image = tester.widget<Image>(find.byType(Image));
      expect(image.fit, BoxFit.contain);
      expect(image.color, isNull);
      expect(image.semanticLabel, 'Community SOS');
      expect(tester.getSize(find.byType(Image)), Size.square(size));
      expect(tester.takeException(), isNull);
    }
  });
}
