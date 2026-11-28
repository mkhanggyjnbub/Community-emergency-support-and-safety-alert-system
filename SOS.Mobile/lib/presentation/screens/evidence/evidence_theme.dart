import 'package:material_ui/material_ui.dart';

import '../../../app/theme.dart';

ThemeData evidenceTheme(BuildContext context) {
  final base = Theme.of(context);
  return base.copyWith(
    colorScheme: ColorScheme.fromSeed(
      seedColor: AppPalette.primaryDark,
      brightness: Brightness.light,
      surface: Colors.white,
    ),
    scaffoldBackgroundColor: AppPalette.ground,
    appBarTheme: base.appBarTheme.copyWith(
      foregroundColor: Colors.white,
      backgroundColor: AppPalette.headerStart,
      titleTextStyle: base.appBarTheme.titleTextStyle?.copyWith(
        color: Colors.white,
      ),
    ),
    cardTheme: base.cardTheme.copyWith(color: Colors.white),
    dialogTheme: const DialogThemeData(backgroundColor: Colors.white),
  );
}
