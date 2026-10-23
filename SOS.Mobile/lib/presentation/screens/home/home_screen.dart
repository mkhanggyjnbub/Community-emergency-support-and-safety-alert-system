import 'package:flutter/material.dart';
import 'package:flutter/gestures.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../models/checkpoint_model.dart';
import '../../../models/sos_shortcut_model.dart';
import '../../../providers/map_provider.dart';
import '../../../providers/sos_provider.dart';
import '../../components/main_bottom_navigation.dart';
import '../../components/main_tabs.dart';
import '../../components/notification_bell.dart';
import '../evidence/evidence_management_screen.dart';
import '../sos/sos_shortcut_management_screen.dart';

class HomeScreen extends StatelessWidget {
  const HomeScreen({super.key});

  @override
  Widget build(BuildContext context) {
    return Consumer<SosProvider>(
      builder: (context, sos, _) {
        return Scaffold(
          appBar: const _HomeHeader(),
          body: SafeArea(
            top: false,
            bottom: false,
            child: SingleChildScrollView(
              padding: const EdgeInsets.fromLTRB(16, 10, 16, 30),
              child: Center(
                child: ConstrainedBox(
                  constraints: const BoxConstraints(maxWidth: 560),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      _SafetyHero(onOpenCircle: () => _openTab(context, 3)),
                      const SizedBox(height: 16),
                      const _EmergencyNumbersSection(),
                      const SizedBox(height: 16),
                      _QuickActionsSection(
                        onEvidence: () => Navigator.of(context).push(
                          MaterialPageRoute<void>(
                            builder: (_) => const EvidenceManagementScreen(),
                          ),
                        ),
                        onRescue: () =>
                            Navigator.pushNamed(context, AppRoutes.rescue),
                      ),
                      const SizedBox(height: 12),
                      _NearbyDangerCard(onTap: () => _openTab(context, 2)),
                    ],
                  ),
                ),
              ),
            ),
          ),
          bottomNavigationBar: MainBottomNavigation(
            selectedIndex: 0,
            centerAction: _HomeSosButton(provider: sos),
          ),
        );
      },
    );
  }

  static void _openTab(BuildContext context, int index) {
    final tabs = MainTabScope.maybeOf(context);
    if (tabs != null) {
      tabs.select(index);
      return;
    }
    Navigator.pushNamed(
      context,
      index == 2 ? AppRoutes.map : AppRoutes.safetyCircle,
    );
  }
}

class _HomeHeader extends StatelessWidget implements PreferredSizeWidget {
  const _HomeHeader();

  @override
  Size get preferredSize => const Size.fromHeight(76);

  @override
  Widget build(BuildContext context) {
    return AppBar(
      key: const ValueKey('main-page-header'),
      toolbarHeight: 76,
      titleSpacing: 16,
      title: const Row(
        children: [
          _BrandMark(),
          SizedBox(width: 12),
          Expanded(
            child: Text(
              'Community SOS',
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: TextStyle(fontSize: 23, fontWeight: FontWeight.w800),
            ),
          ),
        ],
      ),
      actions: const [NotificationBell(), SizedBox(width: 6)],
    );
  }
}

class _BrandMark extends StatelessWidget {
  const _BrandMark();

  @override
  Widget build(BuildContext context) {
    return Container(
      width: 48,
      height: 48,
      decoration: const BoxDecoration(
        color: AppPalette.primary,
        borderRadius: BorderRadius.all(Radius.circular(15)),
      ),
      child: const Icon(
        Icons.verified_user_rounded,
        color: AppPalette.primaryDark,
        size: 29,
      ),
    );
  }
}

class _SafetyHero extends StatelessWidget {
  const _SafetyHero({required this.onOpenCircle});

  final VoidCallback onOpenCircle;

  @override
  Widget build(BuildContext context) {
    return Container(
      key: const ValueKey('home-safety-hero'),
      height: 232,
      clipBehavior: Clip.antiAlias,
      decoration: const BoxDecoration(
        color: AppPalette.primaryGradientMiddle,
        borderRadius: BorderRadius.all(Radius.circular(26)),
      ),
      child: LayoutBuilder(
        builder: (context, constraints) {
          final compact = constraints.maxWidth < 360;
          return Stack(
            children: [
              Positioned.fill(
                child: Image.asset(
                  'assets/images/community_safety_hero.png',
                  key: const ValueKey('home-safety-hero-image'),
                  fit: BoxFit.cover,
                  alignment: Alignment.centerRight,
                  filterQuality: FilterQuality.high,
                ),
              ),
              const Positioned.fill(child: _HeroTextScrim()),
              Positioned(
                left: 20,
                top: 20,
                bottom: 18,
                width: constraints.maxWidth * (compact ? .43 : .52),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'Stay close.\nStay safer.',
                      maxLines: 2,
                      style: TextStyle(
                        color: AppPalette.primaryDark,
                        fontSize: compact ? 25 : 28,
                        height: 1.02,
                        fontWeight: FontWeight.w800,
                        letterSpacing: -.9,
                      ),
                    ),
                    const SizedBox(height: 10),
                    const Text(
                      'Stay connected with loved ones and feel safer every day.',
                      maxLines: 3,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        color: AppPalette.primaryDark,
                        fontSize: 12.5,
                        height: 1.3,
                        fontWeight: FontWeight.w500,
                      ),
                    ),
                    const Spacer(),
                    FilledButton.icon(
                      onPressed: onOpenCircle,
                      style: FilledButton.styleFrom(
                        minimumSize: Size(0, compact ? 38 : 40),
                        padding: EdgeInsets.symmetric(
                          horizontal: compact ? 9 : 14,
                        ),
                        backgroundColor: AppPalette.primaryDark,
                        foregroundColor: Colors.white,
                        shape: const StadiumBorder(),
                      ),
                      iconAlignment: IconAlignment.end,
                      icon: Icon(
                        Icons.arrow_forward_rounded,
                        size: compact ? 16 : 18,
                      ),
                      label: Text(
                        'View circle',
                        maxLines: 1,
                        style: TextStyle(
                          fontFamily: 'DM Sans',
                          fontFamilyFallback: const ['Roboto'],
                          fontSize: compact ? 11.5 : 12.5,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ],
          );
        },
      ),
    );
  }
}

class _HeroTextScrim extends StatelessWidget {
  const _HeroTextScrim();

  @override
  Widget build(BuildContext context) {
    return const DecoratedBox(
      decoration: BoxDecoration(
        gradient: LinearGradient(
          begin: Alignment.centerLeft,
          end: Alignment.centerRight,
          colors: [Color(0xFFF8FFEC), Color(0xEAF8FFEC), Color(0x00F8FFEC)],
          stops: [0, .48, .62],
        ),
      ),
    );
  }
}

class _EmergencyNumbersSection extends StatelessWidget {
  const _EmergencyNumbersSection();

  static const _numbers = <_EmergencyNumber>[
    _EmergencyNumber(
      '111',
      'Child\nprotection',
      Icons.child_care_rounded,
      Color(0xFF2563EB),
      Color(0xFFEEF5FF),
      Color(0xFFDDEEFF),
    ),
    _EmergencyNumber(
      '112',
      'Disasters &\nemergencies',
      Icons.crisis_alert_rounded,
      Color(0xFF1688EA),
      Color(0xFFEEF4FF),
      Color(0xFFD7EBFF),
    ),
    _EmergencyNumber(
      '113',
      'Police',
      Icons.shield_rounded,
      Color(0xFFF02F3B),
      Color(0xFFFFF1F2),
      Color(0xFFFFD9DE),
    ),
    _EmergencyNumber(
      '114',
      'Fire &\nrescue',
      Icons.local_fire_department,
      Color(0xFFF28C28),
      Color(0xFFFFF6E8),
      Color(0xFFFFE2A8),
    ),
    _EmergencyNumber(
      '115',
      'Medical\nemergency',
      Icons.medical_services_rounded,
      Color(0xFFD7263D),
      Color(0xFFFFF1F2),
      Color(0xFFFFD9DE),
    ),
  ];

  @override
  Widget build(BuildContext context) {
    return _HomePanel(
      title: 'Emergency numbers',
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          for (final number in _numbers)
            Expanded(
              child: _EmergencyNumberTile(
                number: number,
                onTap: () => _showNumber(context, number),
              ),
            ),
        ],
      ),
    );
  }

  static void _showNumber(BuildContext context, _EmergencyNumber number) {
    showModalBottomSheet<void>(
      context: context,
      showDragHandle: true,
      builder: (context) => SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(24, 8, 24, 24),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text(
                'Call ${number.number}',
                style: Theme.of(context).textTheme.titleLarge,
              ),
              const SizedBox(height: 8),
              Text(number.label.replaceAll('\n', ' ')),
              const SizedBox(height: 20),
              FilledButton(
                onPressed: () => Navigator.pop(context),
                child: const Text('Close'),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _EmergencyNumber {
  const _EmergencyNumber(
    this.number,
    this.label,
    this.icon,
    this.color,
    this.cardBackground,
    this.badgeBackground,
  );

  final String number;
  final String label;
  final IconData icon;
  final Color color;
  final Color cardBackground;
  final Color badgeBackground;
}

class _EmergencyNumberTile extends StatelessWidget {
  const _EmergencyNumberTile({required this.number, required this.onTap});

  final _EmergencyNumber number;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 3),
      child: Material(
        key: ValueKey('emergency-card-${number.number}'),
        color: number.cardBackground,
        borderRadius: BorderRadius.circular(13),
        child: InkWell(
          onTap: onTap,
          borderRadius: BorderRadius.circular(13),
          child: SizedBox(
            height: 116,
            child: Padding(
              padding: const EdgeInsets.fromLTRB(3, 9, 3, 7),
              child: Column(
                children: [
                  Container(
                    key: ValueKey('emergency-badge-${number.number}'),
                    width: 42,
                    height: 42,
                    decoration: BoxDecoration(
                      color: number.badgeBackground,
                      borderRadius: BorderRadius.circular(13),
                      border: Border.all(
                        color: Colors.white.withValues(alpha: .8),
                      ),
                      boxShadow: const [
                        BoxShadow(
                          color: Color(0x0F000000),
                          blurRadius: 4,
                          offset: Offset(0, 2),
                        ),
                      ],
                    ),
                    alignment: Alignment.center,
                    child: Icon(number.icon, color: number.color, size: 25),
                  ),
                  const SizedBox(height: 7),
                  Text(
                    number.number,
                    style: const TextStyle(
                      color: AppPalette.text,
                      fontSize: 20,
                      height: 1,
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                  const SizedBox(height: 6),
                  Text(
                    number.label,
                    textAlign: TextAlign.center,
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(
                      color: AppPalette.textMuted,
                      fontSize: 10,
                      height: 1.15,
                      fontWeight: FontWeight.w500,
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _QuickActionsSection extends StatelessWidget {
  const _QuickActionsSection({
    required this.onEvidence,
    required this.onRescue,
  });

  final VoidCallback onEvidence;
  final VoidCallback onRescue;

  @override
  Widget build(BuildContext context) {
    return _HomePanel(
      title: 'Quick actions',
      child: Wrap(
        alignment: WrapAlignment.start,
        spacing: 12,
        runSpacing: 12,
        children: [
          _QuickActionTile(
            key: const ValueKey('quick-action-evidence'),
            title: 'Evidence',
            icon: Icons.description_outlined,
            iconKey: const ValueKey('quick-action-evidence-icon'),
            iconColor: const Color(0xFF1F3A14),
            backgroundColor: const Color(0xFFF7FBF3),
            onTap: onEvidence,
          ),
          _QuickActionTile(
            key: const ValueKey('quick-action-rescue'),
            title: 'Rescue',
            icon: Icons.volunteer_activism_rounded,
            iconKey: const ValueKey('quick-action-rescue-icon'),
            iconColor: const Color(0xFF1F3A14),
            backgroundColor: const Color(0xFFF7FBF3),
            onTap: onRescue,
          ),
        ],
      ),
    );
  }
}

class _QuickActionTile extends StatelessWidget {
  const _QuickActionTile({
    super.key,
    required this.title,
    required this.icon,
    required this.iconKey,
    required this.iconColor,
    required this.backgroundColor,
    required this.onTap,
  });

  final String title;
  final IconData icon;
  final Key iconKey;
  final Color iconColor;
  final Color backgroundColor;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      width: 82,
      child: Material(
        color: backgroundColor,
        borderRadius: BorderRadius.circular(14),
        child: InkWell(
          onTap: onTap,
          borderRadius: BorderRadius.circular(14),
          child: Padding(
            padding: const EdgeInsets.fromLTRB(7, 10, 7, 9),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Icon(icon, key: iconKey, color: iconColor, size: 27),
                const SizedBox(height: 8),
                Text(
                  title,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  textAlign: TextAlign.center,
                  style: const TextStyle(
                    color: AppPalette.text,
                    fontSize: 12,
                    fontWeight: FontWeight.w700,
                    height: 1.2,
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

abstract final class _DangerCardColors {
  static const gradient = LinearGradient(
    begin: Alignment.topCenter,
    end: Alignment.bottomCenter,
    colors: [Color(0xFFFEF2F1), Color(0xFFFEEEEE)],
  );
  static const border = Color(0xFFFCE3E2);
  static const iconBackground = Color(0xFFFEDFDF);
  static const icon = Color(0xFFEE040B);
  static const title = Color(0xFFF8272A);
  static const arrow = Color(0xFFFB2531);
  static const description = Color(0xFF808294);
}

class _NearbyDangerCard extends StatelessWidget {
  const _NearbyDangerCard({required this.onTap});

  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Consumer<MapProvider>(
      builder: (context, map, _) {
        final nearby = _nearestDanger(map);
        final distance = nearby == null
            ? null
            : map.distanceFromCurrent(nearby.latitude, nearby.longitude);
        final subtitle = switch ((map.viewStatus, nearby, distance)) {
          (MapViewStatus.loading, _, _) => 'Updating nearby alerts',
          (_, final checkpoint?, final metres?) =>
            '${_formatDistance(metres)} away · ${_guidance(checkpoint.riskLevel)}',
          (_, final checkpoint?, _) =>
            '${checkpoint.name} · ${_guidance(checkpoint.riskLevel)}',
          (MapViewStatus.error, _, _) => 'Open the map to reload nearby alerts',
          _ => 'Open the map to view nearby alerts',
        };

        return Container(
          key: const ValueKey('nearby-danger-card'),
          decoration: BoxDecoration(
            gradient: _DangerCardColors.gradient,
            border: Border.all(color: _DangerCardColors.border),
            borderRadius: BorderRadius.circular(18),
          ),
          child: Material(
            color: Colors.transparent,
            borderRadius: BorderRadius.circular(18),
            clipBehavior: Clip.antiAlias,
            child: InkWell(
              onTap: onTap,
              borderRadius: BorderRadius.circular(18),
              child: Padding(
                padding: const EdgeInsets.fromLTRB(12, 11, 12, 11),
                child: Row(
                  children: [
                    Container(
                      key: const ValueKey('nearby-danger-icon-background'),
                      width: 44,
                      height: 44,
                      decoration: const BoxDecoration(
                        color: _DangerCardColors.iconBackground,
                        borderRadius: BorderRadius.all(Radius.circular(13)),
                      ),
                      alignment: Alignment.center,
                      child: const Icon(
                        Icons.warning_amber_rounded,
                        key: ValueKey('nearby-danger-icon'),
                        color: _DangerCardColors.icon,
                        size: 27,
                      ),
                    ),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          const Text(
                            'Danger area nearby',
                            key: ValueKey('nearby-danger-title'),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: TextStyle(
                              color: _DangerCardColors.title,
                              fontSize: 13,
                              fontWeight: FontWeight.w800,
                              height: 1.2,
                            ),
                          ),
                          const SizedBox(height: 4),
                          Text(
                            subtitle,
                            key: const ValueKey('nearby-danger-description'),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              color: _DangerCardColors.description,
                              fontSize: 11,
                              fontWeight: FontWeight.w500,
                              height: 1.2,
                            ),
                          ),
                        ],
                      ),
                    ),
                    const SizedBox(width: 8),
                    const Icon(
                      Icons.chevron_right_rounded,
                      key: ValueKey('nearby-danger-arrow'),
                      color: _DangerCardColors.arrow,
                      size: 24,
                    ),
                  ],
                ),
              ),
            ),
          ),
        );
      },
    );
  }

  static CheckpointModel? _nearestDanger(MapProvider map) {
    final candidates = map.checkpoints.where(
      (checkpoint) =>
          checkpoint.status.toLowerCase() == 'approved' &&
          const {
            'medium',
            'high',
            'critical',
          }.contains(checkpoint.riskLevel.toLowerCase()),
    );
    CheckpointModel? nearest;
    double? nearestDistance;
    for (final checkpoint in candidates) {
      final distance = map.distanceFromCurrent(
        checkpoint.latitude,
        checkpoint.longitude,
      );
      if (nearest == null ||
          (distance != null &&
              (nearestDistance == null || distance < nearestDistance))) {
        nearest = checkpoint;
        nearestDistance = distance;
      }
    }
    return nearest;
  }

  static String _formatDistance(double metres) {
    if (metres < 1000) return '${metres.round()} m';
    return '${(metres / 1000).toStringAsFixed(1)} km';
  }

  static String _guidance(String riskLevel) =>
      switch (riskLevel.toLowerCase()) {
        'critical' || 'high' => 'Limit travel',
        _ => 'Move with caution',
      };
}

class _HomePanel extends StatelessWidget {
  const _HomePanel({required this.title, required this.child});

  final String title;
  final Widget child;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.fromLTRB(16, 17, 16, 16),
      decoration: const BoxDecoration(
        color: AppPalette.surface,
        borderRadius: BorderRadius.all(Radius.circular(24)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            title,
            style: const TextStyle(
              color: AppPalette.text,
              fontSize: 19,
              fontWeight: FontWeight.w800,
              letterSpacing: -.3,
            ),
          ),
          const SizedBox(height: 14),
          child,
        ],
      ),
    );
  }
}

class _HomeSosButton extends StatefulWidget {
  const _HomeSosButton({required this.provider});

  final SosProvider provider;

  @override
  State<_HomeSosButton> createState() => _HomeSosButtonState();
}

class _HomeSosButtonState extends State<_HomeSosButton> {
  static const _shortcutHoldDuration = Duration(milliseconds: 280);
  static const _manageSelection = 4;
  static const _shortcutDirections = <int, Offset>{
    0: Offset(0, -1),
    1: Offset(-.72, -.69),
    2: Offset(.72, -.69),
    3: Offset(-.97, -.24),
    _manageSelection: Offset(.97, -.24),
  };

  final _buttonKey = GlobalKey();
  OverlayEntry? _shortcutOverlay;
  int? _hoveredSelection;

  SosProvider get provider => widget.provider;

  void _openShortcutMenu(LongPressStartDetails details) {
    if (_shortcutOverlay != null) return;
    final box = _buttonKey.currentContext?.findRenderObject() as RenderBox?;
    if (box == null) return;

    final origin = box.localToGlobal(box.size.center(Offset.zero));
    _shortcutOverlay = OverlayEntry(
      builder: (_) => _HomeShortcutOverlay(
        origin: origin,
        shortcuts: provider.shortcuts,
        selected: _hoveredSelection,
      ),
    );
    Overlay.of(context, rootOverlay: true).insert(_shortcutOverlay!);
    HapticFeedback.mediumImpact();
  }

  void _updateShortcutSelection(LongPressMoveUpdateDetails details) {
    if (_shortcutOverlay == null) return;
    final nextSelection = _selectionFromDrag(details.offsetFromOrigin);
    if (nextSelection == _hoveredSelection) return;
    _hoveredSelection = nextSelection;
    _shortcutOverlay?.markNeedsBuild();
    if (nextSelection != null) HapticFeedback.selectionClick();
  }

  void _finishShortcutGesture(LongPressEndDetails details) {
    final selection = _hoveredSelection;
    _closeShortcutMenu();
    if (selection == null) return;

    HapticFeedback.heavyImpact();
    if (selection == _manageSelection) {
      _openShortcutManagement();
      return;
    }

    final shortcut = selection < provider.shortcuts.length
        ? provider.shortcuts[selection]
        : null;
    if (shortcut == null) {
      _openShortcutManagement(initialSlot: selection);
      return;
    }
    provider.startTrigger(
      shortcut: shortcut.name,
      notifyContacts: shortcut.notifyContacts,
      notifySafetyCircle: shortcut.notifySafetyCircle,
      useContactSettings: shortcut.useContactSettings,
      autoRecordEvidence: shortcut.autoRecordEvidence,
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

  void _closeShortcutMenu() {
    _shortcutOverlay?.remove();
    _shortcutOverlay = null;
    _hoveredSelection = null;
  }

  Future<void> _openShortcutManagement({int? initialSlot}) async {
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
      const SnackBar(content: Text('Shortcut saved on this device.')),
    );
  }

  @override
  void dispose() {
    _closeShortcutMenu();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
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
        : 'SOS';

    VoidCallback? action;
    if (!busy) {
      action = canCancel
          ? provider.cancelCountdown
          : active
          ? provider.stopActiveSos
          : provider.startTrigger;
    }

    return Semantics(
      button: true,
      label: active
          ? 'Stop SOS'
          : canCancel
          ? 'Cancel the SOS countdown'
          : 'Activate SOS',
      hint: active
          ? 'Tap to stop SOS'
          : canCancel
          ? 'Tap to cancel SOS'
          : 'Tap to send SOS or hold for 0.3 seconds to choose a shortcut',
      child: RawGestureDetector(
        behavior: HitTestBehavior.opaque,
        gestures: <Type, GestureRecognizerFactory>{
          TapGestureRecognizer:
              GestureRecognizerFactoryWithHandlers<TapGestureRecognizer>(
                () => TapGestureRecognizer(debugOwner: this),
                (recognizer) => recognizer.onTap = action,
              ),
          if (!busy && !active && !canCancel)
            LongPressGestureRecognizer:
                GestureRecognizerFactoryWithHandlers<
                  LongPressGestureRecognizer
                >(
                  () => LongPressGestureRecognizer(
                    duration: _shortcutHoldDuration,
                    debugOwner: this,
                  ),
                  (recognizer) {
                    recognizer.onLongPressStart = _openShortcutMenu;
                    recognizer.onLongPressMoveUpdate = _updateShortcutSelection;
                    recognizer.onLongPressEnd = _finishShortcutGesture;
                    recognizer.onLongPressCancel = _closeShortcutMenu;
                  },
                ),
        },
        child: KeyedSubtree(
          key: _buttonKey,
          child: MainSosActionVisual(label: label, active: active),
        ),
      ),
    );
  }
}

class _HomeShortcutOverlay extends StatelessWidget {
  const _HomeShortcutOverlay({
    required this.origin,
    required this.shortcuts,
    required this.selected,
  });

  static const _offsets = <Offset>[
    Offset(0, -170),
    Offset(-90, -126),
    Offset(90, -126),
    Offset(-124, -62),
    Offset(124, -62),
  ];

  final Offset origin;
  final List<SosShortcutItem?> shortcuts;
  final int? selected;

  @override
  Widget build(BuildContext context) {
    final screen = MediaQuery.sizeOf(context);
    final items = <Widget>[];
    for (var index = 0; index < _offsets.length; index++) {
      final shortcut = index < 4 && index < shortcuts.length
          ? shortcuts[index]
          : null;
      final isManage = index == _HomeSosButtonState._manageSelection;
      final target = origin + _offsets[index];
      final left = (target.dx - _HomeShortcutBubble.width / 2).clamp(
        6.0,
        screen.width - _HomeShortcutBubble.width - 6,
      );
      final top = (target.dy - _HomeShortcutBubble.height / 2).clamp(
        8.0,
        screen.height - _HomeShortcutBubble.height - 8,
      );
      items.add(
        Positioned(
          left: left,
          top: top,
          child: TweenAnimationBuilder<double>(
            tween: Tween(begin: 0, end: 1),
            duration: Duration(milliseconds: 180 + index * 28),
            curve: Curves.easeOutBack,
            builder: (context, value, child) => Transform.scale(
              scale: value,
              child: Opacity(opacity: value.clamp(0, 1), child: child),
            ),
            child: _HomeShortcutBubble(
              key: ValueKey(
                isManage ? 'home-manage-shortcuts' : 'home-shortcut-$index',
              ),
              label: isManage ? 'Edit' : shortcut?.name ?? 'Empty',
              icon: isManage
                  ? Icons.tune_rounded
                  : shortcut?.icon ?? Icons.add_rounded,
              color: isManage
                  ? AppPalette.primaryDark
                  : shortcut?.color ?? AppPalette.textMuted,
              selected: selected == index,
            ),
          ),
        ),
      );
    }

    return IgnorePointer(
      child: Material(
        color: Colors.black.withValues(alpha: .08),
        child: Stack(children: items),
      ),
    );
  }
}

class _HomeShortcutBubble extends StatelessWidget {
  const _HomeShortcutBubble({
    super.key,
    required this.label,
    required this.icon,
    required this.color,
    required this.selected,
  });

  final String label;
  final IconData icon;
  final Color color;
  final bool selected;

  static const width = 76.0;
  static const height = 80.0;

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      width: width,
      height: height,
      child: Column(
        children: [
          AnimatedContainer(
            duration: const Duration(milliseconds: 120),
            width: selected ? 52 : 46,
            height: selected ? 52 : 46,
            decoration: BoxDecoration(
              color: selected ? color : AppPalette.surface,
              shape: BoxShape.circle,
              border: Border.all(color: color, width: selected ? 3 : 2),
              boxShadow: const [
                BoxShadow(
                  color: Color(0x24000000),
                  blurRadius: 14,
                  offset: Offset(0, 5),
                ),
              ],
            ),
            child: Icon(icon, color: selected ? Colors.white : color, size: 23),
          ),
          const SizedBox(height: 3),
          DecoratedBox(
            decoration: BoxDecoration(
              color: AppPalette.surface.withValues(alpha: .94),
              borderRadius: BorderRadius.circular(8),
            ),
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 5, vertical: 2),
              child: Text(
                label,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                textAlign: TextAlign.center,
                style: const TextStyle(
                  color: AppPalette.text,
                  fontSize: 10,
                  height: 1.2,
                  fontWeight: FontWeight.w700,
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}
