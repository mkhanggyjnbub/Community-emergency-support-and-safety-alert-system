import 'package:material_ui/material_ui.dart';

/// A static placeholder keeps first-load layout visible without an animation loop.
class DisplaySkeleton extends StatelessWidget {
  const DisplaySkeleton({super.key});
  @override
  Widget build(BuildContext context) => Semantics(
    label: 'Loading saved data',
    child: Column(
      children: [
        for (final width in [double.infinity, double.infinity, 160.0])
          Container(
            height: 24,
            width: width,
            margin: const EdgeInsets.symmetric(vertical: 8),
            decoration: BoxDecoration(
              color: const Color(0xFFE2E8E5),
              borderRadius: BorderRadius.circular(8),
            ),
          ),
      ],
    ),
  );
}
