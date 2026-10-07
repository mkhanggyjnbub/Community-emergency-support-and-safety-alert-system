import 'package:flutter/material.dart';

import '../../app/routes.dart';
import 'main_tabs.dart';

class MainBottomNavigation extends StatelessWidget {
  const MainBottomNavigation({required this.selectedIndex, super.key});

  final int selectedIndex;

  @override
  Widget build(BuildContext context) {
    return NavigationBar(
      selectedIndex: selectedIndex,
      height: 72,
      backgroundColor: Colors.white,
      indicatorColor: const Color(0xFFD5F5EA),
      labelBehavior: NavigationDestinationLabelBehavior.alwaysShow,
      onDestinationSelected: (index) => _navigate(context, index),
      destinations: const [
        NavigationDestination(
          icon: Icon(Icons.home_outlined),
          selectedIcon: Icon(Icons.home_rounded),
          label: 'Trang chủ',
        ),
        NavigationDestination(
          icon: Icon(Icons.timer_outlined),
          selectedIcon: Icon(Icons.timer_rounded),
          label: 'Hẹn giờ',
        ),
        NavigationDestination(
          icon: Icon(Icons.map_outlined),
          selectedIcon: Icon(Icons.map_rounded),
          label: 'Bản đồ',
        ),
        NavigationDestination(
          icon: Icon(Icons.groups_outlined),
          selectedIcon: Icon(Icons.groups_rounded),
          label: 'Vòng an toàn',
        ),
        NavigationDestination(
          icon: Icon(Icons.person_outline_rounded),
          selectedIcon: Icon(Icons.person_rounded),
          label: 'Cài đặt',
        ),
      ],
    );
  }

  void _navigate(BuildContext context, int index) {
    if (index == selectedIndex) return;

    final tabs = MainTabScope.maybeOf(context);
    if (tabs != null && index != 1) {
      tabs.select(index);
      return;
    }

    switch (index) {
      case 0:
        Navigator.of(context).popUntil((route) => route.isFirst);
      case 1:
        Navigator.pushNamed(context, AppRoutes.sosHistory);
      case 2:
        Navigator.pushNamed(context, AppRoutes.map);
      case 3:
        Navigator.pushNamed(context, AppRoutes.safetyCircle);
      case 4:
        Navigator.pushNamed(context, AppRoutes.settings);
    }
  }
}
