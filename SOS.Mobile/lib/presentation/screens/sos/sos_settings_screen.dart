import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../constants/storage_constants.dart';
import '../../../providers/session_provider.dart';
import '../../../providers/sos_provider.dart';
import '../../components/app_page_chrome.dart';
import '../../components/notification_bell.dart';

class SosSettingsScreen extends StatefulWidget {
  const SosSettingsScreen({super.key});

  @override
  State<SosSettingsScreen> createState() => _SosSettingsScreenState();
}

class _SosSettingsScreenState extends State<SosSettingsScreen> {
  final _formKey = GlobalKey<FormState>();
  final _messageController = TextEditingController();
  bool _loading = true;
  bool _saving = false;
  bool _autoRecordEvidence = false;
  bool _notifyContacts = false;
  bool _notifySafetyCircle = false;
  bool _useContactSettings = true;
  bool _checkingMicrophonePermission = false;

  @override
  void initState() {
    super.initState();
    _loadMessage();
  }

  Future<void> _loadMessage() async {
    final user = context.read<SessionProvider>().currentUser;
    if (!mounted) return;
    final contentTemplate = user?.contentTemplate.trim();
    _messageController.text = contentTemplate == null || contentTemplate.isEmpty
        ? StorageConstants.defaultSosMessage
        : contentTemplate;
    _autoRecordEvidence = user?.autoRecordEvidence ?? false;
    _notifyContacts = user?.notifyContacts ?? false;
    _notifySafetyCircle = user?.notifySafetyCircle ?? false;
    _useContactSettings = user?.useContactSettings ?? true;
    setState(() => _loading = false);
  }

  Future<void> _changeAutoRecord(bool enabled) async {
    if (!enabled) {
      setState(() => _autoRecordEvidence = false);
      return;
    }
    if (_checkingMicrophonePermission) return;
    final shouldRequest = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        icon: const Icon(Icons.mic_none_rounded),
        title: const Text('Allow SOS audio recording?'),
        content: const Text(
          'The microphone is used only while an SOS is active. Recording stops when you select Stop SOS. Audio is saved as evidence on this device before syncing.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialogContext, false),
            child: const Text('Not now'),
          ),
          FilledButton.icon(
            onPressed: () => Navigator.pop(dialogContext, true),
            icon: const Icon(Icons.mic_rounded),
            label: const Text('Continue'),
          ),
        ],
      ),
    );
    if (shouldRequest != true || !mounted) return;
    setState(() => _checkingMicrophonePermission = true);
    try {
      final granted = await context
          .read<SosProvider>()
          .requestRecordingPermission();
      if (!mounted) return;
      if (granted) {
        setState(() => _autoRecordEvidence = true);
        return;
      }
      await showDialog<void>(
        context: context,
        builder: (dialogContext) => AlertDialog(
          icon: const Icon(Icons.mic_off_outlined),
          title: const Text('Microphone permission required'),
          content: const Text(
            'Recording starts only after an SOS is activated and stops when you select Stop SOS. Allow microphone access to enable this feature.',
          ),
          actions: [
            FilledButton(
              onPressed: () => Navigator.pop(dialogContext),
              child: const Text('OK'),
            ),
          ],
        ),
      );
    } catch (_) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text(
            'Unable to check microphone permission. Please try again.',
          ),
        ),
      );
    } finally {
      if (mounted) setState(() => _checkingMicrophonePermission = false);
    }
  }

  Future<void> _save() async {
    if (!_formKey.currentState!.validate() || _saving) return;
    setState(() => _saving = true);
    try {
      await context.read<SessionProvider>().updateSosSettings(
        message: _messageController.text,
        autoRecordEvidence: _autoRecordEvidence,
        notifyContacts: _notifyContacts,
        notifySafetyCircle: _notifySafetyCircle,
        useContactSettings: _useContactSettings,
      );
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('SOS settings saved on this device.')),
      );
      Navigator.of(context).pop(true);
    } catch (_) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Unable to save SOS settings. Please try again.'),
        ),
      );
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  @override
  void dispose() {
    _messageController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppPalette.ground,
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        backgroundColor: AppPalette.headerStart,
        foregroundColor: Colors.white,
        surfaceTintColor: Colors.transparent,
        leading: IconButton(
          tooltip: 'Close',
          onPressed: Navigator.of(context).pop,
          icon: const Icon(Icons.close_rounded),
        ),
        title: const Text('SOS settings'),
        actions: const [NotificationBell()],
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : SafeArea(
              child: Form(
                key: _formKey,
                child: ListView(
                  padding: const EdgeInsets.fromLTRB(20, 8, 20, 24),
                  children: [
                    const AppPageIntro(
                      icon: Icons.emergency_share_rounded,
                      title: 'SOS preferences',
                      subtitle:
                          'Configure the message, evidence recording and people notified during an emergency.',
                      emergency: true,
                    ),
                    const SizedBox(height: 22),
                    const AppSectionHeader(title: 'Emergency request content'),
                    const SizedBox(height: 12),
                    TextFormField(
                      controller: _messageController,
                      minLines: 4,
                      maxLines: 7,
                      maxLength: 2000,
                      textCapitalization: TextCapitalization.sentences,
                      decoration: InputDecoration(
                        hintText: StorageConstants.defaultSosMessage,
                        alignLabelWithHint: true,
                        prefixIcon: const Padding(
                          padding: EdgeInsets.only(bottom: 76),
                          child: Icon(
                            Icons.emergency_share_outlined,
                            color: AppPalette.primaryDark,
                          ),
                        ),
                        filled: true,
                        fillColor: Colors.white,
                        border: OutlineInputBorder(
                          borderRadius: BorderRadius.circular(18),
                          borderSide: const BorderSide(
                            color: Color(0xFFDCE7E3),
                          ),
                        ),
                        enabledBorder: OutlineInputBorder(
                          borderRadius: BorderRadius.circular(18),
                          borderSide: const BorderSide(
                            color: Color(0xFFDCE7E3),
                          ),
                        ),
                        focusedBorder: OutlineInputBorder(
                          borderRadius: BorderRadius.circular(18),
                          borderSide: const BorderSide(
                            color: Color(0xFF10B981),
                            width: 2,
                          ),
                        ),
                      ),
                      validator: (value) =>
                          value == null || value.trim().isEmpty
                          ? 'SOS content is required.'
                          : null,
                    ),
                    const SizedBox(height: 24),
                    _AutoRecordCard(
                      enabled: _autoRecordEvidence,
                      checkingPermission: _checkingMicrophonePermission,
                      onChanged: _saving ? null : _changeAutoRecord,
                    ),
                    const SizedBox(height: 12),
                    _SosToggleCard(
                      key: const Key('sos-notify-supporters-switch'),
                      enabled: _notifyContacts,
                      enabledIcon: Icons.campaign_rounded,
                      disabledIcon: Icons.notifications_off_outlined,
                      title: 'Notify Supporters and Dispatchers',
                      subtitle:
                          'When enabled, SOS requests are sent to Supporters and Dispatchers so they can respond and help.',
                      onChanged: _saving
                          ? null
                          : (value) => setState(() => _notifyContacts = value),
                    ),
                    const SizedBox(height: 12),
                    _SosToggleCard(
                      key: const Key('sos-notify-safety-circle-switch'),
                      enabled: _notifySafetyCircle,
                      enabledIcon: Icons.groups_rounded,
                      disabledIcon: Icons.group_off_outlined,
                      title: 'Notify Safety Circle',
                      subtitle:
                          'When enabled, accepted Safety Circle members receive SOS alerts.',
                      onChanged: _saving
                          ? null
                          : (value) =>
                                setState(() => _notifySafetyCircle = value),
                    ),
                    const SizedBox(height: 12),
                    _SosToggleCard(
                      key: const Key('sos-use-contact-settings-switch'),
                      enabled: _useContactSettings,
                      enabledIcon: Icons.contacts_rounded,
                      disabledIcon: Icons.contact_phone_outlined,
                      title: 'Use contact settings',
                      subtitle:
                          'When enabled, SOS sends messages with your current location and makes calls using each emergency contact\'s configured channels. When disabled, emergency contacts are not notified.',
                      onChanged: _saving
                          ? null
                          : (value) =>
                                setState(() => _useContactSettings = value),
                    ),
                    const SizedBox(height: 24),
                    FilledButton.icon(
                      onPressed: _saving ? null : _save,
                      icon: _saving
                          ? const SizedBox.square(
                              dimension: 18,
                              child: CircularProgressIndicator(
                                strokeWidth: 2,
                                color: Colors.white,
                              ),
                            )
                          : const Icon(Icons.save_outlined),
                      label: Text(_saving ? 'Saving...' : 'Save SOS settings'),
                      style: FilledButton.styleFrom(
                        backgroundColor: AppPalette.primaryDark,
                        minimumSize: const Size.fromHeight(54),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(16),
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ),
    );
  }
}

class _SosToggleCard extends StatelessWidget {
  const _SosToggleCard({
    super.key,
    required this.enabled,
    required this.enabledIcon,
    required this.disabledIcon,
    required this.title,
    required this.subtitle,
    required this.onChanged,
  });

  final bool enabled;
  final IconData enabledIcon;
  final IconData disabledIcon;
  final String title;
  final String subtitle;
  final ValueChanged<bool>? onChanged;

  @override
  Widget build(BuildContext context) {
    return Material(
      color: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: BorderSide(
          color: enabled ? const Color(0xFF8BD8C0) : const Color(0xFFDCE7E3),
        ),
      ),
      clipBehavior: Clip.antiAlias,
      child: SwitchListTile.adaptive(
        contentPadding: const EdgeInsets.fromLTRB(16, 8, 10, 8),
        value: enabled,
        onChanged: onChanged,
        secondary: Container(
          width: 44,
          height: 44,
          decoration: BoxDecoration(
            color: enabled ? const Color(0xFFD9FAED) : const Color(0xFFF1F5F4),
            shape: BoxShape.circle,
          ),
          child: Icon(
            enabled ? enabledIcon : disabledIcon,
            color: enabled ? AppPalette.primaryDark : const Color(0xFF64748B),
          ),
        ),
        title: Text(title, style: const TextStyle(fontWeight: FontWeight.w800)),
        subtitle: Padding(
          padding: const EdgeInsets.only(top: 5),
          child: Text(subtitle, style: const TextStyle(height: 1.4)),
        ),
      ),
    );
  }
}

class _AutoRecordCard extends StatelessWidget {
  const _AutoRecordCard({
    required this.enabled,
    required this.checkingPermission,
    required this.onChanged,
  });

  final bool enabled;
  final bool checkingPermission;
  final ValueChanged<bool>? onChanged;

  @override
  Widget build(BuildContext context) {
    return Material(
      color: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: BorderSide(
          color: enabled ? const Color(0xFF8BD8C0) : const Color(0xFFDCE7E3),
        ),
      ),
      clipBehavior: Clip.antiAlias,
      child: SwitchListTile.adaptive(
        contentPadding: const EdgeInsets.fromLTRB(16, 8, 10, 8),
        value: enabled,
        onChanged: checkingPermission ? null : onChanged,
        secondary: Container(
          width: 44,
          height: 44,
          decoration: BoxDecoration(
            color: enabled ? const Color(0xFFD9FAED) : const Color(0xFFF1F5F4),
            shape: BoxShape.circle,
          ),
          child: checkingPermission
              ? const Padding(
                  padding: EdgeInsets.all(12),
                  child: CircularProgressIndicator(strokeWidth: 2),
                )
              : Icon(
                  enabled ? Icons.mic_rounded : Icons.mic_off_outlined,
                  color: enabled
                      ? AppPalette.primaryDark
                      : const Color(0xFF64748B),
                ),
        ),
        title: const Text(
          'Record audio during SOS',
          style: TextStyle(fontWeight: FontWeight.w800),
        ),
        subtitle: const Padding(
          padding: EdgeInsets.only(top: 5),
          child: Text(
            'Off by default. When enabled, audio is recorded while an SOS is active and saved as evidence when you stop the SOS.',
            style: TextStyle(height: 1.4),
          ),
        ),
      ),
    );
  }
}
