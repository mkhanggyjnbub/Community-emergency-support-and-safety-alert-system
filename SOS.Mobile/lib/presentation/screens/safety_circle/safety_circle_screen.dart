import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../models/safety_circle_model.dart';
import '../../../providers/safety_circle_provider.dart';
import '../../../services/live_location_sharing_service.dart';
import '../../components/main_bottom_navigation.dart';
import 'safety_circle_detail_screen.dart';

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
      if (mounted) context.read<SafetyCircleProvider>().load();
    });
  }

  Future<void> _chooseDuration(LiveLocationSharingService sharing) async {
    final duration = await showModalBottomSheet<String>(
      context: context,
      builder: (context) => SafeArea(child: Column(mainAxisSize: MainAxisSize.min,
        children: [
          const ListTile(title: Text('Share my location for')),
          for (final (value, label) in [
            ('15m', '15 minutes'), ('1h', '1 hour'),
            ('8h', '8 hours'), ('untilStopped', 'Until stopped')
          ]) ListTile(title: Text(label), onTap: () => Navigator.pop(context, value)),
        ],
      )),
    );
    if (duration != null) await sharing.start(duration);
  }

  void _openDetail({bool own = false, String? circleId}) {
    Navigator.push(context, MaterialPageRoute<void>(
      builder: (_) => SafetyCircleDetailScreen(own: own, circleId: circleId),
    ));
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: const Color(0xFFF6F9F8),
      appBar: AppBar(title: const Text('Safety Circle')),
      body: Consumer2<SafetyCircleProvider, LiveLocationSharingService>(
        builder: (context, circles, sharing, _) => RefreshIndicator(
          onRefresh: circles.load,
          child: ListView(padding: const EdgeInsets.all(16), children: [
            const Text('MY SAFETY CIRCLE', style: TextStyle(fontWeight: FontWeight.bold)),
            const SizedBox(height: 8),
            if (circles.loading && circles.ownCircle == null)
              const Center(child: Padding(padding: EdgeInsets.all(24),
                child: CircularProgressIndicator()))
            else if (circles.ownCircle case final circle?)
              _ownCard(circle, sharing)
            else
              Card(child: Padding(padding: const EdgeInsets.all(16),
                child: Text(circles.error ?? 'Your Safety Circle is unavailable.'))),
            const SizedBox(height: 22),
            const Text('OTHER SAFETY CIRCLES', style: TextStyle(fontWeight: FontWeight.bold)),
            const SizedBox(height: 8),
            if (circles.memberships.isEmpty)
              const Card(child: Padding(padding: EdgeInsets.all(16),
                child: Text('You have not joined another Safety Circle.'))),
            for (final membership in circles.memberships)
              _memberCard(circles, membership),
            if (circles.error case final message?)
              Padding(padding: const EdgeInsets.all(8), child: Text(message,
                style: const TextStyle(color: Colors.redAccent))),
          ]),
        ),
      ),
      bottomNavigationBar: const MainBottomNavigation(selectedIndex: 3),
    );
  }

  Widget _ownCard(OwnSafetyCircle circle, LiveLocationSharingService sharing) {
    final active = sharing.status.active;
    return Card(child: Padding(padding: const EdgeInsets.all(16), child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        ListTile(contentPadding: EdgeInsets.zero,
          title: Text(circle.name, style: Theme.of(context).textTheme.titleLarge),
          subtitle: Text('Owned by ${circle.owner.name} · ${circle.members.length} members'),
          trailing: const Icon(Icons.chevron_right),
          onTap: () => _openDetail(own: true)),
        const Divider(),
        Text(active ? '🟢 Sharing your location' : 'Location sharing is off'),
        if (sharing.status.lastCapturedAt case final updated?)
          Text('Last updated ${updated.toLocal()}'),
        if (sharing.error case final message?)
          Text(message, style: const TextStyle(color: Colors.redAccent)),
        const SizedBox(height: 12),
        FilledButton.icon(
          icon: Icon(active ? Icons.stop_circle_outlined : Icons.my_location),
          label: Text(sharing.busy ? 'Please wait…' : active ? 'Stop sharing' : 'Share my location'),
          onPressed: sharing.busy ? null : () => active ? sharing.stop() : _chooseDuration(sharing),
        ),
        TextButton.icon(onPressed: () => _openDetail(own: true),
          icon: const Icon(Icons.person_add_alt), label: const Text('Add member')),
      ],
    )));
  }

  Widget _memberCard(SafetyCircleProvider circles, SafetyCircleMembership membership) {
    return Card(child: Padding(padding: const EdgeInsets.all(16), child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        ListTile(contentPadding: EdgeInsets.zero,
          title: Text(membership.name, style: Theme.of(context).textTheme.titleMedium),
          subtitle: Text('Owned by ${membership.ownerName} · ${membership.status}'),
          trailing: const Icon(Icons.chevron_right),
          onTap: () => _openDetail(circleId: membership.id)),
        if (membership.status == 'accepted')
          SwitchListTile(contentPadding: EdgeInsets.zero,
            title: const Text('Share location with this circle'),
            value: membership.consent,
            onChanged: circles.consentPending(membership.id) ? null :
              (value) => circles.changeConsent(membership.id, value)),
        Text('${membership.members.length} members'),
      ],
    )));
  }
}
