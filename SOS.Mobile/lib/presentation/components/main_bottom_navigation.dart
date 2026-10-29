import 'package:flutter/material.dart';

import '../../app/routes.dart';
import '../../app/theme.dart';
import 'main_tabs.dart';

class MainBottomNavigation extends StatelessWidget {
  const MainBottomNavigation({
    required this.selectedIndex,
    this.centerAction,
    super.key,
  });

  final int selectedIndex;
  final Widget? centerAction;

  @override
  Widget build(BuildContext context) {
    final bottomInset = MediaQuery.paddingOf(context).bottom;

    return SizedBox(
      height: 82 + bottomInset,
      child: Stack(
        clipBehavior: Clip.none,
        alignment: Alignment.topCenter,
        children: [
          Positioned.fill(
            top: 10,
            child: DecoratedBox(
              decoration: const BoxDecoration(
                color: AppPalette.surface,
                border: Border(top: BorderSide(color: AppPalette.border)),
                borderRadius: BorderRadius.vertical(top: Radius.circular(28)),
              ),
              child: Padding(
                padding: EdgeInsets.only(top: 14, bottom: bottomInset),
                child: Row(
                  children: [
                    Expanded(
                      child: _NavigationItem(
                        label: 'Home',
                        icon: Icons.home_outlined,
                        selectedIcon: Icons.home_rounded,
                        selected: selectedIndex == 0,
                        onTap: () => _navigate(context, 0),
                      ),
                    ),
                    Expanded(
                      child: _NavigationItem(
                        label: 'Map',
                        icon: Icons.map_outlined,
                        selectedIcon: Icons.map_rounded,
                        selected: selectedIndex == 2,
                        onTap: () => _navigate(context, 2),
                      ),
                    ),
                    const SizedBox(width: 88),
                    Expanded(
                      child: _NavigationItem(
                        label: 'Circle',
                        icon: Icons.people_outline_rounded,
                        selectedIcon: Icons.people_rounded,
                        selected: selectedIndex == 3,
                        onTap: () => _navigate(context, 3),
                      ),
                    ),
                    Expanded(
                      child: _NavigationItem(
                        label: 'Profile',
                        icon: Icons.person_outline_rounded,
                        selectedIcon: Icons.person_rounded,
                        selected: selectedIndex == 4,
                        onTap: () => _navigate(context, 4),
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ),
          Positioned(
            top: -28,
            child: centerAction ?? const _DefaultSosAction(),
          ),
        ],
      ),
    );
  }

  void _navigate(BuildContext context, int index) {
    if (index == selectedIndex) return;

    final tabs = MainTabScope.maybeOf(context);
    if (tabs != null) {
      tabs.select(index);
      return;
    }

    switch (index) {
      case 0:
        Navigator.of(context).popUntil((route) => route.isFirst);
      case 2:
        Navigator.pushNamed(context, AppRoutes.map);
      case 3:
        Navigator.pushNamed(context, AppRoutes.safetyCircle);
      case 4:
        Navigator.pushNamed(context, AppRoutes.settings);
    }
  }
}

class _NavigationItem extends StatelessWidget {
  const _NavigationItem({
    required this.label,
    required this.icon,
    required this.selectedIcon,
    required this.selected,
    required this.onTap,
  });

  final String label;
  final IconData icon;
  final IconData selectedIcon;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final color = selected ? AppPalette.primaryDark : AppPalette.textMuted;

    return Semantics(
      button: true,
      selected: selected,
      label: label,
      child: InkResponse(
        onTap: onTap,
        radius: 30,
        child: SizedBox(
          height: 58,
          child: Column(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Icon(selected ? selectedIcon : icon, color: color, size: 25),
              const SizedBox(height: 3),
              Text(
                label,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: TextStyle(
                  color: color,
                  fontSize: 11,
                  fontWeight: selected ? FontWeight.w700 : FontWeight.w500,
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _DefaultSosAction extends StatelessWidget {
  const _DefaultSosAction();

  @override
  Widget build(BuildContext context) {
    return Semantics(
      button: true,
      label: 'Open SOS',
      child: InkResponse(
        onTap: () {
          final tabs = MainTabScope.maybeOf(context);
          if (tabs != null) {
            tabs.select(0);
            return;
          }
          if (ModalRoute.settingsOf(context)?.name != AppRoutes.sos) {
            Navigator.pushNamed(context, AppRoutes.sos);
          }
        },
        customBorder: const CircleBorder(),
        child: const MainSosActionVisual(label: 'SOS'),
      ),
    );
  }
}

/// Shared visual for the center SOS action in [MainBottomNavigation].
///
/// Gesture handling stays with the owning screen because Home supports
/// countdown cancellation and shortcut selection while the other tabs use the
/// button to return to the SOS entry point.
class MainSosActionVisual extends StatelessWidget {
  const MainSosActionVisual({
    required this.label,
    this.active = false,
    super.key,
  });

  static const _idleGradient = LinearGradient(
    begin: Alignment.topCenter,
    end: Alignment.bottomCenter,
    colors: [Color(0xFFC5E97E), Color(0xFFA3CD59), Color(0xFF84B03A)],
    stops: [0, .52, 1],
  );
  static const _progressGreen = Color(0xFF65E444);
  static const _idleInk = Color(0xFF0A1907);
  static const _activeGradient = LinearGradient(
    begin: Alignment.topCenter,
    end: Alignment.bottomCenter,
    colors: [Color(0xFFFF3B30), Color(0xFFD81E1E)],
  );
  static const _activeInnerRing = Color(0xFFD81E1E);
  static const _activeOuterRing1 = Color(0xFFFFC6C6);
  static const _activeOuterRing2 = Color(0xFFFFE3E3);

  final String label;
  final bool active;

  @override
  Widget build(BuildContext context) {
    final foreground = active ? Colors.white : _idleInk;

    return AnimatedContainer(
      key: const ValueKey('main-sos-position'),
      duration: const Duration(milliseconds: 180),
      width: 92,
      height: 92,
      padding: EdgeInsets.all(active ? 3 : 4),
      decoration: BoxDecoration(
        color: active ? _activeOuterRing2 : AppPalette.primarySoft,
        shape: BoxShape.circle,
        border: active ? null : Border.all(color: _progressGreen, width: 5),
      ),
      child: AnimatedContainer(
        key: const ValueKey('main-sos-outer-ring-1'),
        duration: const Duration(milliseconds: 180),
        padding: EdgeInsets.all(active ? 3 : 0),
        decoration: BoxDecoration(
          color: active ? _activeOuterRing1 : Colors.transparent,
          shape: BoxShape.circle,
        ),
        child: AnimatedContainer(
          key: const ValueKey('main-sos-inner-ring'),
          duration: const Duration(milliseconds: 180),
          padding: EdgeInsets.all(active ? 3 : 0),
          decoration: BoxDecoration(
            color: active ? _activeInnerRing : Colors.transparent,
            shape: BoxShape.circle,
          ),
          child: DecoratedBox(
            key: const ValueKey('main-sos-face'),
            decoration: BoxDecoration(
              gradient: active ? _activeGradient : _idleGradient,
              shape: BoxShape.circle,
            ),
            child: Column(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Icon(Icons.timer_outlined, color: foreground, size: 21),
                const SizedBox(height: 1),
                AnimatedSwitcher(
                  duration: const Duration(milliseconds: 160),
                  child: Text(
                    label,
                    key: ValueKey(label),
                    style: TextStyle(
                      color: foreground,
                      fontSize: label.length > 3 ? 16 : 23,
                      height: 1,
                      fontWeight: FontWeight.w800,
                      letterSpacing: .4,
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
