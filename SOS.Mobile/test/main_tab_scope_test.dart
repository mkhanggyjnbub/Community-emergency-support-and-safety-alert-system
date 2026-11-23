import 'package:community_emergency_sos/presentation/components/main_tabs.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets('notifies the retained map tab on every return', (tester) async {
    var activations = 0;

    await tester.pumpWidget(
      MaterialApp(home: _TabScopeHarness(onMapActivated: () => activations++)),
    );

    expect(activations, 0);

    await tester.tap(find.byKey(const ValueKey('show-map')));
    await tester.pump();
    expect(activations, 1);

    await tester.tap(find.byKey(const ValueKey('show-home')));
    await tester.pump();
    await tester.tap(find.byKey(const ValueKey('show-map')));
    await tester.pump();
    expect(activations, 2);
  });
}

class _TabScopeHarness extends StatefulWidget {
  const _TabScopeHarness({required this.onMapActivated});

  final VoidCallback onMapActivated;

  @override
  State<_TabScopeHarness> createState() => _TabScopeHarnessState();
}

class _TabScopeHarnessState extends State<_TabScopeHarness> {
  var _selectedIndex = 0;

  void _select(int index) => setState(() => _selectedIndex = index);

  @override
  Widget build(BuildContext context) => MainTabScope(
    selectedIndex: _selectedIndex,
    select: _select,
    child: Scaffold(
      body: Column(
        children: [
          TextButton(
            key: const ValueKey('show-home'),
            onPressed: () => _select(0),
            child: const Text('Home'),
          ),
          TextButton(
            key: const ValueKey('show-map'),
            onPressed: () => _select(2),
            child: const Text('Map'),
          ),
          _MapActivationProbe(onActivated: widget.onMapActivated),
        ],
      ),
    ),
  );
}

class _MapActivationProbe extends StatefulWidget {
  const _MapActivationProbe({required this.onActivated});

  final VoidCallback onActivated;

  @override
  State<_MapActivationProbe> createState() => _MapActivationProbeState();
}

class _MapActivationProbeState extends State<_MapActivationProbe> {
  bool? _wasActive;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final isActive = MainTabScope.of(context)?.selectedIndex == 2;
    if (_wasActive == false && isActive) widget.onActivated();
    _wasActive = isActive;
  }

  @override
  Widget build(BuildContext context) => const SizedBox.shrink();
}
