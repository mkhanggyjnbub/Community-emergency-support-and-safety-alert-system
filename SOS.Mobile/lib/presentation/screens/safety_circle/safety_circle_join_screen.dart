import 'package:material_ui/material_ui.dart';
import 'package:mobile_scanner/mobile_scanner.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../models/safety_circle_model.dart';
import '../../../providers/safety_circle_provider.dart';
import '../../../providers/credibility_provider.dart';
import '../../components/credibility_access_guard.dart';
import '../../components/notification_bell.dart';

class SafetyCircleJoinScreen extends StatefulWidget {
  const SafetyCircleJoinScreen({
    this.scanOnOpen = false,
    this.addMember = false,
    super.key,
  });

  final bool scanOnOpen;
  final bool addMember;

  @override
  State<SafetyCircleJoinScreen> createState() => _SafetyCircleJoinScreenState();
}

class _SafetyCircleJoinScreenState extends State<SafetyCircleJoinScreen> {
  final _code = TextEditingController();
  SafetyCircleJoinPreview? _joinPreview;
  SafetyCircleMemberPreview? _memberPreview;
  bool _busy = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<CredibilityProvider?>()?.fetchAccessStatus();
    });
    if (widget.scanOnOpen) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) _scan();
      });
    }
  }

  @override
  void dispose() {
    _code.dispose();
    super.dispose();
  }

  Future<void> _scan() async {
    final value = await Navigator.push<String>(
      context,
      MaterialPageRoute(builder: (_) => const _ProfileQrScanner()),
    );
    if (value == null || !mounted) return;
    _code.text = value;
    await _previewCode();
  }

  Future<void> _previewCode() async {
    if (_busy) return;
    final value = _code.text.trim();
    if (!RegExp(r'^[A-Za-z0-9_-]{1,100}$').hasMatch(value)) {
      setState(() => _error = 'Enter a valid Profile connection code.');
      return;
    }
    setState(() {
      _busy = true;
      _joinPreview = null;
      _memberPreview = null;
      _error = null;
    });
    try {
      final circles = context.read<SafetyCircleProvider>();
      if (widget.addMember) {
        final preview = await circles.previewCode(value);
        if (mounted) setState(() => _memberPreview = preview);
      } else {
        final preview = await circles.getJoinPreview(value);
        if (mounted) setState(() => _joinPreview = preview);
      }
    } catch (failure) {
      if (mounted) setState(() => _error = _message(failure));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _submitAction() async {
    if (!await ensureCredibilityFeatureAccess(
      context,
      'SAFETY_CIRCLE_MANAGE',
      action: widget.addMember
          ? 'add Safety Circle members'
          : 'request to join a Safety Circle',
    )) {
      return;
    }
    if (!mounted) return;
    final code = widget.addMember ? _memberPreview?.code : _joinPreview?.code;
    if (code == null || _busy) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final circles = context.read<SafetyCircleProvider>();
      if (widget.addMember) {
        await circles.addMemberByCode(code);
      } else {
        await circles.requestToJoin(code);
      }
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            widget.addMember
                ? '${_memberPreview!.fullName} was added to your Safety Circle.'
                : 'Your request to join ${_joinPreview!.circleName} was sent for approval.',
          ),
        ),
      );
      Navigator.pop(context);
    } catch (failure) {
      if (mounted) setState(() => _error = _message(failure));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  String _message(Object failure) {
    final text = failure.toString();
    if (text.contains('404')) {
      return 'No active account has this connection code.';
    }
    if (text.contains('409')) {
      return widget.addMember
          ? 'This is your own code or this person is already in your Safety Circle.'
          : 'This is your own code or you already have a request or membership.';
    }
    if (text.contains('400')) return 'The QR or code is invalid.';
    return 'Could not reach Safety Circle. Try again.';
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      flexibleSpace: const AppHeaderBackground(),
      title: Text(widget.addMember ? 'Add a member' : 'Join a Safety Circle'),
      actions: const [NotificationBell()],
    ),
    body: ListView(
      padding: const EdgeInsets.all(20),
      children: [
        Text(
          widget.addMember
              ? 'Scan another user’s Profile QR or enter their connection code to add them to your Safety Circle.'
              : 'Scan the Circle owner’s Profile QR or enter their connection code. The owner must approve your request before you join.',
        ),
        const SizedBox(height: 16),
        TextField(
          controller: _code,
          maxLength: 100,
          decoration: const InputDecoration(
            labelText: 'Profile connection code',
          ),
          onChanged: (_) => setState(() {
            _joinPreview = null;
            _memberPreview = null;
            _error = null;
          }),
        ),
        Row(
          children: [
            Expanded(
              child: OutlinedButton.icon(
                onPressed: _busy ? null : _scan,
                icon: const Icon(Icons.qr_code_scanner),
                label: const Text('Scan QR'),
              ),
            ),
            const SizedBox(width: 8),
            Expanded(
              child: FilledButton(
                onPressed: _busy ? null : _previewCode,
                child: const Text('Preview'),
              ),
            ),
          ],
        ),
        if (_busy)
          const Center(
            child: Padding(
              padding: EdgeInsets.all(12),
              child: CircularProgressIndicator(),
            ),
          ),
        if (_error != null)
          Padding(
            padding: const EdgeInsets.only(top: 12),
            child: Text(_error!, style: const TextStyle(color: Colors.red)),
          ),
        if (_joinPreview case final preview?)
          Card(
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    preview.circleName,
                    style: Theme.of(context).textTheme.titleLarge,
                  ),
                  Text('Owned by ${preview.ownerName}'),
                  const SizedBox(height: 12),
                  FilledButton(
                    onPressed: _busy ? null : _submitAction,
                    child: const Text('Request to join'),
                  ),
                ],
              ),
            ),
          ),
        if (_memberPreview case final preview?)
          Card(
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  ListTile(
                    contentPadding: EdgeInsets.zero,
                    leading: CircleAvatar(
                      backgroundImage: preview.avatarUrl?.isNotEmpty == true
                          ? NetworkImage(preview.avatarUrl!)
                          : null,
                      child: preview.avatarUrl?.isNotEmpty == true
                          ? null
                          : const Icon(Icons.person_outline),
                    ),
                    title: Text(preview.fullName),
                    subtitle: const Text('Profile connection code verified'),
                  ),
                  SizedBox(
                    width: double.infinity,
                    child: FilledButton.icon(
                      onPressed: _busy ? null : _submitAction,
                      icon: const Icon(Icons.person_add_alt),
                      label: const Text('Add to my Safety Circle'),
                    ),
                  ),
                ],
              ),
            ),
          ),
      ],
    ),
  );
}

class _ProfileQrScanner extends StatefulWidget {
  const _ProfileQrScanner();

  @override
  State<_ProfileQrScanner> createState() => _ProfileQrScannerState();
}

class _ProfileQrScannerState extends State<_ProfileQrScanner> {
  final MobileScannerController _camera = MobileScannerController(
    formats: [BarcodeFormat.qrCode],
  );
  bool _found = false;
  String? _error;

  @override
  void dispose() {
    _camera.dispose();
    super.dispose();
  }

  void _detected(BarcodeCapture capture) {
    // Ignore detections while a dialog or another route covers the scanner.
    if (_found || !mounted || ModalRoute.of(context)?.isCurrent != true) return;
    final value = capture.barcodes.firstOrNull?.rawValue?.trim();
    if (value == null || !RegExp(r'^[A-Za-z0-9_-]{1,100}$').hasMatch(value)) {
      if (_error == null) {
        setState(
          () => _error = 'Unsupported QR. Scan a Profile connection QR.',
        );
      }
      return;
    }
    _found = true;
    Navigator.pop(context, value);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      flexibleSpace: const AppHeaderBackground(),
      title: const Text('Scan Profile QR'),
      actions: const [NotificationBell()],
    ),
    body: Column(
      children: [
        Expanded(
          child: Center(
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 340),
              child: AspectRatio(
                aspectRatio: 1,
                child: ClipRRect(
                  borderRadius: BorderRadius.circular(20),
                  child: MobileScanner(
                    controller: _camera,
                    onDetect: _detected,
                    errorBuilder: (context, error) => Center(
                      child: Padding(
                        padding: const EdgeInsets.all(24),
                        child: Text(
                          error.errorCode ==
                                  MobileScannerErrorCode.permissionDenied
                              ? 'Camera permission denied. Enable camera access in device settings.'
                              : 'Camera unavailable: ${error.errorCode}',
                        ),
                      ),
                    ),
                  ),
                ),
              ),
            ),
          ),
        ),
        if (_error != null)
          Padding(
            padding: const EdgeInsets.all(16),
            child: Text(_error!, style: const TextStyle(color: Colors.red)),
          ),
      ],
    ),
  );
}
