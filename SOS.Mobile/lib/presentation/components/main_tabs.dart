import 'package:flutter/material.dart';

import '../screens/home/home_screen.dart';
import '../screens/map/map_screen.dart';
import '../screens/safety_circle/safety_circle_screen.dart';
import '../screens/settings/settings_screen.dart';

class MainTabScope extends InheritedWidget {
  const MainTabScope({
    required this.select,
    required super.child,
    super.key,
  });

  final ValueChanged<int> select;

  static MainTabScope? maybeOf(BuildContext context) =>
      context.getInheritedWidgetOfExactType<MainTabScope>();

  @override
  bool updateShouldNotify(MainTabScope oldWidget) => select != oldWidget.select;
}

class MainTabs extends StatefulWidget {
  const MainTabs({super.key});

  @override
  State<MainTabs> createState() => _MainTabsState();
}

class _MainTabsState extends State<MainTabs> {
  int _selectedIndex = 0;
  final Set<int> _visited = {0};

  void _select(int index) {
    if (index == _selectedIndex) return;
    setState(() {
      _visited.add(index);
      _selectedIndex = index;
    });
  }

  @override
  Widget build(BuildContext context) => WillPopScope(
    onWillPop: () async {
      if (_selectedIndex == 0) return true;
      _select(0);
      return false;
    },
    child: MainTabScope(
      select: _select,
      child: IndexedStack(
        index: _selectedIndex,
        children: [
          const HomeScreen(),
          const SizedBox.shrink(),
          // Create each tab on first visit, then retain its widget and state.
          _visited.contains(2) ? const MapScreen() : const SizedBox.shrink(),
          _visited.contains(3)
              ? const SafetyCircleScreen()
              : const SizedBox.shrink(),
          _visited.contains(4)
              ? const SettingsScreen()
              : const SizedBox.shrink(),
        ],
      ),
    ),
  );
}
