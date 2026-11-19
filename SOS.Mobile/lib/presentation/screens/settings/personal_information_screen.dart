import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../models/user_model.dart';
import '../../components/app_page_chrome.dart';

class PersonalInformationScreen extends StatelessWidget {
  const PersonalInformationScreen({required this.user, super.key});

  final UserModel user;

  @override
  Widget build(BuildContext context) {
    final rows = <_PersonalInformationRow>[
      _PersonalInformationRow('Full name', user.fullName),
      _PersonalInformationRow('Email', user.email),
      if (['Customer', 'Supporter'].contains(user.userType))
        _PersonalInformationRow(
          'eKYC',
          user.isEkycVerified == true
              ? 'Verified'
              : user.isEkycVerified == false
              ? 'Not verified'
              : 'Not available',
          verified: user.isEkycVerified,
        ),
      _PersonalInformationRow(
        'Phone',
        user.phoneNumber?.trim().isNotEmpty == true
            ? user.phoneNumber!
            : 'Not provided',
      ),
      _PersonalInformationRow('Account type', user.userType),
      _PersonalInformationRow(
        'Credibility score',
        '${user.credibilityScore} pts',
      ),
      if (user.userType == 'Supporter' ||
          (user.supportPoints != null && user.supportPoints! > 0))
        _PersonalInformationRow(
          'Support points',
          '${user.supportPoints ?? 0} pts',
        ),
      if (['Customer', 'Supporter'].contains(user.userType))
        _PersonalInformationRow(
          'Address',
          user.address?.trim().isNotEmpty == true
              ? user.address!
              : 'Not provided',
        ),
      if (user.userType == 'Customer') ...[
        _PersonalInformationRow(
          'Gender',
          user.gender?.trim().isNotEmpty == true
              ? user.gender!
              : 'Not provided',
        ),
        _PersonalInformationRow(
          'Date of birth',
          user.dateOfBirth != null
              ? user.dateOfBirth!.split('T').first
              : 'Not provided',
        ),
      ],
    ];

    return Scaffold(
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Personal information'),
      ),
      body: ListView(
        padding: const EdgeInsets.fromLTRB(20, 16, 20, 24),
        children: [
          const AppPageIntro(
            icon: Icons.badge_rounded,
            title: 'Personal information',
            subtitle:
                'Review the identity and contact details linked to your account.',
          ),
          const SizedBox(height: 18),
          Material(
            color: AppPalette.surface,
            shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(20),
              side: const BorderSide(color: AppPalette.border),
            ),
            clipBehavior: Clip.antiAlias,
            child: Column(
              children: [
                for (var index = 0; index < rows.length; index++) ...[
                  _PersonalInformationTile(row: rows[index]),
                  if (index != rows.length - 1)
                    const Divider(height: 1, indent: 20, endIndent: 20),
                ],
              ],
            ),
          ),
          const SizedBox(height: 16),
          FilledButton.icon(
            key: const ValueKey('edit-personal-information'),
            onPressed: () =>
                Navigator.pushNamed(context, AppRoutes.editProfile),
            icon: const Icon(Icons.edit_outlined, size: 18),
            label: const Text('Edit profile'),
          ),
        ],
      ),
    );
  }
}

class _PersonalInformationRow {
  const _PersonalInformationRow(this.label, this.value, {this.verified});

  final bool? verified;

  final String label;
  final String value;
}

class _PersonalInformationTile extends StatelessWidget {
  const _PersonalInformationTile({required this.row});

  final _PersonalInformationRow row;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 14),
    child: Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Expanded(
          flex: 2,
          child: Text(
            row.label,
            style: const TextStyle(color: AppPalette.textMuted, fontSize: 13),
          ),
        ),
        const SizedBox(width: 16),
        Expanded(
          flex: 3,
          child: Text(
            row.value,
            textAlign: TextAlign.end,
            style: TextStyle(
              color: row.verified == true
                  ? Colors.green.shade700
                  : AppPalette.text,
              fontSize: 14,
              fontWeight: FontWeight.w600,
            ),
          ),
        ),
      ],
    ),
  );
}
