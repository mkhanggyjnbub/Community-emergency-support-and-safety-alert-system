import 'package:material_ui/material_ui.dart';

abstract final class AppPalette {
  static const ground = Color(0xFFF8FAF4);
  static const surface = Color(0xFFFFFFFF);
  static const surfaceMuted = Color(0xFFEFF8DF);
  static const border = Color(0xFFE1E6D8);
  static const text = Color(0xFF2F3A1D);
  static const textMuted = Color(0xFF606B52);
  static const primary = Color(0xFFCFFF74);
  static const primaryGradientStart = Color(0xFFF8FFEC);
  static const primaryGradientMiddle = Color(0xFFE8FFC1);
  static const primaryBright = primary;
  static const primaryDark = Color(0xFF2F3A1D);
  static const primaryInk = Color(0xFF2F3A1D);
  static const primarySoft = Color(0xFFEFF8DF);
  static const emergency = Color(0xFFA83032);
  static const emergencySoft = Color(0xFFFFF0EE);
  static const warning = Color(0xFFA15C00);
  static const warningSoft = Color(0xFFFFFAEB);
}

abstract final class AppTheme {
  static final ThemeData light = ThemeData(
    colorScheme: ColorScheme.fromSeed(
      seedColor: AppPalette.primary,
      brightness: Brightness.light,
      primary: AppPalette.primaryDark,
      onPrimary: Colors.white,
      secondary: AppPalette.primary,
      onSecondary: AppPalette.primaryDark,
      error: AppPalette.emergency,
      surface: AppPalette.surface,
      onSurface: AppPalette.text,
    ),
    useMaterial3: true,
    fontFamily: 'DM Sans',
    fontFamilyFallback: const ['Roboto'],
    scaffoldBackgroundColor: AppPalette.ground,
    canvasColor: AppPalette.ground,
    dividerColor: AppPalette.border,
    appBarTheme: const AppBarTheme(
      elevation: 0,
      scrolledUnderElevation: 0,
      centerTitle: false,
      backgroundColor: AppPalette.ground,
      foregroundColor: AppPalette.text,
      surfaceTintColor: Colors.transparent,
      titleTextStyle: TextStyle(
        fontFamily: 'DM Sans',
        color: AppPalette.text,
        fontSize: 20,
        fontWeight: FontWeight.w700,
        letterSpacing: -0.3,
      ),
    ),
    textTheme: const TextTheme(
      headlineSmall: TextStyle(
        color: AppPalette.text,
        fontSize: 24,
        height: 1.15,
        fontWeight: FontWeight.w700,
        letterSpacing: -0.5,
      ),
      titleLarge: TextStyle(
        color: AppPalette.text,
        fontSize: 20,
        fontWeight: FontWeight.w700,
      ),
      titleMedium: TextStyle(
        color: AppPalette.text,
        fontSize: 16,
        fontWeight: FontWeight.w600,
      ),
      bodyLarge: TextStyle(color: AppPalette.text, fontSize: 16, height: 1.5),
      bodyMedium: TextStyle(color: AppPalette.text, fontSize: 14, height: 1.45),
      bodySmall: TextStyle(
        color: AppPalette.textMuted,
        fontSize: 12,
        height: 1.4,
      ),
    ),
    cardTheme: const CardThemeData(
      elevation: 0,
      color: AppPalette.surface,
      margin: EdgeInsets.zero,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.all(Radius.circular(20)),
        side: BorderSide(color: AppPalette.border),
      ),
    ),
    navigationBarTheme: NavigationBarThemeData(
      height: 72,
      elevation: 0,
      backgroundColor: AppPalette.surface,
      indicatorColor: AppPalette.primarySoft,
      surfaceTintColor: Colors.transparent,
      labelTextStyle: WidgetStateProperty.resolveWith((states) {
        return TextStyle(
          color: states.contains(WidgetState.selected)
              ? AppPalette.primaryDark
              : AppPalette.textMuted,
          fontSize: 12,
          fontWeight: states.contains(WidgetState.selected)
              ? FontWeight.w700
              : FontWeight.w500,
        );
      }),
      iconTheme: WidgetStateProperty.resolveWith((states) {
        return IconThemeData(
          color: states.contains(WidgetState.selected)
              ? AppPalette.primaryDark
              : AppPalette.textMuted,
          size: 23,
        );
      }),
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        minimumSize: const Size(44, 44),
        backgroundColor: AppPalette.primaryDark,
        foregroundColor: Colors.white,
        disabledBackgroundColor: AppPalette.border,
        disabledForegroundColor: AppPalette.textMuted,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
        textStyle: const TextStyle(fontWeight: FontWeight.w700),
      ),
    ),
    outlinedButtonTheme: OutlinedButtonThemeData(
      style: OutlinedButton.styleFrom(
        minimumSize: const Size(44, 44),
        foregroundColor: AppPalette.primaryDark,
        side: const BorderSide(color: AppPalette.border),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
        textStyle: const TextStyle(fontWeight: FontWeight.w700),
      ),
    ),
    inputDecorationTheme: const InputDecorationTheme(
      filled: true,
      fillColor: AppPalette.surface,
      contentPadding: EdgeInsets.symmetric(horizontal: 14, vertical: 12),
      border: OutlineInputBorder(
        borderRadius: BorderRadius.all(Radius.circular(12)),
        borderSide: BorderSide(color: AppPalette.border),
      ),
      enabledBorder: OutlineInputBorder(
        borderRadius: BorderRadius.all(Radius.circular(12)),
        borderSide: BorderSide(color: AppPalette.border),
      ),
      focusedBorder: OutlineInputBorder(
        borderRadius: BorderRadius.all(Radius.circular(12)),
        borderSide: BorderSide(color: AppPalette.primaryDark, width: 2),
      ),
    ),
    snackBarTheme: const SnackBarThemeData(
      behavior: SnackBarBehavior.floating,
      backgroundColor: AppPalette.text,
      contentTextStyle: TextStyle(color: Colors.white),
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.all(Radius.circular(12)),
      ),
    ),
  );
}
