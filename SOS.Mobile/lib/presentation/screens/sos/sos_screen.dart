import 'dart:math' as math;

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';

import '../../../providers/sos_provider.dart';
import '../../components/main_bottom_navigation.dart';

class SosScreen extends StatefulWidget {
  const SosScreen({super.key, this.showBackButton = true});

  final bool showBackButton;

  @override
  State<SosScreen> createState() => _SosScreenState();
}

class _SosScreenState extends State<SosScreen> with TickerProviderStateMixin {
  bool _shortcutsVisible = false;
  String? _hoveredShortcut;
  late final AnimationController _shortcutRevealController;
  late final AnimationController _shortcutHintController;

  static const _shortcutDirections = <String, Offset>{
    'Family': Offset(0, -1),
    'Medical': Offset(-.78, -.62),
    'Fire': Offset(.78, -.62),
    'Police': Offset(-.97, .24),
    'Add': Offset(.97, .24),
  };

  @override
  void initState() {
    super.initState();
    _shortcutRevealController = AnimationController(
      vsync: this,
      duration: const Duration(milliseconds: 460),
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
    if (shortcut != null) {
      HapticFeedback.heavyImpact();
      context.read<SosProvider>().startTrigger(shortcut: shortcut);
    }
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
      body: SafeArea(
        bottom: false,
        child: Consumer<SosProvider>(
          builder: (context, provider, _) {
            return Column(
              children: [
                _Header(showBackButton: widget.showBackButton),
                Expanded(
                  child: SingleChildScrollView(
                    padding: const EdgeInsets.fromLTRB(20, 4, 20, 16),
                    child: Column(
                      children: [
                        _EmergencyDial(
                          provider: provider,
                          shortcutsVisible: _shortcutsVisible,
                          hoveredShortcut: _hoveredShortcut,
                          shortcutRevealAnimation: _shortcutRevealController,
                          shortcutHintAnimation: _shortcutHintController,
                          onShortcutMenuOpened: _openShortcutMenu,
                          onShortcutDrag: _updateShortcutSelection,
                          onShortcutGestureEnded: _finishShortcutGesture,
                        ),
                        const SizedBox(height: 8),
                        _StatusPanel(provider: provider),
                        const SizedBox(height: 12),
                        _ActionButtons(provider: provider),
                      ],
                    ),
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

class _Header extends StatelessWidget {
  const _Header({required this.showBackButton});

  final bool showBackButton;

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      height: 64,
      child: Stack(
        alignment: Alignment.center,
        children: [
          if (showBackButton)
            Positioned(
              left: 8,
              child: IconButton(
                tooltip: 'Quay lại',
                onPressed: Navigator.of(context).pop,
                icon: const Icon(Icons.arrow_back_ios_new_rounded),
              ),
            ),
          const Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(
                'EMERGENCY ASSISTANCE',
                style: TextStyle(
                  color: Color(0xFF0F766E),
                  fontSize: 12,
                  fontWeight: FontWeight.w800,
                  letterSpacing: 1.5,
                ),
              ),
              SizedBox(height: 2),
              Text(
                'Bạn đang cần ai hỗ trợ?',
                style: TextStyle(
                  color: Color(0xFF334155),
                  fontSize: 14,
                  fontWeight: FontWeight.w500,
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }
}

class _EmergencyDial extends StatelessWidget {
  const _EmergencyDial({
    required this.provider,
    required this.shortcutsVisible,
    required this.hoveredShortcut,
    required this.shortcutRevealAnimation,
    required this.shortcutHintAnimation,
    required this.onShortcutMenuOpened,
    required this.onShortcutDrag,
    required this.onShortcutGestureEnded,
  });

  final SosProvider provider;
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
          required String label,
          required IconData icon,
          required Color color,
        }) {
          return Positioned(
            top: top,
            left: left,
            child: _ShortcutReveal(
              key: ValueKey('shortcut-reveal-$label'),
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
                selected: hoveredShortcut == label,
              ),
            ),
          );
        }

        return SizedBox(
          width: width,
          height: 345,
          child: Stack(
            alignment: Alignment.center,
            children: [
              const Positioned.fill(child: _MapLikeBackground()),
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
                  top: 2,
                  left: width / 2 - 34,
                  delay: 0,
                  label: 'Family',
                  icon: Icons.family_restroom_rounded,
                  color: const Color(0xFF4F46E5),
                ),
                animatedShortcut(
                  top: 65,
                  left: 26,
                  delay: .06,
                  label: 'Medical',
                  icon: Icons.medical_services_outlined,
                  color: const Color(0xFF10B981),
                ),
                animatedShortcut(
                  top: 65,
                  left: width - 26 - shortcutWidth,
                  delay: .12,
                  label: 'Fire',
                  icon: Icons.local_fire_department_outlined,
                  color: const Color(0xFFEF4444),
                ),
                animatedShortcut(
                  top: 175,
                  left: 3,
                  delay: .18,
                  label: 'Police',
                  icon: Icons.shield_outlined,
                  color: const Color(0xFF0EA5A4),
                ),
                animatedShortcut(
                  top: 175,
                  left: width - 3 - shortcutWidth,
                  delay: .24,
                  label: 'Add',
                  icon: Icons.add_rounded,
                  color: const Color(0xFF64748B),
                ),
              ],
              Positioned(
                top: 105,
                left: width / 2 - 82,
                child: _MainSosButton(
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
              Positioned(
                bottom: 10,
                left: 20,
                right: 20,
                child: Text(
                  shortcutsVisible
                      ? 'Giữ tay, vuốt về shortcut rồi thả để kích hoạt'
                      : provider.canCancel
                      ? 'Chạm Hủy SOS trước khi hết thời gian đếm ngược'
                      : 'Chạm để gửi SOS • Giữ 0,5 giây để chọn shortcut',
                  textAlign: TextAlign.center,
                  style: const TextStyle(
                    color: Color(0xFF64748B),
                    fontSize: 12,
                    fontWeight: FontWeight.w500,
                  ),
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

class _MapLikeBackground extends StatelessWidget {
  const _MapLikeBackground();

  @override
  Widget build(BuildContext context) {
    return IgnorePointer(child: CustomPaint(painter: _MapLikePainter()));
  }
}

class _MapLikePainter extends CustomPainter {
  @override
  void paint(Canvas canvas, Size size) {
    final paint = Paint()
      ..color = const Color(0xFFE1F1ED)
      ..strokeWidth = 1.2
      ..style = PaintingStyle.stroke;
    final path = Path()
      ..moveTo(0, size.height * .25)
      ..quadraticBezierTo(
        size.width * .35,
        size.height * .13,
        size.width,
        size.height * .27,
      )
      ..moveTo(0, size.height * .66)
      ..quadraticBezierTo(
        size.width * .45,
        size.height * .48,
        size.width,
        size.height * .7,
      )
      ..moveTo(size.width * .18, 0)
      ..quadraticBezierTo(
        size.width * .32,
        size.height * .5,
        size.width * .22,
        size.height,
      )
      ..moveTo(size.width * .82, 0)
      ..quadraticBezierTo(
        size.width * .65,
        size.height * .48,
        size.width * .84,
        size.height,
      );
    canvas.drawPath(path, paint);
  }

  @override
  bool shouldRepaint(covariant CustomPainter oldDelegate) => false;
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

class _MainSosButton extends StatelessWidget {
  const _MainSosButton({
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
  Widget build(BuildContext context) {
    final busy =
        provider.triggerState == SosTriggerState.countingDown ||
        provider.triggerState == SosTriggerState.saving ||
        provider.isSosActive;
    final label = switch (provider.triggerState) {
      SosTriggerState.countingDown => '${provider.countdown}',
      SosTriggerState.saving => '...',
      _ when provider.isSosActive => 'ON',
      _ => 'SOS',
    };

    return Listener(
      onPointerUp: (_) => onShortcutGestureEnded(),
      onPointerCancel: (_) => onShortcutGestureEnded(),
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: busy ? null : provider.startTrigger,
        onLongPressStart: busy ? null : (_) => onShortcutMenuOpened(),
        onLongPressMoveUpdate: busy
            ? null
            : (details) => onShortcutDrag(details.offsetFromOrigin),
        child: Semantics(
          button: true,
          label: busy ? 'SOS $label' : 'Kích hoạt SOS',
          hint: 'Chạm để gửi ngay hoặc giữ 0,5 giây để chọn shortcut',
          child: AnimatedScale(
            duration: const Duration(milliseconds: 160),
            scale: shortcutMenuVisible ? .94 : 1,
            child: Container(
              width: 164,
              height: 164,
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(
                color: const Color(0xFFBFEDE0).withValues(alpha: .55),
                shape: BoxShape.circle,
              ),
              child: DecoratedBox(
                decoration: BoxDecoration(
                  shape: BoxShape.circle,
                  gradient: const LinearGradient(
                    begin: Alignment.topLeft,
                    end: Alignment.bottomRight,
                    colors: [Color(0xFF22C997), Color(0xFF08A979)],
                  ),
                  border: Border.all(color: const Color(0xFF6EE7C1), width: 3),
                  boxShadow: const [
                    BoxShadow(
                      color: Color(0x4D059669),
                      blurRadius: 22,
                      offset: Offset(0, 12),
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
                          fontSize: 38,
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

class _StatusPanel extends StatelessWidget {
  const _StatusPanel({required this.provider});

  final SosProvider provider;

  @override
  Widget build(BuildContext context) {
    final (icon, color, message) = provider.isSosActive
        ? provider.isRecordingEvidence
              ? (
                  Icons.mic_rounded,
                  const Color(0xFFDC2626),
                  provider.isStoppingSos
                      ? 'Đang dừng SOS và lưu bản ghi âm vào Evidence...'
                      : 'SOS đang hoạt động · Đang ghi âm',
                )
              : (
                  Icons.emergency_share_outlined,
                  const Color(0xFFDC2626),
                  provider.recordingErrorMessage ?? 'SOS đang hoạt động',
                )
        : switch (provider.triggerState) {
            SosTriggerState.idle => (
              Icons.shield_outlined,
              const Color(0xFF0F766E),
              'SOS chưa được kích hoạt',
            ),
            SosTriggerState.countingDown => (
              Icons.timer_outlined,
              const Color(0xFFF59E0B),
              'Đang chuẩn bị hồ sơ và vị trí...',
            ),
            SosTriggerState.saving => (
              Icons.save_outlined,
              const Color(0xFFF59E0B),
              'Đang lưu SOS an toàn trên thiết bị...',
            ),
            SosTriggerState.error => (
              Icons.error_outline_rounded,
              const Color(0xFFDC2626),
              provider.errorMessage ?? 'Không thể tạo SOS',
            ),
            SosTriggerState.saved => _savedStatus(provider.syncState),
          };

    return AnimatedContainer(
      duration: const Duration(milliseconds: 200),
      width: double.infinity,
      padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
      decoration: BoxDecoration(
        color: color.withValues(alpha: .09),
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: color.withValues(alpha: .22)),
      ),
      child: Row(
        children: [
          Icon(icon, color: color, size: 22),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              message,
              style: const TextStyle(
                color: Color(0xFF334155),
                fontSize: 13,
                fontWeight: FontWeight.w600,
              ),
            ),
          ),
        ],
      ),
    );
  }

  (IconData, Color, String) _savedStatus(SosSyncState state) {
    return switch (state) {
      SosSyncState.success => (
        Icons.cloud_done_outlined,
        const Color(0xFF059669),
        'SOS đã đồng bộ lên hệ thống',
      ),
      SosSyncState.syncing => (
        Icons.cloud_upload_outlined,
        const Color(0xFF2563EB),
        'SOS đã lưu local, đang đồng bộ...',
      ),
      SosSyncState.retryPending => (
        Icons.cloud_off_outlined,
        const Color(0xFFF59E0B),
        _retryMessage(provider.syncErrorMessage),
      ),
      SosSyncState.permanentFailure => (
        Icons.error_outline_rounded,
        const Color(0xFFDC2626),
        'SOS was saved locally, but the server rejected its data.',
      ),
      _ => (
        Icons.check_circle_outline_rounded,
        const Color(0xFF059669),
        'SOS đã được lưu an toàn trên thiết bị',
      ),
    };
  }

  String _retryMessage(String? error) {
    if (error?.contains('valid location') ?? false) {
      return 'SOS đã lưu local. Hãy bật GPS và cấp quyền vị trí để gửi.';
    }
    if (error?.startsWith('API ') ?? false) {
      return 'SOS đã lưu local nhưng API từ chối yêu cầu ($error).';
    }
    return 'SOS đã lưu local nhưng chưa thể đồng bộ lên hệ thống.';
  }
}

class _ActionButtons extends StatelessWidget {
  const _ActionButtons({required this.provider});

  final SosProvider provider;

  @override
  Widget build(BuildContext context) {
    if (provider.canCancel) {
      return SizedBox(
        width: double.infinity,
        child: OutlinedButton.icon(
          onPressed: provider.cancelCountdown,
          icon: const Icon(Icons.close_rounded),
          label: const Text('Hủy SOS'),
          style: OutlinedButton.styleFrom(
            foregroundColor: const Color(0xFFDC2626),
            side: const BorderSide(color: Color(0xFFFCA5A5)),
          ),
        ),
      );
    }

    if (provider.isSosActive) {
      return SizedBox(
        width: double.infinity,
        child: FilledButton.icon(
          onPressed: provider.isStoppingSos ? null : provider.stopActiveSos,
          icon: provider.isStoppingSos
              ? const SizedBox.square(
                  dimension: 18,
                  child: CircularProgressIndicator(
                    strokeWidth: 2,
                    color: Colors.white,
                  ),
                )
              : const Icon(Icons.stop_circle_outlined),
          label: Text(
            provider.isStoppingSos ? 'Đang dừng và lưu...' : 'Dừng SOS',
          ),
          style: FilledButton.styleFrom(
            backgroundColor: const Color(0xFFDC2626),
            foregroundColor: Colors.white,
            minimumSize: const Size.fromHeight(50),
          ),
        ),
      );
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
