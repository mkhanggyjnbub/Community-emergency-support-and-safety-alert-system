import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';

import '../../app/theme.dart';
import '../../models/sos_shortcut_model.dart';
import '../../providers/sos_provider.dart';
import '../screens/sos/sos_shortcut_management_screen.dart';
import 'sos_close_dialog.dart';

/// Shared SOS action used by every main navigation tab.
///
/// Pressing reveals shortcuts immediately. Releasing at the center starts the
/// default SOS, dragging to a shortcut starts that preset, and dragging down
/// cancels the gesture.
class MainSosButton extends StatefulWidget {
  const MainSosButton({super.key});

  @override
  State<MainSosButton> createState() => _MainSosButtonState();
}

class _MainSosButtonState extends State<MainSosButton> {
  static const _cancelSelection = -1;
  static const _createSelection = 4;
  static const _shortcutDirections = <int, Offset>{
    0: Offset(0, -1),
    1: Offset(-.72, -.69),
    2: Offset(.72, -.69),
    3: Offset(-.97, -.24),
    _createSelection: Offset(.97, -.24),
    _cancelSelection: Offset(0, 1),
  };

  final _buttonKey = GlobalKey();
  OverlayEntry? _shortcutOverlay;
  Offset? _pointerOrigin;
  int? _activePointer;
  int? _hoveredSelection;

  SosProvider get provider => context.read<SosProvider>();

  bool get _canChooseShortcut =>
      provider.triggerState != SosTriggerState.saving &&
      !provider.isStoppingSos &&
      !provider.isSosActive &&
      !provider.canCancel;

  void _handlePointerDown(PointerDownEvent event) {
    if (_activePointer != null) return;
    _activePointer = event.pointer;
    _pointerOrigin = event.position;
    if (_canChooseShortcut) _openShortcutMenu();
  }

  void _handlePointerMove(PointerMoveEvent event) {
    if (event.pointer != _activePointer || _shortcutOverlay == null) return;
    final origin = _pointerOrigin;
    if (origin == null) return;
    final nextSelection = _selectionFromDrag(event.position - origin);
    if (nextSelection == _hoveredSelection) return;
    final cancelStateChanged =
        (_hoveredSelection == _cancelSelection) !=
        (nextSelection == _cancelSelection);
    _hoveredSelection = nextSelection;
    _shortcutOverlay?.markNeedsBuild();
    if (cancelStateChanged && mounted) setState(() {});
    if (nextSelection != null) HapticFeedback.selectionClick();
  }

  void _handlePointerUp(PointerUpEvent event) {
    if (event.pointer != _activePointer) return;
    final menuWasOpen = _shortcutOverlay != null;
    final selection = _hoveredSelection;
    _resetPointer();
    _closeShortcutMenu();

    if (menuWasOpen) {
      if (selection == _cancelSelection) return;
      if (selection == null) {
        unawaited(provider.startTrigger());
      } else {
        _activateSelection(selection);
      }
      return;
    }
    _directAction()?.call();
  }

  void _handlePointerCancel(PointerCancelEvent event) {
    if (event.pointer != _activePointer) return;
    _resetPointer();
    _closeShortcutMenu();
  }

  void _resetPointer() {
    _activePointer = null;
    _pointerOrigin = null;
  }

  void _openShortcutMenu() {
    if (_shortcutOverlay != null) return;
    final box = _buttonKey.currentContext?.findRenderObject() as RenderBox?;
    if (box == null) return;

    final origin = box.localToGlobal(box.size.center(Offset.zero));
    _shortcutOverlay = OverlayEntry(
      builder: (_) => _SosShortcutOverlay(
        origin: origin,
        shortcuts: provider.shortcuts,
        selected: _hoveredSelection,
      ),
    );
    Overlay.of(context, rootOverlay: true).insert(_shortcutOverlay!);
    setState(() {});
    HapticFeedback.mediumImpact();
  }

  void _activateSelection(int selection) {
    if (selection == _cancelSelection) return;
    HapticFeedback.heavyImpact();
    if (selection == _createSelection) {
      unawaited(_openShortcutManagement(createShortcut: true));
      return;
    }

    final shortcut = selection < provider.shortcuts.length
        ? provider.shortcuts[selection]
        : null;
    if (shortcut == null) {
      unawaited(_openShortcutManagement(initialSlot: selection));
      return;
    }
    unawaited(
      provider.startTrigger(
        shortcut: shortcut.name,
        notifyContacts: shortcut.notifyContacts,
        notifySafetyCircle: shortcut.notifySafetyCircle,
        useContactSettings: shortcut.useContactSettings,
        autoRecordEvidence: shortcut.autoRecordEvidence,
      ),
    );
  }

  int? _selectionFromDrag(Offset dragOffset) {
    if (dragOffset.distance < 38) return null;

    final normalized = dragOffset / dragOffset.distance;
    int? closest;
    var bestScore = -double.infinity;
    for (final entry in _shortcutDirections.entries) {
      final direction = entry.value / entry.value.distance;
      final score = normalized.dx * direction.dx + normalized.dy * direction.dy;
      if (score > bestScore) {
        bestScore = score;
        closest = entry.key;
      }
    }
    return bestScore >= .72 ? closest : null;
  }

  VoidCallback? _directAction() {
    if (provider.triggerState == SosTriggerState.saving ||
        provider.isStoppingSos) {
      return null;
    }
    if (provider.canCancel) return provider.cancelCountdown;
    if (provider.isSosActive) {
      return () => unawaited(confirmAndStopActiveSos(context, provider));
    }
    return null;
  }

  void _closeShortcutMenu() {
    final hadOverlay = _shortcutOverlay != null;
    _shortcutOverlay?.remove();
    _shortcutOverlay = null;
    _hoveredSelection = null;
    if (hadOverlay && mounted) setState(() {});
  }

  Future<void> _openShortcutManagement({
    int? initialSlot,
    bool createShortcut = false,
  }) async {
    final updatedShortcuts = await Navigator.of(context)
        .push<List<SosShortcutItem?>>(
          MaterialPageRoute(
            builder: (_) => SosShortcutManagementScreen(
              initialShortcuts: provider.shortcuts,
              initialSlot: initialSlot,
              createShortcut: createShortcut,
            ),
          ),
        );
    if (!mounted || updatedShortcuts == null) return;
    ScaffoldMessenger.of(context).showSnackBar(
      const SnackBar(content: Text('Shortcut saved on this device.')),
    );
  }

  @override
  void dispose() {
    _shortcutOverlay?.remove();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Consumer<SosProvider>(
      builder: (context, provider, _) {
        final canCancel = provider.canCancel;
        final active = provider.isSosActive;
        final busy =
            provider.triggerState == SosTriggerState.saving ||
            provider.isStoppingSos;
        final label = busy
            ? '...'
            : canCancel
            ? '${provider.countdown}'
            : active
            ? 'STOP'
            : _hoveredSelection == _cancelSelection
            ? 'X'
            : 'SOS';

        return Semantics(
          button: true,
          enabled: !busy,
          label: active
              ? 'Stop SOS'
              : canCancel
              ? 'Cancel the SOS countdown'
              : 'Activate SOS',
          hint: active
              ? 'Tap to stop SOS'
              : canCancel
              ? 'Tap to cancel SOS'
              : 'Press and release to send SOS, drag to choose a shortcut, or drag down to cancel',
          onTap: active || canCancel ? _directAction() : null,
          child: Listener(
            behavior: HitTestBehavior.opaque,
            onPointerDown: busy ? null : _handlePointerDown,
            onPointerMove: busy ? null : _handlePointerMove,
            onPointerUp: busy ? null : _handlePointerUp,
            onPointerCancel: busy ? null : _handlePointerCancel,
            child: AnimatedScale(
              duration: const Duration(milliseconds: 120),
              curve: Curves.easeOutCubic,
              scale: _shortcutOverlay == null ? 1 : .94,
              child: KeyedSubtree(
                key: _buttonKey,
                child: MainSosActionVisual(label: label, active: active),
              ),
            ),
          ),
        );
      },
    );
  }
}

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
        color: active ? _activeOuterRing2 : HomePalette.primarySoft,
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
                Text(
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
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _SosShortcutOverlay extends StatefulWidget {
  const _SosShortcutOverlay({
    required this.origin,
    required this.shortcuts,
    required this.selected,
  });

  final Offset origin;
  final List<SosShortcutItem?> shortcuts;
  final int? selected;

  @override
  State<_SosShortcutOverlay> createState() => _SosShortcutOverlayState();
}

class _SosShortcutOverlayState extends State<_SosShortcutOverlay>
    with SingleTickerProviderStateMixin {
  static const _offsets = <Offset>[
    Offset(0, -170),
    Offset(-90, -126),
    Offset(90, -126),
    Offset(-124, -62),
    Offset(124, -62),
  ];

  late final AnimationController _controller;

  @override
  void initState() {
    super.initState();
    _controller = AnimationController(
      vsync: this,
      duration: const Duration(milliseconds: 180),
    )..forward();
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final screen = MediaQuery.sizeOf(context);
    return IgnorePointer(
      child: AnimatedBuilder(
        animation: _controller,
        builder: (context, _) {
          final movement = Curves.easeOutCubic.transform(_controller.value);
          final scale =
              .42 + .58 * Curves.easeOutBack.transform(_controller.value);
          final opacity = Curves.easeOut.transform(
            (_controller.value / .65).clamp(0, 1),
          );
          return Material(
            color: Color.lerp(
              Colors.transparent,
              Colors.black.withValues(alpha: .09),
              movement,
            ),
            child: Stack(
              children: [
                for (var index = 0; index < _offsets.length; index++)
                  _buildShortcut(
                    index: index,
                    screen: screen,
                    movement: movement,
                    scale: scale,
                    opacity: opacity,
                  ),
              ],
            ),
          );
        },
      ),
    );
  }

  Widget _buildShortcut({
    required int index,
    required Size screen,
    required double movement,
    required double scale,
    required double opacity,
  }) {
    final shortcut = index < 4 && index < widget.shortcuts.length
        ? widget.shortcuts[index]
        : null;
    final isCreate = index == _MainSosButtonState._createSelection;
    final target = widget.origin + _offsets[index];
    final left = (target.dx - _SosShortcutBubble.width / 2).clamp(
      6.0,
      screen.width - _SosShortcutBubble.width - 6,
    );
    final top = (target.dy - _SosShortcutBubble.height / 2).clamp(
      8.0,
      screen.height - _SosShortcutBubble.height - 8,
    );
    final originOffset = Offset(
      widget.origin.dx - _SosShortcutBubble.width / 2 - left,
      widget.origin.dy - _SosShortcutBubble.height / 2 - top,
    );

    return Positioned(
      left: left,
      top: top,
      child: Opacity(
        opacity: opacity,
        child: Transform.translate(
          offset: Offset.lerp(originOffset, Offset.zero, movement)!,
          child: Transform.scale(
            scale: scale,
            child: _SosShortcutBubble(
              key: ValueKey(
                isCreate ? 'sos-create-shortcut' : 'sos-shortcut-$index',
              ),
              label: isCreate ? 'Create' : shortcut?.name ?? 'Empty',
              icon: isCreate
                  ? Icons.add_rounded
                  : shortcut?.icon ?? Icons.add_rounded,
              color: isCreate
                  ? HomePalette.primaryDark
                  : shortcut?.color ?? HomePalette.textMuted,
              selected: widget.selected == index,
            ),
          ),
        ),
      ),
    );
  }
}

class _SosShortcutBubble extends StatelessWidget {
  const _SosShortcutBubble({
    super.key,
    required this.label,
    required this.icon,
    required this.color,
    required this.selected,
  });

  static const width = 76.0;
  static const height = 80.0;

  final String label;
  final IconData icon;
  final Color color;
  final bool selected;

  @override
  Widget build(BuildContext context) {
    return AnimatedScale(
      duration: const Duration(milliseconds: 110),
      curve: Curves.easeOutBack,
      scale: selected ? 1.08 : 1,
      child: SizedBox(
        width: width,
        height: height,
        child: Column(
          children: [
            AnimatedContainer(
              duration: const Duration(milliseconds: 110),
              width: 48,
              height: 48,
              decoration: BoxDecoration(
                color: selected ? color : HomePalette.surface,
                shape: BoxShape.circle,
                border: Border.all(color: color, width: selected ? 3 : 2),
                boxShadow: const [
                  BoxShadow(
                    color: Color(0x26000000),
                    blurRadius: 16,
                    offset: Offset(0, 6),
                  ),
                ],
              ),
              child: Icon(
                icon,
                color: selected ? Colors.white : color,
                size: 23,
              ),
            ),
            const SizedBox(height: 4),
            Text(
              label,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              textAlign: TextAlign.center,
              style: TextStyle(
                color: selected ? color : HomePalette.text,
                fontSize: 11,
                height: 1.2,
                fontWeight: FontWeight.w700,
              ),
            ),
          ],
        ),
      ),
    );
  }
}
