import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';
import '../../models/sos_user_profile.dart';
import '../../providers/profile_provider.dart';

class SosUserProfilePopup extends StatefulWidget {
  const SosUserProfilePopup({
    super.key,
    required this.sosId,
    this.notificationId,
    this.compact = false,
  }) : mapTargetType = null;

  const SosUserProfilePopup.mapCreator({
    super.key,
    required String targetId,
    required String targetType,
  }) : sosId = targetId,
       mapTargetType = targetType,
       notificationId = null,
       compact = false;

  final String? mapTargetType;
  final String sosId;
  final String? notificationId;
  final bool compact;
  static Future<void> showMapCreator(
    BuildContext context, {
    required String targetType,
    required String targetId,
  }) {
    final provider = context.read<ProfileProvider>();
    return showDialog<void>(
      context: context,
      builder: (_) => ChangeNotifierProvider.value(
        value: provider,
        child: Dialog(
          insetPadding: const EdgeInsets.all(24),
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(28),
          ),
          child: SosUserProfilePopup.mapCreator(
            targetType: targetType,
            targetId: targetId,
          ),
        ),
      ),
    );
  }

  @override
  State<SosUserProfilePopup> createState() => _SosUserProfilePopupState();
}

class _SosUserProfilePopupState extends State<SosUserProfilePopup> {
  late Future<SosUserProfile> _profile;
  @override
  void initState() {
    super.initState();
    _profile = _load();
  }

  Future<SosUserProfile> _load() {
    final provider = context.read<ProfileProvider>();
    final targetType = widget.mapTargetType;
    return targetType == null
        ? provider.getSosUser(widget.sosId, widget.notificationId)
        : provider.getMapCreator(targetType, widget.sosId);
  }

  void _open() {
    final provider = context.read<ProfileProvider>();
    showDialog<void>(
      context: context,
      builder: (_) => ChangeNotifierProvider.value(
        value: provider,
        child: Dialog(
          insetPadding: const EdgeInsets.all(24),
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(28),
          ),
          child: SosUserProfilePopup(
            sosId: widget.sosId,
            notificationId: widget.notificationId,
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) => FutureBuilder<SosUserProfile>(
    future: _profile,
    builder: (context, snapshot) {
      if (widget.compact) {
        final profile = snapshot.data;
        return TextButton(
          onPressed: _open,
          child: Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              if (profile != null) ...[
                SizedBox(width: 40, height: 40, child: _avatar(profile)),
                const SizedBox(width: 10),
              ],
              Flexible(child: Text(profile?.fullName ?? 'View victim profile')),
            ],
          ),
        );
      }
      return ConstrainedBox(
        constraints: BoxConstraints(
          maxWidth: 360,
          maxHeight: MediaQuery.sizeOf(context).height * .85,
        ),
        child: SingleChildScrollView(
          child: Padding(
            padding: const EdgeInsets.fromLTRB(24, 8, 24, 24),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Align(
                  alignment: Alignment.topRight,
                  child: IconButton(
                    tooltip: 'Close user profile',
                    icon: const Icon(Icons.close),
                    onPressed: () => Navigator.pop(context),
                  ),
                ),
                if (snapshot.hasError) ...[
                  const Text(
                    'This profile is unavailable or could not be loaded.',
                  ),
                  TextButton(
                    onPressed: () => setState(() => _profile = _load()),
                    child: const Text('Retry'),
                  ),
                ] else if (!snapshot.hasData)
                  const Padding(
                    padding: EdgeInsets.all(24),
                    child: CircularProgressIndicator(),
                  )
                else if (widget.mapTargetType != null)
                  _MapCreatorCard(profile: snapshot.data!)
                else
                  SosUserProfileCard(profile: snapshot.data!),
              ],
            ),
          ),
        ),
      );
    },
  );
}

Widget _avatar(SosUserProfile profile) {
  final uri = Uri.tryParse(profile.avatarUrl ?? '');
  final fallback = ColoredBox(
    color: const Color(0xFFE6EDDA),
    child: Center(
      child: Text(
        profile.fullName.trim().isEmpty
            ? '?'
            : profile.fullName.trim().characters.first,
        style: const TextStyle(fontSize: 30, color: Color(0xFF63723B)),
      ),
    ),
  );
  return ClipOval(
    child: uri != null && ['https', 'http'].contains(uri.scheme)
        ? Image.network(
            uri.toString(),
            fit: BoxFit.cover,
            errorBuilder: (_, _, _) => fallback,
          )
        : fallback,
  );
}

class _MapCreatorCard extends StatelessWidget {
  const _MapCreatorCard({required this.profile});

  final SosUserProfile profile;

  @override
  Widget build(BuildContext context) => Column(
    mainAxisSize: MainAxisSize.min,
    children: [
      SizedBox.square(dimension: 144, child: _avatar(profile)),
      const SizedBox(height: 14),
      Text(
        profile.fullName,
        textAlign: TextAlign.center,
        style: Theme.of(context).textTheme.titleLarge,
      ),
      Chip(label: Text(profile.role, textAlign: TextAlign.center)),
      Text(
        profile.address?.trim().isNotEmpty == true
            ? profile.address!
            : 'Address not provided',
        textAlign: TextAlign.center,
      ),
    ],
  );
}

class SosUserProfileCard extends StatelessWidget {
  const SosUserProfileCard({super.key, required this.profile});
  final SosUserProfile profile;
  @override
  Widget build(BuildContext context) {
    final status = ['Active', 'Suspended'].contains(profile.status)
        ? profile.status
        : 'Inactive';
    final color = switch (status) {
      'Active' => const Color(0xFF4E9139),
      'Suspended' => const Color(0xFFD94242),
      _ => const Color(0xFF888D88),
    };
    Widget row(String label, Widget value) => Padding(
      padding: const EdgeInsets.only(top: 14),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SizedBox(
            width: 100,
            child: Text(
              label,
              style: const TextStyle(color: Color(0xFF777C6C)),
            ),
          ),
          Expanded(child: value),
        ],
      ),
    );
    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        LayoutBuilder(
          builder: (_, constraints) => Center(
            child: Container(
              width: constraints.maxWidth * .8,
              margin: const EdgeInsets.only(bottom: 20),
              decoration: BoxDecoration(
                shape: BoxShape.circle,
                border: Border.all(color: const Color(0xFFE3E8D5), width: 4),
              ),
              child: AspectRatio(aspectRatio: 1, child: _avatar(profile)),
            ),
          ),
        ),
        Wrap(
          spacing: 10,
          runSpacing: 8,
          crossAxisAlignment: WrapCrossAlignment.center,
          children: [
            Text(
              profile.fullName,
              style: const TextStyle(
                fontSize: 22,
                fontWeight: FontWeight.bold,
                color: Color(0xFF293318),
              ),
            ),
            Chip(
              label: Text(profile.role),
              backgroundColor: const Color(0xFFE9EDDC),
              side: BorderSide.none,
            ),
          ],
        ),
        row(
          'Address:',
          Text(
            profile.address?.isNotEmpty == true
                ? profile.address!
                : 'Not provided',
          ),
        ),
        row(
          'Verification:',
          Text(
            profile.isVerified ? '✓ Verified' : '✕ Not verified',
            style: TextStyle(
              color: profile.isVerified
                  ? const Color(0xFF34792C)
                  : const Color(0xFF777C6C),
            ),
          ),
        ),
        row(
          'Status:',
          Align(
            alignment: Alignment.centerLeft,
            child: Container(
              padding: const EdgeInsets.symmetric(vertical: 5, horizontal: 12),
              decoration: BoxDecoration(
                color: color,
                borderRadius: BorderRadius.circular(24),
              ),
              child: Text(
                '● $status',
                style: const TextStyle(color: Colors.white),
              ),
            ),
          ),
        ),
      ],
    );
  }
}
