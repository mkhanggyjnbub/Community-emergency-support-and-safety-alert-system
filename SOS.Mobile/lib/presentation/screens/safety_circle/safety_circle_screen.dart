import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../models/safety_circle_model.dart';
import '../../../providers/map_provider.dart';
import '../../../providers/credibility_provider.dart';
import '../../../providers/safety_circle_provider.dart';
import '../../../services/live_location_sharing_service.dart';
import '../../../services/location_service.dart';
import '../../components/app_page_chrome.dart';
import '../../components/main_page_header.dart';
import '../../components/display_skeleton.dart';
import '../../components/credibility_access_guard.dart';
import 'safety_circle_detail_screen.dart';
import 'safety_circle_join_screen.dart';

class SafetyCircleScreen extends StatefulWidget {
  const SafetyCircleScreen({super.key});

  @override
  State<SafetyCircleScreen> createState() => _SafetyCircleScreenState();
}

class _SafetyCircleScreenState extends State<SafetyCircleScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) {
        context.read<SafetyCircleProvider>().load();
        context.read<CredibilityProvider?>()?.fetchAccessStatus();
      }
    });
  }

  Future<void> _chooseDuration(LiveLocationSharingService sharing) async {
    if (!await ensureCredibilityFeatureAccess(
      context,
      'SAFETY_CIRCLE_MANAGE',
      action: 'enable Safety Circle location sharing',
    )) {
      return;
    }
    if (!mounted) return;
    if (!await _ensureSharingPermission(sharing)) return;
    if (!mounted) return;
    final duration = await showModalBottomSheet<String>(
      context: context,
      builder: (context) => SafeArea(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const ListTile(title: Text('Share my location for')),
            for (final (value, label) in [
              ('15m', '15 minutes'),
              ('1h', '1 hour'),
              ('8h', '8 hours'),
              ('untilStopped', 'Until stopped'),
            ])
              ListTile(
                title: Text(label),
                onTap: () => Navigator.pop(context, value),
              ),
          ],
        ),
      ),
    );
    if (duration != null) await sharing.start(duration);
  }

  Future<bool> _ensureSharingPermission(
    LiveLocationSharingService sharing,
  ) async {
    try {
      await sharing.ensureSharingPermission();
      return true;
    } on LocationPermissionSettingsRequired catch (error) {
      if (!mounted) return false;
      final open = await showDialog<bool>(
        context: context,
        builder: (dialog) => AlertDialog(
          title: const Text('Allow background location'),
          content: Text(
            '${error.message}\n\nChoose Location → Allow all the time, then return and try again.',
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(dialog, false),
              child: const Text('Not now'),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(dialog, true),
              child: const Text('Open settings'),
            ),
          ],
        ),
      );
      if (open == true && mounted) {
        final opened = await sharing.openLocationPermissionSettings();
        if (!opened && mounted) {
          ScaffoldMessenger.of(context).showSnackBar(
            const SnackBar(content: Text('Could not open location settings.')),
          );
        }
      }
      return false;
    } catch (error) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text(
              error is StateError
                  ? error.message.toString()
                  : 'Could not check location permission.',
            ),
          ),
        );
      }
      return false;
    }
  }

  Future<void> _openDetail({bool own = false, String? circleId}) async {
    await Navigator.push<void>(
      context,
      MaterialPageRoute<void>(
        builder: (_) => SafetyCircleDetailScreen(own: own, circleId: circleId),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppPalette.ground,
      appBar: MainPageHeader(
        title: 'Safety Circle',
        leading: BackButton(onPressed: () => Navigator.maybePop(context)),
      ),
      body:
          Consumer3<
            SafetyCircleProvider,
            LiveLocationSharingService,
            MapProvider
          >(
            builder: (context, circles, sharing, map, _) => RefreshIndicator(
              onRefresh: () => circles.load(force: true),
              child: ListView(
                physics: const AlwaysScrollableScrollPhysics(),
                padding: const EdgeInsets.all(16),
                children: [
                  FilledButton.icon(
                    onPressed: () async {
                      if (!await ensureCredibilityFeatureAccess(
                        context,
                        'SAFETY_CIRCLE_MANAGE',
                        action: 'request to join a Safety Circle',
                      )) {
                        return;
                      }
                      if (!context.mounted) return;
                      await Navigator.push(
                        context,
                        MaterialPageRoute<void>(
                          builder: (_) => const SafetyCircleJoinScreen(),
                        ),
                      );
                    },
                    icon: const Icon(Icons.qr_code_scanner),
                    label: const Text('Join a Circle by QR or code'),
                  ),
                  const SizedBox(height: 16),
                  const AppSectionHeader(title: 'My Safety Circle'),
                  const SizedBox(height: 8),
                  if (circles.ownCircle case final ownCircle?)
                    SwitchListTile(
                      contentPadding: EdgeInsets.zero,
                      title: const Text('Show members on map'),
                      value: map.isCircleVisible(ownCircle.id),
                      onChanged: (value) =>
                          map.setCircleVisible(ownCircle.id, value),
                    ),
                  if (circles.loading && circles.ownCircle == null)
                    const DisplaySkeleton()
                  else if (circles.ownCircle case final circle?)
                    _ownCard(circle, sharing)
                  else
                    Card(
                      child: Padding(
                        padding: const EdgeInsets.all(16),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              circles.error ??
                                  'Your Safety Circle is unavailable.',
                            ),
                            if (circles.error != null)
                              TextButton(
                                onPressed: circles.load,
                                child: const Text('Try again'),
                              ),
                          ],
                        ),
                      ),
                    ),
                  const SizedBox(height: 22),
                  const AppSectionHeader(title: 'Other Safety Circles'),
                  const SizedBox(height: 8),
                  if (circles.memberships.isEmpty &&
                      !circles.loading &&
                      circles.error == null)
                    const Card(
                      child: Padding(
                        padding: EdgeInsets.all(16),
                        child: Text(
                          'You have not joined another Safety Circle.',
                        ),
                      ),
                    ),
                  for (final membership in circles.memberships)
                    _memberCard(circles, map, membership),
                  if (circles.ownCircle != null && circles.error != null)
                    Padding(
                      padding: const EdgeInsets.all(8),
                      child: Text(
                        circles.error!,
                        style: const TextStyle(color: Colors.redAccent),
                      ),
                    ),
                ],
              ),
            ),
          ),
    );
  }

  Widget _ownCard(OwnSafetyCircle circle, LiveLocationSharingService sharing) {
    final active = sharing.status.active;
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            ListTile(
              contentPadding: EdgeInsets.zero,
              title: Text(
                circle.owner.name,
                style: Theme.of(context).textTheme.titleLarge,
              ),
              subtitle: Text('${circle.members.length} members'),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => _openDetail(own: true),
            ),
            const Divider(),
            Text(
              active ? '🟢 Sharing your location' : 'Location sharing is off',
            ),
            if (sharing.status.lastCapturedAt case final updated?)
              Text('Last updated ${updated.toLocal()}'),
            if (sharing.error case final message?)
              Text(message, style: const TextStyle(color: Colors.redAccent)),
            const SizedBox(height: 12),
            SizedBox(
              width: double.infinity,
              child: FilledButton.icon(
                icon: Icon(
                  active ? Icons.stop_circle_outlined : Icons.my_location,
                ),
                label: Text(
                  sharing.busy
                      ? 'Please wait…'
                      : active
                      ? 'Stop sharing'
                      : 'Share my location',
                ),
                onPressed: sharing.busy
                    ? null
                    : () => active ? sharing.stop() : _chooseDuration(sharing),
              ),
            ),
            const SizedBox(height: 8),
            SizedBox(
              width: double.infinity,
              child: FilledButton.icon(
                onPressed: () async {
                  if (!await ensureCredibilityFeatureAccess(
                    context,
                    'SAFETY_CIRCLE_MANAGE',
                    action: 'add Safety Circle members',
                  )) {
                    return;
                  }
                  if (!mounted) return;
                  await Navigator.push(
                    context,
                    MaterialPageRoute<void>(
                      builder: (_) =>
                          const SafetyCircleJoinScreen(addMember: true),
                    ),
                  );
                },
                icon: const Icon(Icons.person_add_alt),
                label: const Text('Add member'),
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _memberCard(
    SafetyCircleProvider circles,
    MapProvider map,
    SafetyCircleMembership membership,
  ) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            ListTile(
              contentPadding: EdgeInsets.zero,
              title: Text(
                '${membership.members.length} members',
                style: Theme.of(context).textTheme.titleMedium,
              ),
              subtitle: Text('Owned by ${membership.ownerName}'),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => _openDetail(circleId: membership.id),
            ),
            if (membership.status == 'accepted')
              Column(
                children: [
                  SwitchListTile(
                    contentPadding: EdgeInsets.zero,
                    title: const Text('Share location with this circle'),
                    value: membership.consent,
                    onChanged:
                        !circles.verified ||
                            circles.busy ||
                            circles.consentPending(membership.id)
                        ? null
                        : (value) async {
                            final sharing = context
                                .read<LiveLocationSharingService>();
                            if (value &&
                                !await ensureCredibilityFeatureAccess(
                                  context,
                                  'SAFETY_CIRCLE_MANAGE',
                                  action:
                                      'enable location sharing with this Safety Circle',
                                )) {
                              return;
                            }
                            if (value &&
                                !await _ensureSharingPermission(sharing)) {
                              return;
                            }
                            if (!mounted) return;
                            await circles.changeConsent(membership.id, value);
                          },
                  ),
                  SwitchListTile(
                    contentPadding: EdgeInsets.zero,
                    title: const Text('Show members on map'),
                    value: map.isCircleVisible(membership.id),
                    onChanged: (value) =>
                        map.setCircleVisible(membership.id, value),
                  ),
                ],
              ),
          ],
        ),
      ),
    );
  }
}
