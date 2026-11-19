import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../models/checkpoint_model.dart';
import '../../../providers/map_provider.dart';
import '../../components/main_bottom_navigation.dart';
import '../../components/main_tabs.dart';
import '../../components/notification_bell.dart';
import '../evidence/evidence_management_screen.dart';

class HomeScreen extends StatelessWidget {
  const HomeScreen({super.key, this.guestMode = false, this.onSignIn});

  final bool guestMode;
  final VoidCallback? onSignIn;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: HomePalette.ground,
      appBar: guestMode
          ? AppBar(
              flexibleSpace: const AppHeaderBackground(),
              backgroundColor: AppPalette.headerStart,
              foregroundColor: Colors.white,
              surfaceTintColor: Colors.transparent,
              title: const Text(
                'Community SOS',
                style: TextStyle(
                  color: Colors.white,
                  fontWeight: FontWeight.w800,
                ),
              ),
              actions: [
                TextButton(
                  onPressed: onSignIn,
                  style: TextButton.styleFrom(foregroundColor: Colors.white),
                  child: const Text('Sign in'),
                ),
              ],
            )
          : const _HomeHeader(),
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
                  _SafetyHero(
                    onOpenCircle: guestMode
                        ? (onSignIn ?? () {})
                        : () => Navigator.pushNamed(
                            context,
                            AppRoutes.safetyCircle,
                          ),
                  ),
                  if (guestMode)
                    const Padding(
                      padding: EdgeInsets.symmetric(vertical: 16),
                      child: Text(
                        'Guest mode: emergency numbers and basic safety information. Sign in to use SOS, your profile and community features.',
                      ),
                    ),
                  const SizedBox(height: 16),
                  const _EmergencyNumbersSection(),
                  const SizedBox(height: 16),
                  if (!guestMode)
                    _QuickActionsSection(
                      onEvidence: () => Navigator.of(context).push(
                        MaterialPageRoute<void>(
                          builder: (_) => const EvidenceManagementScreen(),
                        ),
                      ),
                      onRescue: () =>
                          Navigator.pushNamed(context, AppRoutes.rescue),
                      onSosStatus: () =>
                          Navigator.pushNamed(context, AppRoutes.sosTracking),
                      onCircle: () =>
                          Navigator.pushNamed(context, AppRoutes.safetyCircle),
                    ),
                  const SizedBox(height: 12),
                  if (!guestMode)
                    _NearbyDangerCard(onTap: () => _openTab(context, 2)),
                ],
              ),
            ),
          ),
        ),
      ),
      bottomNavigationBar: guestMode
          ? null
          : const MainBottomNavigation(selectedIndex: 0),
    );
  }

  static void _openTab(BuildContext context, int index) {
    final tabs = MainTabScope.maybeOf(context);
    if (tabs != null) {
      tabs.select(index);
      return;
    }
    Navigator.pushNamed(context, AppRoutes.map);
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
      flexibleSpace: const AppHeaderBackground(),
      backgroundColor: AppPalette.headerStart,
      foregroundColor: Colors.white,
      surfaceTintColor: Colors.transparent,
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
              style: TextStyle(
                color: Colors.white,
                fontSize: 23,
                fontWeight: FontWeight.w800,
              ),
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
        color: HomePalette.primary,
        borderRadius: BorderRadius.all(Radius.circular(15)),
      ),
      child: const Icon(
        Icons.verified_user_rounded,
        color: HomePalette.primaryDark,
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
        color: HomePalette.primaryGradientMiddle,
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
                        color: HomePalette.primaryDark,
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
                        color: HomePalette.primaryDark,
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
                        backgroundColor: HomePalette.primaryDark,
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
      child: LayoutBuilder(
        builder: (context, constraints) {
          const spacing = 6.0;
          const minimumTileWidth = 82.0;
          final availableTileWidth =
              (constraints.maxWidth - spacing * (_numbers.length - 1)) /
              _numbers.length;
          final tileWidth = availableTileWidth < minimumTileWidth
              ? minimumTileWidth
              : availableTileWidth;

          return SizedBox(
            height: 116,
            child: SingleChildScrollView(
              scrollDirection: Axis.horizontal,
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  for (var index = 0; index < _numbers.length; index++) ...[
                    if (index > 0) const SizedBox(width: spacing),
                    SizedBox(
                      width: tileWidth,
                      child: _EmergencyNumberTile(
                        number: _numbers[index],
                        onTap: () => _showNumber(context, _numbers[index]),
                      ),
                    ),
                  ],
                ],
              ),
            ),
          );
        },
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
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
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
                  Text(
                    number.number,
                    style: const TextStyle(
                      color: HomePalette.text,
                      fontSize: 20,
                      height: 1,
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                  Text(
                    number.label,
                    textAlign: TextAlign.center,
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(
                      color: HomePalette.textMuted,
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
    required this.onSosStatus,
    required this.onCircle,
  });

  final VoidCallback onEvidence;
  final VoidCallback onRescue;
  final VoidCallback onSosStatus;
  final VoidCallback onCircle;

  @override
  Widget build(BuildContext context) {
    return _HomePanel(
      title: 'Quick actions',
      child: Column(
        children: [
          Row(
            children: [
              Expanded(
                child: _QuickActionTile(
                  key: const ValueKey('quick-action-evidence'),
                  title: 'Evidence',
                  icon: Icons.description_outlined,
                  iconKey: const ValueKey('quick-action-evidence-icon'),
                  iconColor: const Color(0xFF1F3A14),
                  backgroundColor: const Color(0xFFF7FBF3),
                  onTap: onEvidence,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: _QuickActionTile(
                  key: const ValueKey('quick-action-rescue'),
                  title: 'Rescue',
                  icon: Icons.volunteer_activism_rounded,
                  iconKey: const ValueKey('quick-action-rescue-icon'),
                  iconColor: const Color(0xFF1F3A14),
                  backgroundColor: const Color(0xFFF7FBF3),
                  onTap: onRescue,
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          Row(
            children: [
              Expanded(
                child: _QuickActionTile(
                  key: const ValueKey('quick-action-sos-status'),
                  title: 'SOS Tracking',
                  icon: Icons.track_changes_rounded,
                  iconKey: const ValueKey('quick-action-sos-status-icon'),
                  iconColor: const Color(0xFF1F3A14),
                  backgroundColor: const Color(0xFFF7FBF3),
                  onTap: onSosStatus,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: _QuickActionTile(
                  key: const ValueKey('quick-action-circle'),
                  title: 'Circle',
                  icon: Icons.people_outline_rounded,
                  iconKey: const ValueKey('quick-action-circle-icon'),
                  iconColor: const Color(0xFF1F3A14),
                  backgroundColor: const Color(0xFFF7FBF3),
                  onTap: onCircle,
                ),
              ),
            ],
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
      width: double.infinity,
      height: 78,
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
                    color: HomePalette.text,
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
        color: HomePalette.surface,
        borderRadius: BorderRadius.all(Radius.circular(24)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            title,
            style: const TextStyle(
              color: HomePalette.text,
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
