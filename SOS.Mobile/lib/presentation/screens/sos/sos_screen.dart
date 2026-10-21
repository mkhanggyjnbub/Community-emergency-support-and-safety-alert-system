import 'dart:async';
import 'dart:math' as math;

import 'package:flutter/gestures.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';

import '../../../models/sos_shortcut_model.dart';
import '../../../providers/sos_provider.dart';
import '../../components/main_bottom_navigation.dart';
import '../../components/main_page_header.dart';
import 'sos_shortcut_management_screen.dart';

class SosScreen extends StatefulWidget {
  const SosScreen({super.key, this.showBackButton = true});

  final bool showBackButton;

  @override
  State<SosScreen> createState() => _SosScreenState();
}

class _SosScreenState extends State<SosScreen> with TickerProviderStateMixin {
  static const _manageShortcutsAction = 'manage-shortcuts';
  static const _slotActions = <String>[
    'shortcut-slot-0',
    'shortcut-slot-1',
    'shortcut-slot-2',
    'shortcut-slot-3',
  ];

  bool _shortcutsVisible = false;
  String? _hoveredShortcut;
  late final AnimationController _shortcutRevealController;
  late final AnimationController _shortcutHintController;

  static const _shortcutDirections = <String, Offset>{
    'shortcut-slot-0': Offset(0, -1),
    'shortcut-slot-1': Offset(-.78, -.62),
    'shortcut-slot-2': Offset(.78, -.62),
    'shortcut-slot-3': Offset(-.97, .24),
    _manageShortcutsAction: Offset(.97, .24),
  };

  @override
  void initState() {
    super.initState();
    _shortcutRevealController = AnimationController(
      vsync: this,
      duration: const Duration(milliseconds: 320),
    );
    _shortcutHintController = AnimationController(
      vsync: this,
      duration: const Duration(milliseconds: 1800),
    );
  }

  void _openShortcutMenu() {
    _shortcutRevealController.forward(from: 0);
    _shortcutHintController.repeat();
    setState(() {
      _shortcutsVisible = true;
      _hoveredShortcut = null;
    });
    HapticFeedback.mediumImpact();
  }

  void _updateShortcutSelection(Offset dragOffset) {
    final nextShortcut = _shortcutFromDrag(dragOffset);
    if (nextShortcut == _hoveredShortcut) return;
    setState(() => _hoveredShortcut = nextShortcut);
    if (nextShortcut != null) {
      HapticFeedback.selectionClick();
    }
  }

  void _finishShortcutGesture() {
    if (!_shortcutsVisible) return;
    final shortcut = _hoveredShortcut;
    _shortcutHintController
      ..stop()
      ..reset();
    _shortcutRevealController.reset();
    setState(() {
      _shortcutsVisible = false;
      _hoveredShortcut = null;
    });
    if (shortcut == _manageShortcutsAction) {
      HapticFeedback.heavyImpact();
      unawaited(_openShortcutManagement());
    } else if (shortcut != null) {
      final slotIndex = _slotActions.indexOf(shortcut);
      final shortcuts = context.read<SosProvider>().shortcuts;
      final selectedShortcut = slotIndex < 0 ? null : shortcuts[slotIndex];
      if (selectedShortcut == null) {
        unawaited(_openShortcutManagement(initialSlot: slotIndex));
        return;
      }
      HapticFeedback.heavyImpact();
      context.read<SosProvider>().startTrigger(
        shortcut: selectedShortcut.name,
        notifyContacts: selectedShortcut.notifyContacts,
        notifySafetyCircle: selectedShortcut.notifySafetyCircle,
        useContactSettings: selectedShortcut.useContactSettings,
        autoRecordEvidence: selectedShortcut.autoRecordEvidence,
      );
    }
  }

  Future<void> _openShortcutManagement({int? initialSlot}) async {
    final provider = context.read<SosProvider>();
    final updatedShortcuts = await Navigator.of(context)
        .push<List<SosShortcutItem?>>(
          MaterialPageRoute(
            builder: (_) => SosShortcutManagementScreen(
              initialShortcuts: provider.shortcuts,
              initialSlot: initialSlot,
            ),
          ),
        );
    if (!mounted || updatedShortcuts == null) return;
    ScaffoldMessenger.of(context).showSnackBar(
      const SnackBar(content: Text('Đã lưu shortcut trên thiết bị.')),
    );
  }

  String? _shortcutFromDrag(Offset dragOffset) {
    if (dragOffset.distance < 42) return null;

    final normalized = dragOffset / dragOffset.distance;
    String? closestShortcut;
    var bestScore = -double.infinity;
    for (final entry in _shortcutDirections.entries) {
      final direction = entry.value / entry.value.distance;
      final score = normalized.dx * direction.dx + normalized.dy * direction.dy;
      if (score > bestScore) {
        bestScore = score;
        closestShortcut = entry.key;
      }
    }
    return bestScore >= math.cos(math.pi / 5) ? closestShortcut : null;
  }

  @override
  void dispose() {
    _shortcutRevealController.dispose();
    _shortcutHintController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: const Color(0xFFF8FBFA),
      appBar: MainPageHeader(
        title: 'Trang chủ',
        backgroundColor: const Color(0xFFF8FBFA),
        leading: widget.showBackButton ? const BackButton() : null,
      ),
      body: SafeArea(
        bottom: false,
        child: Consumer<SosProvider>(
          builder: (context, provider, _) {
            return Column(
              children: [
                Expanded(
                  child: LayoutBuilder(
                    builder: (context, constraints) {
                      return SingleChildScrollView(
                        padding: const EdgeInsets.fromLTRB(20, 4, 20, 16),
                        child: ConstrainedBox(
                          constraints: BoxConstraints(
                            minHeight: math.max(0, constraints.maxHeight - 20),
                          ),
                          child: Column(
                            mainAxisAlignment: MainAxisAlignment.end,
                            children: [
                              _EmergencyDial(
                                provider: provider,
                                shortcuts: provider.shortcuts,
                                shortcutsVisible: _shortcutsVisible,
                                hoveredShortcut: _hoveredShortcut,
                                shortcutRevealAnimation:
                                    _shortcutRevealController,
                                shortcutHintAnimation: _shortcutHintController,
                                onShortcutMenuOpened: _openShortcutMenu,
                                onShortcutDrag: _updateShortcutSelection,
                                onShortcutGestureEnded: _finishShortcutGesture,
                              ),
                              _SosFeedback(provider: provider),
                              if (!provider.isSosActive &&
                                  provider.syncState ==
                                      SosSyncState.retryPending) ...[
                                const SizedBox(height: 12),
                                _ActionButtons(provider: provider),
                              ],
                            ],
                          ),
                        ),
                      );
                    },
                  ),
                ),
              ],
            );
          },
        ),
      ),
      bottomNavigationBar: const MainBottomNavigation(selectedIndex: 0),
    );
  }
}

class _EmergencyDial extends StatelessWidget {
  const _EmergencyDial({
    required this.provider,
    required this.shortcuts,
    required this.shortcutsVisible,
    required this.hoveredShortcut,
    required this.shortcutRevealAnimation,
    required this.shortcutHintAnimation,
    required this.onShortcutMenuOpened,
    required this.onShortcutDrag,
    required this.onShortcutGestureEnded,
  });

  final SosProvider provider;
  final List<SosShortcutItem?> shortcuts;
  final bool shortcutsVisible;
  final String? hoveredShortcut;
  final Animation<double> shortcutRevealAnimation;
  final Animation<double> shortcutHintAnimation;
  final VoidCallback onShortcutMenuOpened;
  final ValueChanged<Offset> onShortcutDrag;
  final VoidCallback onShortcutGestureEnded;

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(
      builder: (context, constraints) {
        final width = constraints.maxWidth.clamp(280.0, 430.0);
        const shortcutWidth = 68.0;
        const shortcutIconCenterY = 23.0;
        const sosCenterY = 187.0;
        final shortcutOriginLeft = width / 2 - shortcutWidth / 2;

        Widget animatedShortcut({
          required double top,
          required double left,
          required double delay,
          required String action,
          SosShortcutItem? shortcut,
          bool manageAction = false,
        }) {
          final label = manageAction ? 'Add' : shortcut?.name ?? 'Trống';
          final icon = manageAction
              ? Icons.add_rounded
              : shortcut?.icon ?? Icons.add_circle_outline_rounded;
          final color = manageAction
              ? const Color(0xFF64748B)
              : shortcut?.color ?? const Color(0xFF94A3B8);
          return Positioned(
            top: top,
            left: left,
            child: _ShortcutReveal(
              key: ValueKey('shortcut-reveal-$action'),
              animation: shortcutRevealAnimation,
              delay: delay,
              originOffset: Offset(
                shortcutOriginLeft - left,
                sosCenterY - shortcutIconCenterY - top,
              ),
              child: _ContactButton(
                label: label,
                icon: icon,
                color: color,
                selected: hoveredShortcut == action,
              ),
            ),
          );
        }

        return SizedBox(
          width: width,
          height: 300,
          child: Stack(
            clipBehavior: Clip.none,
            alignment: Alignment.center,
            children: [
              if (shortcutsVisible) ...[
                Positioned(
                  top: 42,
                  left: width / 2 - 145,
                  child: FadeTransition(
                    opacity: shortcutRevealAnimation,
                    child: _ShortcutWaves(animation: shortcutHintAnimation),
                  ),
                ),
                animatedShortcut(
                  top: 10,
                  left: width / 2 - 34,
                  delay: 0,
                  action: _SosScreenState._slotActions[0],
                  shortcut: shortcuts[0],
                ),
                animatedShortcut(
                  top: 65,
                  left: 26,
                  delay: .06,
                  action: _SosScreenState._slotActions[1],
                  shortcut: shortcuts[1],
                ),
                animatedShortcut(
                  top: 65,
                  left: width - 26 - shortcutWidth,
                  delay: .12,
                  action: _SosScreenState._slotActions[2],
                  shortcut: shortcuts[2],
                ),
                animatedShortcut(
                  top: 175,
                  left: 3,
                  delay: .18,
                  action: _SosScreenState._slotActions[3],
                  shortcut: shortcuts[3],
                ),
                animatedShortcut(
                  top: 175,
                  left: width - 3 - shortcutWidth,
                  delay: .24,
                  action: _SosScreenState._manageShortcutsAction,
                  manageAction: true,
                ),
              ],
              Positioned(
                key: const ValueKey('main-sos-position'),
                top: 105,
                left: width / 2 - 82,
                child: _MainSosButton(
                  key: const ValueKey('main-sos-button'),
                  provider: provider,
                  shortcutMenuVisible: shortcutsVisible,
                  onShortcutMenuOpened: onShortcutMenuOpened,
                  onShortcutDrag: onShortcutDrag,
                  onShortcutGestureEnded: onShortcutGestureEnded,
                ),
              ),
              if (shortcutsVisible)
                Positioned(
                  top: 116,
                  left: width / 2 - 18,
                  child: FadeTransition(
                    opacity: shortcutRevealAnimation,
                    child: _SwipeUpHint(animation: shortcutHintAnimation),
                  ),
                ),
            ],
          ),
        );
      },
    );
  }
}

class _ShortcutReveal extends StatelessWidget {
  const _ShortcutReveal({
    super.key,
    required this.animation,
    required this.delay,
    required this.originOffset,
    required this.child,
  });

  final Animation<double> animation;
  final double delay;
  final Offset originOffset;
  final Widget child;

  @override
  Widget build(BuildContext context) {
    return AnimatedBuilder(
      animation: animation,
      child: child,
      builder: (context, child) {
        final progress = ((animation.value - delay) / (1 - delay)).clamp(
          0.0,
          1.0,
        );
        final movement = Curves.easeOutCubic.transform(progress);
        final scale = .35 + Curves.easeOutBack.transform(progress) * .65;
        final opacity = Curves.easeOut.transform((progress / .55).clamp(0, 1));

        return Opacity(
          opacity: opacity,
          child: Transform.translate(
            offset: Offset.lerp(originOffset, Offset.zero, movement)!,
            child: Transform.scale(scale: scale, child: child),
          ),
        );
      },
    );
  }
}

class _ShortcutWaves extends StatelessWidget {
  const _ShortcutWaves({required this.animation});

  final Animation<double> animation;

  @override
  Widget build(BuildContext context) {
    return IgnorePointer(
      child: AnimatedBuilder(
        animation: animation,
        builder: (context, _) {
          return CustomPaint(
            size: const Size.square(290),
            painter: _ShortcutWavePainter(animation.value),
          );
        },
      ),
    );
  }
}

class _ShortcutWavePainter extends CustomPainter {
  const _ShortcutWavePainter(this.progress);

  final double progress;

  @override
  void paint(Canvas canvas, Size size) {
    final center = size.center(Offset.zero);
    for (var index = 0; index < 3; index++) {
      final phase = (progress + index / 3) % 1;
      final radius = 84 + (phase * 58);
      final opacity = (1 - phase) * .18;
      final paint = Paint()
        ..color = const Color(0xFF10B981).withValues(alpha: opacity)
        ..style = PaintingStyle.stroke
        ..strokeWidth = 2 - phase;
      canvas.drawCircle(center, radius, paint);
    }
  }

  @override
  bool shouldRepaint(covariant _ShortcutWavePainter oldDelegate) {
    return oldDelegate.progress != progress;
  }
}

class _SwipeUpHint extends StatelessWidget {
  const _SwipeUpHint({required this.animation});

  final Animation<double> animation;

  @override
  Widget build(BuildContext context) {
    return IgnorePointer(
      child: ExcludeSemantics(
        child: AnimatedBuilder(
          animation: animation,
          builder: (context, child) {
            final phase = math.sin(animation.value * math.pi * 2);
            return Opacity(
              opacity: .72 + ((phase + 1) * .12),
              child: Transform.translate(
                offset: Offset(0, -5 - phase * 4),
                child: child,
              ),
            );
          },
          child: const Icon(
            Icons.keyboard_double_arrow_up_rounded,
            color: Colors.white,
            size: 36,
            shadows: [Shadow(color: Color(0x66065F46), blurRadius: 8)],
          ),
        ),
      ),
    );
  }
}

class _ContactButton extends StatelessWidget {
  const _ContactButton({
    required this.label,
    required this.icon,
    required this.color,
    required this.selected,
  });

  final String label;
  final IconData icon;
  final Color color;
  final bool selected;

  @override
  Widget build(BuildContext context) {
    return Semantics(
      selected: selected,
      label: label,
      child: AnimatedScale(
        duration: const Duration(milliseconds: 120),
        scale: selected ? 1.14 : 1,
        child: SizedBox(
          width: 68,
          height: 86,
          child: Column(
            children: [
              AnimatedContainer(
                duration: const Duration(milliseconds: 180),
                width: 46,
                height: 46,
                decoration: BoxDecoration(
                  color: selected ? color : Colors.white.withValues(alpha: .9),
                  shape: BoxShape.circle,
                  border: Border.all(color: color, width: selected ? 2.5 : 1.5),
                  boxShadow: [
                    BoxShadow(
                      color: color.withValues(alpha: selected ? .22 : .08),
                      blurRadius: selected ? 12 : 5,
                      offset: const Offset(0, 4),
                    ),
                  ],
                ),
                child: Icon(icon, color: selected ? Colors.white : color),
              ),
              const SizedBox(height: 6),
              Text(
                label,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: TextStyle(
                  color: const Color(0xFF334155),
                  fontSize: 11,
                  fontWeight: selected ? FontWeight.w800 : FontWeight.w600,
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _MainSosButton extends StatefulWidget {
  const _MainSosButton({
    super.key,
    required this.provider,
    required this.shortcutMenuVisible,
    required this.onShortcutMenuOpened,
    required this.onShortcutDrag,
    required this.onShortcutGestureEnded,
  });

  final SosProvider provider;
  final bool shortcutMenuVisible;
  final VoidCallback onShortcutMenuOpened;
  final ValueChanged<Offset> onShortcutDrag;
  final VoidCallback onShortcutGestureEnded;

  @override
  State<_MainSosButton> createState() => _MainSosButtonState();
}

class _MainSosButtonState extends State<_MainSosButton> {
  static const _shortcutHoldDuration = Duration(milliseconds: 280);

  Offset? _pointerOrigin;

  void _handlePointerDown(PointerDownEvent event) {
    _pointerOrigin = event.position;
  }

  void _handlePointerMove(PointerMoveEvent event) {
    final origin = _pointerOrigin;
    if (!widget.shortcutMenuVisible || origin == null) return;
    widget.onShortcutDrag(event.position - origin);
  }

  void _handlePointerUp(PointerUpEvent event) {
    _pointerOrigin = null;
    WidgetsBinding.instance.addPostFrameCallback(
      (_) => widget.onShortcutGestureEnded(),
    );
  }

  void _handlePointerCancel(PointerCancelEvent event) {
    _pointerOrigin = null;
    widget.onShortcutGestureEnded();
  }

  @override
  Widget build(BuildContext context) {
    final provider = widget.provider;
    final canCancel = provider.canCancel;
    final isActive = provider.isSosActive;
    final isStopping = provider.isStoppingSos;
    final isSaving = provider.triggerState == SosTriggerState.saving;
    final blocksShortcut = canCancel || isSaving || isActive;
    final onTap = canCancel
        ? provider.cancelCountdown
        : isActive
        ? isStopping
              ? null
              : provider.stopActiveSos
        : isSaving
        ? null
        : provider.startTrigger;
    final label = switch (provider.triggerState) {
      SosTriggerState.countingDown => '${provider.countdown}',
      SosTriggerState.saving => '...',
      _ when isStopping => '...',
      _ when isActive => 'DỪNG',
      _ => 'SOS',
    };

    return Listener(
      onPointerDown: _handlePointerDown,
      onPointerMove: _handlePointerMove,
      onPointerUp: _handlePointerUp,
      onPointerCancel: _handlePointerCancel,
      child: RawGestureDetector(
        behavior: HitTestBehavior.opaque,
        gestures: <Type, GestureRecognizerFactory>{
          TapGestureRecognizer:
              GestureRecognizerFactoryWithHandlers<TapGestureRecognizer>(
                () => TapGestureRecognizer(debugOwner: this),
                (recognizer) => recognizer.onTap = onTap,
              ),
          if (!blocksShortcut)
            LongPressGestureRecognizer:
                GestureRecognizerFactoryWithHandlers<
                  LongPressGestureRecognizer
                >(
                  () => LongPressGestureRecognizer(
                    duration: _shortcutHoldDuration,
                    debugOwner: this,
                  ),
                  (recognizer) {
                    recognizer.onLongPressStart = (_) =>
                        widget.onShortcutMenuOpened();
                  },
                ),
        },
        child: Semantics(
          button: true,
          label: canCancel
              ? 'Hủy SOS đang đếm ngược'
              : isStopping
              ? 'Đang dừng SOS'
              : isActive
              ? 'Dừng SOS'
              : isSaving
              ? 'Đang lưu SOS'
              : 'Kích hoạt SOS',
          hint: isActive
              ? 'Chạm để dừng SOS ngay'
              : canCancel
              ? 'Chạm lại để hủy SOS'
              : 'Chạm để gửi ngay hoặc giữ 0,3 giây để chọn shortcut',
          child: AnimatedScale(
            duration: const Duration(milliseconds: 160),
            scale: widget.shortcutMenuVisible ? .94 : 1,
            child: Container(
              width: 164,
              height: 164,
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(
                color:
                    (isActive
                            ? const Color(0xFFFECACA)
                            : const Color(0xFFBFEDE0))
                        .withValues(alpha: .55),
                shape: BoxShape.circle,
              ),
              child: DecoratedBox(
                decoration: BoxDecoration(
                  shape: BoxShape.circle,
                  gradient: LinearGradient(
                    begin: Alignment.topLeft,
                    end: Alignment.bottomRight,
                    colors: isActive
                        ? const [Color(0xFFF43F5E), Color(0xFFDC2626)]
                        : const [Color(0xFF22C997), Color(0xFF08A979)],
                  ),
                  border: Border.all(
                    color: isActive
                        ? const Color(0xFFFCA5A5)
                        : const Color(0xFF6EE7C1),
                    width: 3,
                  ),
                  boxShadow: [
                    BoxShadow(
                      color: isActive
                          ? const Color(0x4DDC2626)
                          : const Color(0x4D059669),
                      blurRadius: 22,
                      offset: const Offset(0, 12),
                    ),
                  ],
                ),
                child: Material(
                  color: Colors.transparent,
                  shape: const CircleBorder(),
                  child: Center(
                    child: AnimatedSwitcher(
                      duration: const Duration(milliseconds: 180),
                      child: Text(
                        label,
                        key: ValueKey(label),
                        style: const TextStyle(
                          color: Colors.white,
                          fontSize: 34,
                          fontWeight: FontWeight.w800,
                          letterSpacing: 1.5,
                        ),
                      ),
                    ),
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _SosFeedback extends StatelessWidget {
  const _SosFeedback({required this.provider});

  final SosProvider provider;

  @override
  Widget build(BuildContext context) {
    final messages = <({String text, bool isError})>[];
    if (provider.triggerState == SosTriggerState.error &&
        provider.errorMessage != null) {
      messages.add((text: provider.errorMessage!, isError: true));
    }
    if (provider.isSosActive) {
      final syncMessage = switch (provider.syncState) {
        SosSyncState.pending || SosSyncState.syncing =>
          'SOS đã lưu trên thiết bị. Đang gửi tới hệ thống.',
        SosSyncState.success => 'Đã hoàn tất lượt đồng bộ SOS.',
        SosSyncState.retryPending =>
          'SOS đã lưu trên thiết bị. Chưa gửi được tới hệ thống; sẽ thử lại.',
        SosSyncState.permanentFailure =>
          'SOS đã lưu trên thiết bị nhưng đồng bộ thất bại. Vui lòng kiểm tra.',
        SosSyncState.idle => 'SOS đã lưu trên thiết bị.',
      };
      messages.add((text: syncMessage, isError: false));
    }
    if (provider.recordingErrorMessage case final message?) {
      messages.add((text: message, isError: true));
    }
    if (provider.emergencyContactMessage case final message?) {
      messages.add((text: message, isError: false));
    }
    if (messages.isEmpty) return const SizedBox.shrink();

    return Padding(
      padding: const EdgeInsets.only(top: 12),
      child: Column(
        children: [
          for (final message in messages)
            Padding(
              padding: const EdgeInsets.only(bottom: 6),
              child: Text(
                message.text,
                textAlign: TextAlign.center,
                style: TextStyle(
                  color: message.isError
                      ? const Color(0xFFB91C1C)
                      : const Color(0xFF1F2937),
                  fontSize: 14,
                ),
              ),
            ),
        ],
      ),
    );
  }
}

class _ActionButtons extends StatelessWidget {
  const _ActionButtons({required this.provider});

  final SosProvider provider;

  @override
  Widget build(BuildContext context) {
    if (provider.canCancel) {
      return const SizedBox.shrink();
    }

    if (provider.syncState == SosSyncState.retryPending) {
      return SizedBox(
        width: double.infinity,
        child: OutlinedButton.icon(
          onPressed: provider.synchronizePendingRequests,
          icon: const Icon(Icons.sync_rounded),
          label: const Text('Thử đồng bộ lại'),
        ),
      );
    }

    return const SizedBox(height: 40);
  }
}
