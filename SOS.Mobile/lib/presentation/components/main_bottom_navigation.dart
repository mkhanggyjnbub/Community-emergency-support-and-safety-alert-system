import 'package:material_ui/material_ui.dart';

import '../../app/routes.dart';
import '../../app/theme.dart';
import 'main_sos_button.dart';
import 'main_tabs.dart';

class MainBottomNavigation extends StatelessWidget {
  const MainBottomNavigation({
    required this.selectedIndex,
    this.centerAction,
    super.key,
  });

  final int selectedIndex;
  final Widget? centerAction;

  static const double sosBodyOverlap = 28;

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
                color: HomePalette.surface,
                border: Border(top: BorderSide(color: HomePalette.border)),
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
                        label: 'Timer',
                        icon: Icons.timer_outlined,
                        selectedIcon: Icons.timer_rounded,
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
            top: -sosBodyOverlap,
            child: centerAction ?? const MainSosButton(),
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
        Navigator.pushNamed(context, AppRoutes.sosCountdown);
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
    final color = selected ? HomePalette.primaryDark : HomePalette.textMuted;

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
