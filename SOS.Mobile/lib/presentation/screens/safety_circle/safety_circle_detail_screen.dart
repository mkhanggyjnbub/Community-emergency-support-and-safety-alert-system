import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../models/safety_circle_model.dart';
import '../../../providers/safety_circle_provider.dart';
import '../../components/credibility_access_guard.dart';
import '../../components/notification_bell.dart';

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
        final members = ownCircle?.members ?? membership!.members;
        return Scaffold(
          appBar: AppBar(
            flexibleSpace: const AppHeaderBackground(),
            title: Text(
              ownCircle != null ? 'My Safety Circle' : 'Circle details',
            ),
            actions: const [NotificationBell()],
          ),
          body: ListView(
            padding: const EdgeInsets.all(16),
            children: [
              if (membership != null) ...[
                Card(
                  child: Column(
                    children: [
                      ListTile(
                        title: Text(
                          '${members.length} members',
                          style: Theme.of(context).textTheme.titleMedium,
                        ),
                      ),
                      ListTile(
                        leading: CircleAvatar(
                          backgroundImage:
                              membership.ownerAvatarUrl?.isNotEmpty == true
                              ? NetworkImage(membership.ownerAvatarUrl!)
                              : null,
                          child: membership.ownerAvatarUrl?.isNotEmpty == true
                              ? null
                              : const Icon(Icons.person_outline),
                        ),
                        title: Text(membership.ownerName),
                        subtitle: const Text('Circle owner'),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: () => _showMemberProfile(
                          context,
                          CirclePerson(
                            id: 'owner:${membership.id}',
                            name: membership.ownerName,
                            status: 'owner',
                            userType: membership.ownerUserType,
                            phoneNumber: membership.ownerPhoneNumber,
                            dateOfBirth: membership.ownerDateOfBirth,
                            gender: membership.ownerGender,
                            address: membership.ownerAddress,
                            avatarUrl: membership.ownerAvatarUrl,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 16),
              ],
              Text('Members', style: Theme.of(context).textTheme.titleMedium),
              if (members.isEmpty)
                const Padding(
                  padding: EdgeInsets.all(12),
                  child: Text('No members in this Circle yet.'),
                ),
              for (final person in members)
                Card(
                  margin: const EdgeInsets.only(top: 12),
                  elevation: 0,
                  clipBehavior: Clip.antiAlias,
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(16),
                    side: BorderSide(
                      color: Theme.of(context).colorScheme.outlineVariant,
                    ),
                  ),
                  child: ListTile(
                    contentPadding: const EdgeInsets.symmetric(
                      horizontal: 16,
                      vertical: 8,
                    ),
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
                    onTap: () => _showMemberProfile(context, person),
                    trailing: ownCircle != null && person.memberId != null
                        ? PopupMenuButton<String>(
                            enabled: !circles.busy,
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
                                      child: Text('Edit name'),
                                    ),
                                    PopupMenuItem(
                                      value: 'delete',
                                      child: Text('Delete'),
                                    ),
                                  ],
                          )
                        : null,
                  ),
                ),
            ],
          ),
        );
      },
    );
  }

  Future<void> _showMemberProfile(BuildContext context, CirclePerson person) =>
      showModalBottomSheet<void>(
        context: context,
        isScrollControlled: true,
        showDragHandle: true,
        builder: (sheetContext) => SafeArea(
          child: ListTileTheme(
            data: const ListTileThemeData(
              dense: true,
              contentPadding: EdgeInsets.symmetric(horizontal: 4),
              minVerticalPadding: 2,
              visualDensity: VisualDensity(vertical: -3),
            ),
            child: ListView(
              shrinkWrap: true,
              padding: const EdgeInsets.fromLTRB(16, 0, 16, 12),
              children: [
                Text(
                  'Member profile',
                  style: Theme.of(context).textTheme.headlineSmall,
                ),
                const SizedBox(height: 12),
                ListTile(
                  leading: CircleAvatar(
                    backgroundImage: person.avatarUrl?.isNotEmpty == true
                        ? NetworkImage(person.avatarUrl!)
                        : null,
                    child: person.avatarUrl?.isNotEmpty == true
                        ? null
                        : const Icon(Icons.person_outline),
                  ),
                  title: Text(person.name),
                  subtitle: Text(
                    person.status == 'owner'
                        ? 'Circle owner'
                        : person.status == 'invited'
                        ? 'Join request pending'
                        : 'Safety Circle member',
                  ),
                ),
                const Divider(),
                ListTile(
                  leading: const Icon(Icons.person_outline),
                  title: const Text('Full name'),
                  subtitle: Text(person.name),
                ),
                if (person.userType.isNotEmpty)
                  ListTile(
                    leading: const Icon(Icons.account_circle_outlined),
                    title: const Text('Account type'),
                    subtitle: Text(person.userType),
                  ),
                ListTile(
                  leading: const Icon(Icons.cake_outlined),
                  title: const Text('Date of birth'),
                  subtitle: Text(
                    person.dateOfBirth?.isNotEmpty == true
                        ? _formatDateOfBirth(person.dateOfBirth!)
                        : 'Not provided',
                  ),
                ),
                ListTile(
                  leading: const Icon(Icons.phone_outlined),
                  title: const Text('Phone number'),
                  subtitle: Text(_profileValue(person.phoneNumber)),
                ),
                ListTile(
                  leading: const Icon(Icons.wc_outlined),
                  title: const Text('Gender'),
                  subtitle: Text(_profileValue(person.gender)),
                ),
                ListTile(
                  leading: const Icon(Icons.home_outlined),
                  title: const Text('Address'),
                  subtitle: Text(_profileValue(person.address)),
                ),
                if (person.evocativeName?.isNotEmpty == true &&
                    person.evocativeName != person.name)
                  ListTile(
                    leading: const Icon(Icons.badge_outlined),
                    title: const Text('Display name'),
                    subtitle: Text(person.evocativeName!),
                  ),
                if (person.status != 'owner' && person.status.isNotEmpty)
                  ListTile(
                    leading: const Icon(Icons.verified_user_outlined),
                    title: const Text('Membership status'),
                    subtitle: Text(
                      person.status == 'accepted' ? 'Accepted' : person.status,
                    ),
                  ),
                if (person.memberId != null && person.status == 'accepted')
                  ListTile(
                    leading: const Icon(Icons.location_on_outlined),
                    title: const Text('Location sharing consent'),
                    subtitle: Text(
                      person.locationSharingConsent ? 'On' : 'Off',
                    ),
                  ),
              ],
            ),
          ),
        ),
      );

  String _formatDateOfBirth(String value) {
    final date = DateTime.tryParse(value);
    if (date == null) return value;
    final day = date.day.toString().padLeft(2, '0');
    final month = date.month.toString().padLeft(2, '0');
    return '$day/$month/${date.year}';
  }

  String _profileValue(String? value) =>
      value?.trim().isNotEmpty == true ? value!.trim() : 'Not provided';

  Future<void> _memberAction(
    BuildContext context,
    SafetyCircleProvider circles,
    CirclePerson person,
    String action,
  ) async {
    if (!await ensureCredibilityFeatureAccess(
      context,
      'SAFETY_CIRCLE_MANAGE',
      action: switch (action) {
        'name' => 'rename Safety Circle members',
        'delete' => 'remove Safety Circle members',
        _ => 'review Safety Circle join requests',
      },
    )) {
      return;
    }
    if (!context.mounted) return;
    final memberId = person.memberId!;
    try {
      if (action == 'name') {
        var pendingName = person.evocativeName ?? person.name;
        final name = await showDialog<String>(
          context: context,
          builder: (dialog) => AlertDialog(
            title: const Text('Display name'),
            content: TextFormField(
              initialValue: pendingName,
              autofocus: true,
              maxLength: 50,
              onChanged: (value) => pendingName = value,
              decoration: const InputDecoration(labelText: 'Name'),
            ),
            actions: [
              TextButton(
                onPressed: () => Navigator.pop(dialog),
                child: const Text('Cancel'),
              ),
              FilledButton(
                onPressed: () => Navigator.pop(dialog, pendingName.trim()),
                child: const Text('Save'),
              ),
            ],
          ),
        );
        if (name == null) return;
        if (name.isEmpty) throw ArgumentError('Enter a display name.');
        if (!context.mounted) return;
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
