import 'package:material_ui/material_ui.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';
import 'package:qr_flutter/qr_flutter.dart';

import '../../app/routes.dart';
import '../../providers/profile_provider.dart';
import '../../providers/session_provider.dart';

class PersonalQrButton extends StatefulWidget {
  const PersonalQrButton({super.key});

  @override
  State<PersonalQrButton> createState() => _PersonalQrButtonState();
}

class _PersonalQrButtonState extends State<PersonalQrButton> {
  bool _opening = false;

  Future<void> _open() async {
    if (_opening) return;
    setState(() => _opening = true);
    try {
      final session = context.read<SessionProvider>();
      final version = session.sessionVersion;
      final scan = await showDialog<bool>(
        context: context,
        builder: (_) => const _PersonalQrDialog(),
      );
      if (scan == true &&
          mounted &&
          session.sessionVersion == version &&
          session.hasAuthenticatedSession) {
        await Navigator.of(
          context,
        ).pushNamed(AppRoutes.safetyCircleJoin, arguments: true);
      }
    } finally {
      if (mounted) setState(() => _opening = false);
    }
  }

  @override
  Widget build(BuildContext context) => IconButton(
    key: const ValueKey('personal-qr-button'),
    tooltip: 'View Personal QR',
    onPressed: _opening ? null : _open,
    icon: const Icon(Icons.qr_code_2_outlined),
  );
}

class PersonalQrImage extends StatelessWidget {
  const PersonalQrImage({
    required this.connectionCode,
    this.size = 200,
    super.key,
  });

  final String connectionCode;
  final double size;

  @override
  Widget build(BuildContext context) => QrImageView(
    data: connectionCode,
    version: QrVersions.auto,
    size: size,
    backgroundColor: Colors.white,
  );
}

class _PersonalQrDialog extends StatefulWidget {
  const _PersonalQrDialog();

  @override
  State<_PersonalQrDialog> createState() => _PersonalQrDialogState();
}

class _PersonalQrDialogState extends State<_PersonalQrDialog> {
  late final SessionProvider _session;
  late final int _version;

  @override
  void initState() {
    super.initState();
    _session = context.read<SessionProvider>();
    _version = _session.sessionVersion;
    _session.addListener(_sessionChanged);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<ProfileProvider>().fetchProfile();
    });
  }

  void _sessionChanged() {
    if (_session.sessionVersion == _version) return;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted && ModalRoute.of(context)?.isCurrent == true) {
        Navigator.of(context).pop();
      }
    });
  }

  @override
  void dispose() {
    _session.removeListener(_sessionChanged);
    super.dispose();
  }

  @override
  Widget build(
    BuildContext context,
  ) => Consumer2<SessionProvider, ProfileProvider>(
    builder: (context, session, profile, _) {
      final valid =
          session.hasAuthenticatedSession && session.sessionVersion == _version;
      final user = valid ? session.currentUser : null;
      final code = user?.connectionCode;
      final hasCode = code != null && code.trim().isNotEmpty;
      return AlertDialog(
        title: Row(
          children: [
            const Expanded(child: Text('Personal QR Code')),
            IconButton(
              tooltip: 'Close',
              onPressed: () => Navigator.of(context).pop(),
              icon: const Icon(Icons.close),
            ),
          ],
        ),
        content: SizedBox(
          width: 280,
          child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                if (!valid)
                  const Text('Please sign in to view your personal QR code.')
                else if (hasCode) ...[
                  Text(user!.fullName, textAlign: TextAlign.center),
                  const SizedBox(height: 12),
                  LayoutBuilder(
                    builder: (context, constraints) => PersonalQrImage(
                      connectionCode: code,
                      size: constraints.maxWidth.clamp(0, 220).toDouble(),
                    ),
                  ),
                  const SizedBox(height: 12),
                  SelectableText(code, textAlign: TextAlign.center),
                  TextButton.icon(
                    icon: const Icon(Icons.copy_outlined),
                    label: const Text('Copy code'),
                    onPressed: () async {
                      await Clipboard.setData(ClipboardData(text: code));
                      if (context.mounted &&
                          session.sessionVersion == _version) {
                        ScaffoldMessenger.of(context).showSnackBar(
                          const SnackBar(content: Text('Code copied!')),
                        );
                      }
                    },
                  ),
                ] else if (profile.isLoading)
                  const Padding(
                    padding: EdgeInsets.all(24),
                    child: CircularProgressIndicator(),
                  )
                else ...[
                  Text(
                    profile.error ??
                        (session.canUseRemoteServices
                            ? 'Your connection code is not available yet.'
                            : 'Connect to the internet to load your QR code.'),
                    textAlign: TextAlign.center,
                  ),
                  TextButton.icon(
                    onPressed: () => profile.fetchProfile(force: true),
                    icon: const Icon(Icons.refresh),
                    label: const Text('Retry'),
                  ),
                ],
                if (valid) ...[
                  const SizedBox(height: 12),
                  SizedBox(
                    width: double.infinity,
                    child: FilledButton.icon(
                      onPressed: () => Navigator.of(context).pop(true),
                      icon: const Icon(Icons.qr_code_scanner),
                      label: const Text('Scan QR Code'),
                    ),
                  ),
                ],
              ],
            ),
          ),
        ),
      );
    },
  );
}
