import 'package:material_ui/material_ui.dart';
import 'package:flutter/widgets.dart' as flutter;

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import 'package:provider/provider.dart';
import '../../../providers/session_provider.dart';
import '../../components/app_page_chrome.dart';

class PersonalInformationScreen extends StatelessWidget {
  const PersonalInformationScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final user = context.watch<SessionProvider>().currentUser;
    if (user == null) {
      return Scaffold(
        appBar: AppBar(title: const Text('Personal information')),
        body: const Center(child: Text('Please sign in to view your profile.')),
      );
    }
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
          child: _SingleLineScrollableValue(
            // A saved value starts at its beginning with a fresh scroll extent.
            key: ValueKey('${row.label}:${row.value}'),
            value: row.value,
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

/// Keeps the complete value accessible while clipping only its visual viewport.
class _SingleLineScrollableValue extends StatefulWidget {
  const _SingleLineScrollableValue({
    super.key,
    required this.value,
    required this.style,
  });

  final String value;
  final TextStyle style;

  @override
  State<_SingleLineScrollableValue> createState() =>
      _SingleLineScrollableValueState();
}

class _SingleLineScrollableValueState
    extends State<_SingleLineScrollableValue> {
  final _controller = ScrollController(keepScrollOffset: false);

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final direction = Directionality.of(context);
    final style = DefaultTextStyle.of(context).style.merge(widget.style);
    return LayoutBuilder(
      builder: (context, constraints) {
        final width = constraints.maxWidth;
        final painter = TextPainter(
          text: TextSpan(text: widget.value, style: style),
          textDirection: direction,
          textScaler: MediaQuery.textScalerOf(context),
          locale: Localizations.maybeLocaleOf(context),
          maxLines: 1,
        )..layout();
        final textWidth = painter.width;
        painter.dispose();
        final overflows = textWidth > width;
        final text = Text(
          widget.value,
          style: style,
          textDirection: direction,
          textAlign: TextAlign.end,
          maxLines: 1,
          softWrap: false,
        );
        return Semantics(
          label: widget.value,
          excludeSemantics: true,
          child: !overflows
              ? Align(alignment: Alignment.centerRight, child: text)
              : AnimatedBuilder(
                  animation: _controller,
                  child: flutter.Directionality(
                    // Offset zero shows the beginning of email/phone values,
                    // independent of the surrounding application's direction.
                    textDirection: TextDirection.ltr,
                    child: ScrollConfiguration(
                      behavior: ScrollConfiguration.of(
                        context,
                      ).copyWith(scrollbars: false, overscroll: false),
                      child: SingleChildScrollView(
                        controller: _controller,
                        scrollDirection: Axis.horizontal,
                        primary: false,
                        physics: const ClampingScrollPhysics(),
                        child: text,
                      ),
                    ),
                  ),
                  builder: (context, child) => ShaderMask(
                    blendMode: BlendMode.dstIn,
                    shaderCallback: (rect) {
                      final position = _controller.hasClients
                          ? _controller.position
                          : null;
                      final offset = position?.pixels ?? 0;
                      final extent = position?.hasContentDimensions == true
                          ? position!.maxScrollExtent
                          : textWidth - width;
                      final fadeLeft = offset > 0.5;
                      final fadeRight = offset < extent - 0.5;
                      final fade = rect.width > 0
                          ? (20 / rect.width).clamp(0.0, 0.5).toDouble()
                          : 0.0;
                      return LinearGradient(
                        colors: [
                          fadeLeft ? Colors.transparent : Colors.white,
                          Colors.white,
                          Colors.white,
                          fadeRight ? Colors.transparent : Colors.white,
                        ],
                        stops: [0, fade, 1 - fade, 1],
                      ).createShader(rect);
                    },
                    child: ClipRect(child: child),
                  ),
                ),
        );
      },
    );
  }
}
