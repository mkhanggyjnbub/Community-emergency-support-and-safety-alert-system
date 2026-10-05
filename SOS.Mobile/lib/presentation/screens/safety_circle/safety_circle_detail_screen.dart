import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';

import '../../../providers/safety_circle_provider.dart';
import '../../../services/live_location_sharing_service.dart';

class SafetyCircleDetailScreen extends StatelessWidget {
  const SafetyCircleDetailScreen({required this.own, this.circleId, super.key});

  final bool own;
  final String? circleId;

  @override
  Widget build(BuildContext context) {
    return Consumer<SafetyCircleProvider>(builder: (context, circles, _) {
      final ownCircle = own ? circles.ownCircle : null;
      final matches = circles.memberships.where((item) => item.id == circleId);
      final membership = matches.isEmpty ? null : matches.first;
      if (ownCircle == null && membership == null) {
        return const Scaffold(body: Center(child: Text('Safety Circle unavailable.')));
      }
      return Scaffold(
        appBar: AppBar(title: Text(ownCircle?.name ?? membership!.name)),
        body: ListView(padding: const EdgeInsets.all(16), children: [
          Card(child: Padding(padding: const EdgeInsets.all(16), child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(ownCircle?.name ?? membership!.name,
                style: Theme.of(context).textTheme.titleLarge),
              const SizedBox(height: 8),
              Text('Owned by ${ownCircle?.owner.name ?? membership!.ownerName}'),
              if (ownCircle != null) ...[
                const SizedBox(height: 8),
                Consumer<LiveLocationSharingService>(builder: (_, sharing, _) => Text(
                  sharing.status.active ? '🟢 Sharing your location' : 'Location sharing is off')),
                const SizedBox(height: 8),
                FilledButton.icon(
                  onPressed: () => _showInviteCode(context, ownCircle.connectionCode),
                  icon: const Icon(Icons.person_add_alt),
                  label: const Text('Add member'),
                ),
              ] else if (membership!.status == 'accepted')
                SwitchListTile(contentPadding: EdgeInsets.zero,
                  title: const Text('Share location with this circle'),
                  value: membership.consent,
                  onChanged: circles.consentPending(membership.id) ? null :
                    (value) => circles.changeConsent(membership.id, value)),
            ],
          ))),
          const SizedBox(height: 16),
          Text('Members', style: Theme.of(context).textTheme.titleMedium),
          for (final person in ownCircle?.members ?? membership!.members)
            ListTile(leading: const CircleAvatar(child: Icon(Icons.person_outline)),
              title: Text(person.name),
              subtitle: ownCircle == null ? null : Text(person.status)),
        ]),
      );
    });
  }

  void _showInviteCode(BuildContext context, String code) {
    showDialog<void>(context: context, builder: (context) => AlertDialog(
      title: const Text('Invite a member'),
      content: Text('Ask them to join with your connection code: $code'),
      actions: [
        TextButton(onPressed: () async {
          await Clipboard.setData(ClipboardData(text: code));
          if (context.mounted) Navigator.pop(context);
        }, child: const Text('Copy code')),
        TextButton(onPressed: () => Navigator.pop(context), child: const Text('Close')),
      ],
    ));
  }
}
