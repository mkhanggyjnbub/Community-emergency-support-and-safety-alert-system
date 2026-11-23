import 'dart:async';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';
import '../../app/routes.dart';
import '../../providers/profile_provider.dart';
import '../../providers/safety_circle_provider.dart';
import '../../providers/session_provider.dart';
import '../../providers/sos_provider.dart';

import '../screens/home/home_screen.dart';
import '../screens/map/map_screen.dart';
import '../screens/settings/settings_screen.dart';
import '../screens/sos/sos_countdown_timer_screen.dart';

class MainTabScope extends InheritedWidget {
  const MainTabScope({
    required this.selectedIndex,
    required this.select,
    required super.child,
    super.key,
  });

  final int selectedIndex;
  final ValueChanged<int> select;

  static MainTabScope? of(BuildContext context) =>
      context.dependOnInheritedWidgetOfExactType<MainTabScope>();

  static MainTabScope? maybeOf(BuildContext context) =>
      context.getInheritedWidgetOfExactType<MainTabScope>();

  @override
  bool updateShouldNotify(MainTabScope oldWidget) =>
      selectedIndex != oldWidget.selectedIndex || select != oldWidget.select;
}

class MainTabs extends StatefulWidget {
  const MainTabs({super.key});

  @override
  State<MainTabs> createState() => _MainTabsState();
}

class _MainTabsState extends State<MainTabs> {
  late SosProvider _sos;
  late SessionProvider _session;
  bool _eligible = false;
  int? _prefetchVersion;
  bool _prefetchRunning = false;
  bool _retryPrefetch = false;
  late int _observedActivationSerial;

  @override
  void initState() {
    super.initState();
    _sos = context.read<SosProvider>();
    _session = context.read<SessionProvider>();
    _observedActivationSerial = _sos.activationSerial;
    _sos.addListener(_onSosChanged);
    _session.addListener(_checkPrefetch);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) _checkPrefetch();
    });
  }

  void _onSosChanged() {
    _checkPrefetch();
    final serial = _sos.activationSerial;
    if (serial == _observedActivationSerial) return;
    _observedActivationSerial = serial;
    if (!_sos.isSosActive) return;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted || !_sos.isSosActive) return;
      Navigator.of(context).pushNamed(AppRoutes.sosTracking);
    });
  }

  void _checkPrefetch() {
    final version = _session.sessionVersion;
    if (_prefetchVersion != version) {
      _prefetchVersion = version;
      _eligible = false;
    }
    final eligible =
        _session.canUseRemoteServices &&
        _sos.readyForPrefetch &&
        !_sos.isCritical;
    if (_eligible == eligible) return;
    _eligible = eligible;
    if (!eligible) return;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted && _eligible && version == _session.sessionVersion) {
        unawaited(_prefetch());
      }
    });
    WidgetsBinding.instance.ensureVisualUpdate();
  }

  Future<void> _prefetch() async {
    if (_prefetchRunning) {
      _retryPrefetch = true;
      return;
    }
    _prefetchRunning = true;
    try {
      await Future.wait([
        context.read<ProfileProvider>().fetchProfile(),
        context.read<SafetyCircleProvider>().load(),
      ]);
    } finally {
      _prefetchRunning = false;
      if (_retryPrefetch && mounted && _eligible) {
        _retryPrefetch = false;
        unawaited(_prefetch());
      }
    }
  }

  @override
  void dispose() {
    _sos.removeListener(_onSosChanged);
    _session.removeListener(_checkPrefetch);
    super.dispose();
  }

  int _selectedIndex = 0;
  final Set<int> _visited = {0};

  void _select(int index) {
    if (index == _selectedIndex) return;
    if (_visited.contains(index)) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (!mounted) return;
        if (index == 4) context.read<ProfileProvider>().fetchProfile();
      });
    }
    setState(() {
      _visited.add(index);
      _selectedIndex = index;
    });
  }

  @override
  Widget build(BuildContext context) => PopScope(
    canPop: _selectedIndex == 0,
    onPopInvokedWithResult: (didPop, _) {
      if (!didPop) _select(0);
    },
    child: MainTabScope(
      selectedIndex: _selectedIndex,
      select: _select,
      child: IndexedStack(
        index: _selectedIndex,
        children: [
          const HomeScreen(),
          const SizedBox.shrink(),
          // Create each tab on first visit, then retain its widget and state.
          _visited.contains(2) ? const MapScreen() : const SizedBox.shrink(),
          _visited.contains(3)
              ? const SosCountdownTimerScreen()
              : const SizedBox.shrink(),
          _visited.contains(4)
              ? const SettingsScreen()
              : const SizedBox.shrink(),
        ],
      ),
    ),
  );
}
