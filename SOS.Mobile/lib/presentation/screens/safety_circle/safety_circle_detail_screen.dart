import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../providers/map_provider.dart';
import '../../../providers/safety_circle_provider.dart';
import '../../../models/safety_circle_model.dart';
import '../../../services/live_location_sharing_service.dart';
import '../../components/notification_bell.dart';
import 'safety_circle_join_screen.dart';

class SafetyCircleDetailScreen extends StatelessWidget {
  const SafetyCircleDetailScreen({required this.own, this.circleId, super.key});

  final bool own;
  final String? circleId;

  @override
  Widget build(BuildContext context) {
    return Consumer<SafetyCircleProvider>(
      builder: (context, circles, _) {
        final ownCircle = own ? circles.ownCircle : null;
        final matches = circles.memberships.where(
          (item) => item.id == circleId,
        );
        final membership = matches.isEmpty ? null : matches.first;
        if (ownCircle == null && membership == null) {
          return const Scaffold(
            body: Center(child: Text('Safety Circle unavailable.')),
          );
        }
        return Scaffold(
          appBar: AppBar(
            title: Text(ownCircle?.name ?? membership!.name),
            actions: const [NotificationBell()],
          ),
          body: ListView(
            padding: const EdgeInsets.all(16),
            children: [
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        ownCircle?.name ?? membership!.name,
                        style: Theme.of(context).textTheme.titleLarge,
                      ),
                      const SizedBox(height: 8),
                      Text(
                        'Owned by ${ownCircle?.owner.name ?? membership!.ownerName}',
                      ),
                      if (ownCircle != null) ...[
                        const SizedBox(height: 8),
                        Consumer<LiveLocationSharingService>(
                          builder: (_, sharing, _) => Text(
                            sharing.status.active
                                ? '🟢 Sharing your location'
                                : 'Location sharing is off',
                          ),
                        ),
                        const SizedBox(height: 8),
                        FilledButton.icon(
                          onPressed: () => Navigator.push(
                            context,
                            MaterialPageRoute<void>(
                              builder: (_) => const SafetyCircleJoinScreen(),
                            ),
                          ),
                          icon: const Icon(Icons.person_add_alt),
                          label: const Text('Add member'),
                        ),
                      ] else if (membership!.status == 'accepted')
                        SwitchListTile(
                          contentPadding: EdgeInsets.zero,
                          title: const Text('Share location with this circle'),
                          value: membership.consent,
                          onChanged: circles.consentPending(membership.id)
                              ? null
                              : (value) =>
                                    circles.changeConsent(membership.id, value),
                        ),
                    ],
                  ),
                ),
              ),
              const SizedBox(height: 16),
              Text('Members', style: Theme.of(context).textTheme.titleMedium),
              TextButton.icon(
                onPressed: () async {
                  await context.read<MapProvider>().setCircleLocationsEnabled(
                    true,
                  );
                  if (context.mounted) Navigator.pop(context, true);
                },
                icon: const Icon(Icons.map_outlined),
                label: const Text('View shared member locations'),
              ),
              if ((ownCircle?.members ?? membership!.members).isEmpty)
                const Padding(
                  padding: EdgeInsets.all(12),
                  child: Text('No members in this Circle yet.'),
                ),
              for (final person
                  in ownCircle?.members ??
                      (circles.verified
                          ? membership!.members
                          : <CirclePerson>[]))
                ListTile(
                  leading: CircleAvatar(
                    backgroundImage: person.avatarUrl?.isNotEmpty == true
                        ? NetworkImage(person.avatarUrl!)
                        : null,
                    child: person.avatarUrl?.isNotEmpty == true
                        ? null
                        : const Icon(Icons.person_outline),
                  ),
                  title: Text(person.displayName),
                  subtitle: ownCircle == null
                      ? null
                      : Text(
                          circles.verified
                              ? '${person.name} · ${person.status} · location ${person.locationSharingConsent ? 'on' : 'off'}'
                              : '${person.name} · saved membership; sharing unverified',
                        ),
                  trailing: ownCircle != null && person.memberId != null
                      ? PopupMenuButton<String>(
                          enabled: !circles.busy && circles.verified,
                          onSelected: (action) =>
                              _memberAction(context, circles, person, action),
                          itemBuilder: (_) => person.status == 'invited'
                              ? const [
                                  PopupMenuItem(
                                    value: 'approve',
                                    child: Text('Approve request'),
                                  ),
                                  PopupMenuItem(
                                    value: 'decline',
                                    child: Text('Decline request'),
                                  ),
                                ]
                              : const [
                                  PopupMenuItem(
                                    value: 'name',
                                    child: Text('Edit display name'),
                                  ),
                                  PopupMenuItem(
                                    value: 'delete',
                                    child: Text('Remove member'),
                                  ),
                                ],
                        )
                      : null,
                ),
            ],
          ),
        );
      },
    );
  }

  Future<void> _memberAction(
    BuildContext context,
    SafetyCircleProvider circles,
    CirclePerson person,
    String action,
  ) async {
    final memberId = person.memberId!;
    try {
      if (action == 'name') {
        final controller = TextEditingController(
          text: person.evocativeName ?? person.name,
        );
        final name = await showDialog<String>(
          context: context,
          builder: (dialog) => AlertDialog(
            title: const Text('Display name'),
            content: TextField(
              controller: controller,
              maxLength: 50,
              decoration: const InputDecoration(labelText: 'Name'),
            ),
            actions: [
              TextButton(
                onPressed: () => Navigator.pop(dialog),
                child: const Text('Cancel'),
              ),
              FilledButton(
                onPressed: () => Navigator.pop(dialog, controller.text.trim()),
                child: const Text('Save'),
              ),
            ],
          ),
        );
        controller.dispose();
        if (name == null) return;
        if (name.isEmpty) throw ArgumentError('Enter a display name.');
        await circles.updateName(memberId, name);
      } else {
        final confirmed = await showDialog<bool>(
          context: context,
          builder: (dialog) => AlertDialog(
            title: Text(
              action == 'delete'
                  ? 'Remove member?'
                  : action == 'approve'
                  ? 'Approve request?'
                  : 'Decline request?',
            ),
            content: Text(person.name),
            actions: [
              TextButton(
                onPressed: () => Navigator.pop(dialog, false),
                child: const Text('Cancel'),
              ),
              FilledButton(
                onPressed: () => Navigator.pop(dialog, true),
                child: const Text('Confirm'),
              ),
            ],
          ),
        );
        if (confirmed != true) return;
        if (action == 'delete') {
          await circles.deleteMember(memberId);
        } else {
          await circles.reviewRequest(memberId, action == 'approve');
        }
      }
      if (context.mounted) {
        ScaffoldMessenger.of(
          context,
        ).showSnackBar(const SnackBar(content: Text('Safety Circle updated.')));
      }
    } catch (failure) {
      if (context.mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text(
              failure is ArgumentError
                  ? 'Enter a display name.'
                  : circles.error ??
                        'Unable to update Safety Circle. Please try again.',
            ),
          ),
        );
      }
    }
  }
}
