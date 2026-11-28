import 'package:material_ui/material_ui.dart';

abstract final class AppPalette {
  static const ground = Color(0xFFF3F8F5);
  static const surface = Color(0xFFFFFFFF);
  static const surfaceMuted = Color(0xFFE3F5E9);
  static const border = Color(0xFFCFE2D5);
  static const text = Color(0xFF12271B);
  static const textMuted = Color(0xFF53685A);
  static const primary = Color(0xFF32D267);
  static const primaryGradientStart = Color(0xFFF1FFF5);
  static const primaryGradientMiddle = Color(0xFFC9F7D7);
  static const primaryBright = primary;
  static const primaryDark = Color(0xFF08783F);
  static const primaryInk = Color(0xFF07502E);
  static const primarySoft = Color(0xFFE3F7EA);
  static const headerStart = Color(0xFF006F62);
  static const headerEnd = Color(0xFF24B95F);
  static const emergency = Color(0xFFA83032);
  static const emergencySoft = Color(0xFFFFF0EE);
  static const warning = Color(0xFFA15C00);
  static const warningSoft = Color(0xFFFFFAEB);
}

/// The established Home and bottom-navigation colors are intentionally kept
/// separate so visual refreshes elsewhere do not alter those two surfaces.
abstract final class HomePalette {
  static const ground = Color(0xFFF8FAF4);
  static const surface = Color(0xFFFFFFFF);
  static const border = Color(0xFFE1E6D8);
  static const text = Color(0xFF2F3A1D);
  static const textMuted = Color(0xFF606B52);
  static const primary = Color(0xFFCFFF74);
  static const primaryGradientMiddle = Color(0xFFE8FFC1);
  static const primaryDark = Color(0xFF2F3A1D);
  static const primarySoft = Color(0xFFEFF8DF);
}

class AppHeaderBackground extends StatelessWidget {
  const AppHeaderBackground({super.key});

  @override
  Widget build(BuildContext context) => Stack(
    fit: StackFit.expand,
    children: [
      Image.asset(
        'assets/images/app_header_background.png',
        fit: BoxFit.cover,
        alignment: Alignment.centerRight,
        filterQuality: FilterQuality.high,
      ),
      const DecoratedBox(
        decoration: BoxDecoration(
          gradient: LinearGradient(
            begin: Alignment.centerLeft,
            end: Alignment.centerRight,
            colors: [
              Color(0xE6006F62),
              Color(0xB308783F),
              Color(0x7024B95F),
            ],
            stops: [0, 0.58, 1],
          ),
        ),
      ),
    ],
  );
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
      backgroundColor: AppPalette.headerStart,
      foregroundColor: Colors.white,
      surfaceTintColor: Colors.transparent,
      titleTextStyle: TextStyle(
        fontFamily: 'DM Sans',
        color: Colors.white,
        fontSize: 20,
        fontWeight: FontWeight.w800,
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
      elevation: 2,
      shadowColor: Color(0x1F07502E),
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
    textButtonTheme: TextButtonThemeData(
      style: TextButton.styleFrom(
        foregroundColor: AppPalette.primaryDark,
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
    listTileTheme: const ListTileThemeData(
      iconColor: AppPalette.primaryDark,
      textColor: AppPalette.text,
      contentPadding: EdgeInsets.symmetric(horizontal: 16, vertical: 4),
      minTileHeight: 60,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.all(Radius.circular(18)),
      ),
    ),
    chipTheme: ChipThemeData(
      backgroundColor: AppPalette.surface,
      selectedColor: AppPalette.primary,
      disabledColor: AppPalette.surfaceMuted,
      side: const BorderSide(color: AppPalette.border),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(99)),
      labelStyle: const TextStyle(
        color: AppPalette.text,
        fontWeight: FontWeight.w600,
      ),
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
    ),
    segmentedButtonTheme: SegmentedButtonThemeData(
      style: ButtonStyle(
        minimumSize: const WidgetStatePropertyAll(Size(44, 44)),
        backgroundColor: WidgetStateProperty.resolveWith((states) {
          return states.contains(WidgetState.selected)
              ? AppPalette.primary
              : AppPalette.surface;
        }),
        foregroundColor: WidgetStateProperty.resolveWith((states) {
          return states.contains(WidgetState.selected)
              ? AppPalette.primaryInk
              : AppPalette.textMuted;
        }),
        side: const WidgetStatePropertyAll(
          BorderSide(color: AppPalette.border),
        ),
        shape: const WidgetStatePropertyAll(
          RoundedRectangleBorder(
            borderRadius: BorderRadius.all(Radius.circular(14)),
          ),
        ),
        textStyle: const WidgetStatePropertyAll(
          TextStyle(fontWeight: FontWeight.w700),
        ),
      ),
    ),
    tabBarTheme: const TabBarThemeData(
      indicatorColor: AppPalette.primary,
      indicatorSize: TabBarIndicatorSize.tab,
      labelColor: Colors.white,
      unselectedLabelColor: Color(0xCCFFFFFF),
      labelStyle: TextStyle(fontWeight: FontWeight.w800),
      unselectedLabelStyle: TextStyle(fontWeight: FontWeight.w600),
      dividerColor: Colors.transparent,
    ),
    switchTheme: SwitchThemeData(
      thumbColor: WidgetStateProperty.resolveWith((states) {
        return states.contains(WidgetState.selected)
            ? Colors.white
            : AppPalette.textMuted;
      }),
      trackColor: WidgetStateProperty.resolveWith((states) {
        return states.contains(WidgetState.selected)
            ? AppPalette.primaryDark
            : AppPalette.border;
      }),
      trackOutlineColor: const WidgetStatePropertyAll(Colors.transparent),
    ),
    checkboxTheme: CheckboxThemeData(
      fillColor: WidgetStateProperty.resolveWith((states) {
        return states.contains(WidgetState.selected)
            ? AppPalette.primaryDark
            : AppPalette.surface;
      }),
      checkColor: const WidgetStatePropertyAll(Colors.white),
      side: const BorderSide(color: AppPalette.border, width: 1.5),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(5)),
    ),
    floatingActionButtonTheme: const FloatingActionButtonThemeData(
      elevation: 3,
      backgroundColor: AppPalette.primary,
      foregroundColor: AppPalette.primaryInk,
      shape: CircleBorder(),
    ),
    dialogTheme: const DialogThemeData(
      elevation: 8,
      backgroundColor: AppPalette.surface,
      surfaceTintColor: Colors.transparent,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.all(Radius.circular(24)),
      ),
    ),
    bottomSheetTheme: const BottomSheetThemeData(
      backgroundColor: AppPalette.surface,
      surfaceTintColor: Colors.transparent,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(26)),
      ),
    ),
    progressIndicatorTheme: const ProgressIndicatorThemeData(
      color: AppPalette.primaryDark,
      linearTrackColor: AppPalette.primarySoft,
      circularTrackColor: AppPalette.primarySoft,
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
