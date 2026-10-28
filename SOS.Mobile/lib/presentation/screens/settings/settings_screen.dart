import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../components/profile_widgets.dart';
import '../../../models/app_failure.dart';
import '../../../models/evidence_model.dart';
import '../../../models/user_model.dart';
import '../../../models/password_status.dart';
import '../../../providers/evidence_provider.dart';
import '../../../providers/contact_provider.dart';
import '../../../providers/connectivity_provider.dart';
import '../../../providers/session_provider.dart';
import '../../../providers/profile_provider.dart';
import '../../../services/live_location_sharing_service.dart';
import '../../../providers/auth_provider.dart';
import '../../components/main_bottom_navigation.dart';
import '../../components/main_page_header.dart';
import '../../components/main_tabs.dart';
import '../../components/display_skeleton.dart';
import '../evidence/evidence_management_screen.dart';

class SettingsScreen extends StatefulWidget {
  const SettingsScreen({super.key});

  @override
  State<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends State<SettingsScreen> {
  late Future<_ProfileData> _profileData;
  bool _changingEvidenceAccess = false;
  bool _changingEvidencePin = false;
  late Future<PasswordStatus> _passwordStatus;

  @override
  void initState() {
    super.initState();
    _profileData = _loadProfile();
    _passwordStatus = context.read<AuthProvider>().getPasswordStatus();
    WidgetsBinding.instance.addPostFrameCallback((_) => _loadContactSummary());
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<ProfileProvider>().fetchProfile();
    });
  }

  Future<void> _loadContactSummary() async {
    if (!mounted) return;
    final user = context.read<SessionProvider>().currentUser;
    if (user != null) await context.read<ContactProvider>().load(user);
  }

  Future<_ProfileData> _loadProfile() async {
    final user = context.read<SessionProvider>().currentUser;
    EvidenceAccessStatus? evidenceAccess;
    if (user != null) {
      try {
        final evidence = context.read<EvidenceProvider>();
        await evidence.loadAccess(user.id);
        evidenceAccess = evidence.accessStatus;
      } catch (_) {
        evidenceAccess = null;
      }
    }
    return _ProfileData(user: user, evidenceAccess: evidenceAccess);
  }

  Future<void> _openSosSettings() async {
    await Navigator.pushNamed(context, AppRoutes.sosSettings);
    if (!mounted) return;
    await context.read<SessionProvider>().refreshProfile();
    if (!mounted) return;
    setState(() => _profileData = _loadProfile());
  }

  Future<void> _openContactSettings() async {
    await Navigator.pushNamed(context, AppRoutes.contactSettings);
    if (!mounted) return;
    await context.read<SessionProvider>().refreshProfile();
    if (!mounted) return;
    setState(() => _profileData = _loadProfile());
    await _loadContactSummary();
  }

  Future<void> _changeEvidenceAccess(
    UserModel user,
    EvidenceAccessStatus access,
    bool enabled,
  ) async {
    if (_changingEvidenceAccess) return;
    if (!context.read<ConnectivityProvider>().isOnline) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Connect to the internet to change Evidence access.'),
        ),
      );
      return;
    }
    final evidenceProvider = context.read<EvidenceProvider>();
    String? pin;
    String? confirmation;
    if (enabled) {
      final values = await _showPinDialog(confirm: !access.hasPin);
      if (values == null) return;
      pin = values.$1;
      confirmation = values.$2;
    }

    setState(() => _changingEvidenceAccess = true);
    try {
      if (enabled && !access.hasPin) {
        await evidenceProvider.createPin(user.id, pin!, confirmation!);
      } else {
        await evidenceProvider.setAccess(user.id, enabled, pin: pin);
      }
      if (!mounted) return;
      setState(() => _profileData = _loadProfile());
    } catch (error) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text(_evidenceAccessError(error, enabling: enabled))),
      );
    } finally {
      if (mounted) setState(() => _changingEvidenceAccess = false);
    }
  }

  String _evidenceAccessError(Object error, {required bool enabling}) {
    if (error is AppFailure) return error.message;
    return enabling
        ? 'Cannot connect to the Evidence API. Make sure the backend is running on port 5080.'
        : 'Unable to disable Evidence: $error';
  }

  Future<void> _changeEvidencePin(UserModel user) async {
    if (_changingEvidencePin) return;
    if (!context.read<ConnectivityProvider>().isOnline) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Connect to the internet to change the Evidence PIN.'),
        ),
      );
      return;
    }

    final values = await showDialog<(String, String, String)>(
      context: context,
      barrierDismissible: false,
      animationStyle: MediaQuery.disableAnimationsOf(context)
          ? AnimationStyle.noAnimation
          : const AnimationStyle(
              duration: Duration(milliseconds: 260),
              reverseDuration: Duration(milliseconds: 180),
              curve: Curves.easeOutCubic,
            ),
      builder: (_) => const _ChangeEvidencePinDialog(),
    );
    if (values == null || !mounted) return;

    setState(() => _changingEvidencePin = true);
    try {
      await context.read<EvidenceProvider>().changePin(
        user.id,
        values.$1,
        values.$2,
        values.$3,
      );
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Evidence PIN changed successfully.')),
      );
    } catch (error) {
      if (!mounted) return;
      final message = error is AppFailure
          ? error.message
          : 'Unable to change the Evidence PIN.';
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(SnackBar(content: Text(message)));
    } finally {
      if (mounted) setState(() => _changingEvidencePin = false);
    }
  }

  Future<(String, String?)?> _showPinDialog({required bool confirm}) async {
    return showDialog<(String, String?)>(
      context: context,
      barrierDismissible: false,
      animationStyle: MediaQuery.disableAnimationsOf(context)
          ? AnimationStyle.noAnimation
          : const AnimationStyle(
              duration: Duration(milliseconds: 260),
              reverseDuration: Duration(milliseconds: 180),
              curve: Curves.easeOutCubic,
            ),
      builder: (_) => _EvidencePinDialog(confirm: confirm),
    );
  }

  Future<void> _openEvidence(EvidenceAccessStatus access) async {
    if (!access.isEnabled) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Turn Evidence on before opening it.')),
      );
      return;
    }
    final evidenceProvider = context.read<EvidenceProvider>();
    evidenceProvider.lock();
    await Navigator.of(context).push(
      MaterialPageRoute<void>(builder: (_) => const EvidenceManagementScreen()),
    );
    evidenceProvider.lock();
  }

  @override
  Widget build(BuildContext context) {
    final contactSettings = context.watch<ContactProvider>();
    final contactSubtitle = switch (contactSettings.state) {
      ContactLoadState.loaded =>
        'Selected ${contactSettings.contacts.where((item) => item.smsEnabled || item.callEnabled).length} emergency contacts. '
            'SMS: ${contactSettings.contacts.where((item) => item.smsEnabled).length}, '
            'Calls: ${contactSettings.contacts.where((item) => item.callEnabled).length}.',
      ContactLoadState.error => 'Could not load contact settings.',
      _ => 'Loading contact settings…',
    };
    final session = context.watch<SessionProvider>();
    final user = session.currentUser;
    final profileProvider = context.watch<ProfileProvider>();
    final width = MediaQuery.sizeOf(context).width;
    final horizontalPadding = width > 640 ? (width - 600) / 2 : 20.0;
    return Scaffold(
      backgroundColor: AppPalette.ground,
      appBar: MainPageHeader(
        title: 'Profile',
        leading: BackButton(
          onPressed: () {
            final tabs = MainTabScope.maybeOf(context);
            if (tabs != null) {
              tabs.select(0);
            } else {
              Navigator.maybePop(context);
            }
          },
        ),
      ),
      body: ProfileEntrance(
        child: FutureBuilder<_ProfileData>(
          future: _profileData,
          builder: (context, snapshot) {
            // Evidence permissions load independently of the visible profile.
            final data =
                snapshot.data ?? _ProfileData(user: user, evidenceAccess: null);
            return RefreshIndicator(
              onRefresh: () =>
                  context.read<ProfileProvider>().fetchProfile(force: true),
              child: ListView(
                physics: const AlwaysScrollableScrollPhysics(),
                padding: EdgeInsets.fromLTRB(
                  horizontalPadding,
                  8,
                  horizontalPadding,
                  24,
                ),
                children: [
                  if (user == null)
                    const DisplaySkeleton()
                  else
                    ProfileIdentityCard(
                      user: user,
                      onEdit: () =>
                          Navigator.pushNamed(context, AppRoutes.editProfile),
                    ),
                  if (profileProvider.error != null)
                    Text(profileProvider.error!),
                  if (profileProvider.isLoading && user?.connectionCode == null)
                    const Center(
                      child: Padding(
                        padding: EdgeInsets.all(8.0),
                        child: CircularProgressIndicator(strokeWidth: 2),
                      ),
                    ),
                  const SizedBox(height: 24),
                  _UserInfoSection(user: user),
                  const SizedBox(height: 24),
                  const ProfileSectionTitle(
                    title: 'Community',
                    icon: Icons.volunteer_activism_outlined,
                  ),
                  const SizedBox(height: 10),
                  ProfileActionTile(
                    icon: Icons.verified_user_outlined,
                    title: 'Credibility & performance',
                    subtitle:
                        user?.userType == 'Supporter' ||
                            (user?.supportPoints != null &&
                                user!.supportPoints! > 0)
                        ? 'Credibility: ${user?.credibilityScore ?? 0} · Support points: ${user?.supportPoints ?? 0}'
                        : 'Credibility: ${user?.credibilityScore ?? 0} / 100 · View details',
                    onTap: () =>
                        Navigator.pushNamed(context, AppRoutes.credibility),
                  ),
                  const SizedBox(height: 24),
                  const ProfileSectionTitle(
                    title: 'Security & authentication',
                    icon: Icons.shield_outlined,
                  ),
                  const SizedBox(height: 10),
                  FutureBuilder<PasswordStatus>(
                    future: _passwordStatus,
                    builder: (context, snapshot) {
                      if (snapshot.data case PasswordStatus(
                        hasPassword: false,
                        isGoogleLinked: true,
                      )) {
                        return Container(
                          margin: const EdgeInsets.only(bottom: 10),
                          padding: const EdgeInsets.all(12),
                          decoration: BoxDecoration(
                            color: const Color(0xFFFFF6D6),
                            borderRadius: BorderRadius.circular(12),
                          ),
                          child: const Text(
                            'Your Google account has no password yet. Select Change Password to add one.',
                          ),
                        );
                      }
                      if (snapshot.hasError) {
                        return TextButton(
                          onPressed: () => setState(() {
                            _passwordStatus = context
                                .read<AuthProvider>()
                                .getPasswordStatus();
                          }),
                          child: const Text(
                            'Could not load password status. Retry',
                          ),
                        );
                      }
                      return const SizedBox.shrink();
                    },
                  ),
                  ProfileActionTile(
                    icon: Icons.lock_reset_outlined,
                    title: 'Change Password',
                    subtitle: 'Update your account password',
                    onTap: () =>
                        Navigator.pushNamed(context, AppRoutes.changePassword),
                  ),
                  if (user != null && data.evidenceAccess?.hasPin == true) ...[
                    const SizedBox(height: 10),
                    ProfileActionTile(
                      icon: Icons.pin_outlined,
                      title: _changingEvidencePin
                          ? 'Changing Evidence PIN...'
                          : 'Edit Evidence PIN',
                      subtitle:
                          'Enter the current PIN and confirm a new 6-digit PIN',
                      onTap: () => _changeEvidencePin(user),
                    ),
                  ],
                  const SizedBox(height: 24),
                  const ProfileSectionTitle(
                    title: 'Safety & preferences',
                    icon: Icons.tune_rounded,
                  ),
                  const SizedBox(height: 10),
                  const Text(
                    'Make your emergency tools work for you.',
                    style: TextStyle(color: AppPalette.textMuted),
                  ),
                  const SizedBox(height: 10),
                  if (user != null && data.evidenceAccess != null) ...[
                    _EvidenceSettingsCard(
                      access: data.evidenceAccess!,
                      changing: _changingEvidenceAccess,
                      onTap: () => _openEvidence(data.evidenceAccess!),
                      onChanged: (value) => _changeEvidenceAccess(
                        user,
                        data.evidenceAccess!,
                        value,
                      ),
                    ),
                    const SizedBox(height: 10),
                  ],
                  ProfileActionTile(
                    icon: Icons.emergency_share_outlined,
                    title: 'SOS settings',
                    subtitle: 'Manage your SOS message, recording and alerts.',
                    onTap: _openSosSettings,
                  ),
                  const SizedBox(height: 10),
                  ProfileActionTile(
                    icon: Icons.sms_outlined,
                    title: 'Emergency contacts',
                    subtitle: contactSubtitle,
                    onTap: _openContactSettings,
                  ),
                  const SizedBox(height: 10),
                  ProfileActionTile(
                    icon: Icons.verified_user_outlined,
                    title: 'Credibility',
                    subtitle: 'View your credibility score and history.',
                    onTap: () =>
                        Navigator.pushNamed(context, AppRoutes.credibility),
                  ),
                  const SizedBox(height: 10),
                  ProfileActionTile(
                    icon: Icons.notifications_outlined,
                    title: 'Notifications',
                    subtitle: 'View alerts and notification details.',
                    onTap: () =>
                        Navigator.pushNamed(context, AppRoutes.notifications),
                  ),
                  const SizedBox(height: 10),
                  ProfileActionTile(
                    icon: Icons.logout_rounded,
                    title: 'Log out',
                    subtitle: 'Sign out of your account.',
                    isDestructive: true,
                    onTap: () async {
                      final liveLocation = context
                          .read<LiveLocationSharingService>();
                      await liveLocation.stop();
                      if (!context.mounted) return;
                      await context.read<AuthProvider>().logout();
                    },
                  ),
                ],
              ),
            );
          },
        ),
      ),
      bottomNavigationBar: const MainBottomNavigation(selectedIndex: 4),
    );
  }
}

class _EvidencePinDialog extends StatefulWidget {
  const _EvidencePinDialog({required this.confirm});

  final bool confirm;

  @override
  State<_EvidencePinDialog> createState() => _EvidencePinDialogState();
}

class _EvidencePinDialogState extends State<_EvidencePinDialog> {
  final _pinController = TextEditingController();
  final _confirmController = TextEditingController();
  String? _error;
  bool _hidePin = true;
  bool _hideConfirmation = true;

  @override
  void dispose() {
    _pinController.dispose();
    _confirmController.dispose();
    super.dispose();
  }

  void _submit() {
    final pin = _pinController.text;
    final confirmation = _confirmController.text;
    if (!RegExp(r'^\d{6}$').hasMatch(pin)) {
      setState(() => _error = 'PIN must contain exactly 6 digits.');
      return;
    }
    if (widget.confirm && pin != confirmation) {
      setState(() => _error = 'The two PIN values do not match.');
      return;
    }
    Navigator.pop(context, (pin, widget.confirm ? confirmation : null));
  }

  @override
  Widget build(BuildContext context) => Dialog(
    insetPadding: const EdgeInsets.symmetric(horizontal: 24, vertical: 24),
    shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(28)),
    child: ConstrainedBox(
      constraints: const BoxConstraints(maxWidth: 400),
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(24),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Container(
              width: 72,
              height: 72,
              decoration: const BoxDecoration(
                color: Color(0xFFD9FAED),
                shape: BoxShape.circle,
              ),
              child: const Icon(
                Icons.shield_outlined,
                size: 36,
                color: AppPalette.text,
              ),
            ),
            const SizedBox(height: 18),
            Text(
              widget.confirm ? 'Create your Evidence PIN' : 'Enter your PIN',
              textAlign: TextAlign.center,
              style: Theme.of(context).textTheme.titleLarge?.copyWith(
                fontWeight: FontWeight.w800,
                color: AppPalette.text,
              ),
            ),
            const SizedBox(height: 8),
            Text(
              widget.confirm
                  ? 'Use 6 digits you can remember. This PIN protects all your evidence.'
                  : 'Confirm your existing PIN to turn Evidence back on.',
              textAlign: TextAlign.center,
              style: const TextStyle(color: AppPalette.textMuted, height: 1.4),
            ),
            const SizedBox(height: 24),
            _EvidencePinField(
              controller: _pinController,
              label: widget.confirm ? 'New PIN' : 'Evidence PIN',
              autofocus: true,
              obscureText: _hidePin,
              textInputAction: widget.confirm
                  ? TextInputAction.next
                  : TextInputAction.done,
              onVisibilityPressed: () => setState(() => _hidePin = !_hidePin),
              onChanged: (_) => setState(() => _error = null),
              onSubmitted: widget.confirm ? null : (_) => _submit(),
            ),
            if (widget.confirm) ...[
              const SizedBox(height: 14),
              _EvidencePinField(
                controller: _confirmController,
                label: 'Confirm new PIN',
                obscureText: _hideConfirmation,
                textInputAction: TextInputAction.done,
                onVisibilityPressed: () =>
                    setState(() => _hideConfirmation = !_hideConfirmation),
                onChanged: (_) => setState(() => _error = null),
                onSubmitted: (_) => _submit(),
              ),
            ],
            const SizedBox(height: 12),
            _PinLengthIndicator(length: _pinController.text.length),
            if (_error != null) ...[
              const SizedBox(height: 14),
              Container(
                width: double.infinity,
                padding: const EdgeInsets.symmetric(
                  horizontal: 12,
                  vertical: 10,
                ),
                decoration: BoxDecoration(
                  color: const Color(0xFFFFECEA),
                  borderRadius: BorderRadius.circular(12),
                ),
                child: Row(
                  children: [
                    const Icon(
                      Icons.error_outline,
                      size: 19,
                      color: Color(0xFFBA1A1A),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Text(
                        _error!,
                        style: const TextStyle(
                          color: Color(0xFFBA1A1A),
                          fontSize: 13,
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ],
            const SizedBox(height: 24),
            SizedBox(
              width: double.infinity,
              height: 50,
              child: FilledButton.icon(
                onPressed: _submit,
                icon: const Icon(Icons.lock_open_rounded),
                label: Text(
                  widget.confirm ? 'Create PIN & enable' : 'Verify & enable',
                ),
              ),
            ),
            const SizedBox(height: 8),
            TextButton(
              onPressed: () => Navigator.pop(context),
              child: const Text('Cancel'),
            ),
          ],
        ),
      ),
    ),
  );
}

class _ChangeEvidencePinDialog extends StatefulWidget {
  const _ChangeEvidencePinDialog();

  @override
  State<_ChangeEvidencePinDialog> createState() =>
      _ChangeEvidencePinDialogState();
}

class _ChangeEvidencePinDialogState extends State<_ChangeEvidencePinDialog> {
  final _currentPinController = TextEditingController();
  final _newPinController = TextEditingController();
  final _confirmationController = TextEditingController();
  String? _error;
  bool _hideCurrentPin = true;
  bool _hideNewPin = true;
  bool _hideConfirmation = true;

  @override
  void dispose() {
    _currentPinController.dispose();
    _newPinController.dispose();
    _confirmationController.dispose();
    super.dispose();
  }

  void _submit() {
    final currentPin = _currentPinController.text;
    final newPin = _newPinController.text;
    final confirmation = _confirmationController.text;
    final pinPattern = RegExp(r'^\d{6}$');
    if (!pinPattern.hasMatch(currentPin)) {
      setState(() => _error = 'Current PIN must contain exactly 6 digits.');
      return;
    }
    if (!pinPattern.hasMatch(newPin)) {
      setState(() => _error = 'New PIN must contain exactly 6 digits.');
      return;
    }
    if (newPin == currentPin) {
      setState(() => _error = 'New PIN must be different from current PIN.');
      return;
    }
    if (newPin != confirmation) {
      setState(() => _error = 'The two new PIN values do not match.');
      return;
    }
    Navigator.pop(context, (currentPin, newPin, confirmation));
  }

  @override
  Widget build(BuildContext context) => Dialog(
    insetPadding: const EdgeInsets.symmetric(horizontal: 24, vertical: 24),
    shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(28)),
    child: ConstrainedBox(
      constraints: const BoxConstraints(maxWidth: 400),
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(24),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Container(
              width: 72,
              height: 72,
              decoration: const BoxDecoration(
                color: Color(0xFFD9FAED),
                shape: BoxShape.circle,
              ),
              child: const Icon(
                Icons.pin_outlined,
                size: 36,
                color: AppPalette.text,
              ),
            ),
            const SizedBox(height: 18),
            Text(
              'Edit Evidence PIN',
              textAlign: TextAlign.center,
              style: Theme.of(context).textTheme.titleLarge?.copyWith(
                fontWeight: FontWeight.w800,
                color: AppPalette.text,
              ),
            ),
            const SizedBox(height: 8),
            const Text(
              'Verify your current PIN, then enter the new 6-digit PIN twice.',
              textAlign: TextAlign.center,
              style: TextStyle(color: AppPalette.textMuted, height: 1.4),
            ),
            const SizedBox(height: 24),
            _EvidencePinField(
              controller: _currentPinController,
              label: 'Current PIN',
              autofocus: true,
              obscureText: _hideCurrentPin,
              textInputAction: TextInputAction.next,
              onVisibilityPressed: () =>
                  setState(() => _hideCurrentPin = !_hideCurrentPin),
              onChanged: (_) => setState(() => _error = null),
            ),
            const SizedBox(height: 14),
            _EvidencePinField(
              controller: _newPinController,
              label: 'New PIN',
              obscureText: _hideNewPin,
              textInputAction: TextInputAction.next,
              onVisibilityPressed: () =>
                  setState(() => _hideNewPin = !_hideNewPin),
              onChanged: (_) => setState(() => _error = null),
            ),
            const SizedBox(height: 14),
            _EvidencePinField(
              controller: _confirmationController,
              label: 'Confirm new PIN',
              obscureText: _hideConfirmation,
              textInputAction: TextInputAction.done,
              onVisibilityPressed: () =>
                  setState(() => _hideConfirmation = !_hideConfirmation),
              onChanged: (_) => setState(() => _error = null),
              onSubmitted: (_) => _submit(),
            ),
            if (_error != null) ...[
              const SizedBox(height: 14),
              Container(
                width: double.infinity,
                padding: const EdgeInsets.symmetric(
                  horizontal: 12,
                  vertical: 10,
                ),
                decoration: BoxDecoration(
                  color: const Color(0xFFFFECEA),
                  borderRadius: BorderRadius.circular(12),
                ),
                child: Row(
                  children: [
                    const Icon(
                      Icons.error_outline,
                      size: 19,
                      color: Color(0xFFBA1A1A),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Text(
                        _error!,
                        style: const TextStyle(
                          color: Color(0xFFBA1A1A),
                          fontSize: 13,
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ],
            const SizedBox(height: 24),
            SizedBox(
              width: double.infinity,
              height: 50,
              child: FilledButton.icon(
                onPressed: _submit,
                icon: const Icon(Icons.lock_reset_outlined),
                label: const Text('Change Evidence PIN'),
              ),
            ),
            const SizedBox(height: 8),
            TextButton(
              onPressed: () => Navigator.pop(context),
              child: const Text('Cancel'),
            ),
          ],
        ),
      ),
    ),
  );
}

class _EvidencePinField extends StatelessWidget {
  const _EvidencePinField({
    required this.controller,
    required this.label,
    required this.obscureText,
    required this.textInputAction,
    required this.onVisibilityPressed,
    required this.onChanged,
    this.autofocus = false,
    this.onSubmitted,
  });

  final TextEditingController controller;
  final String label;
  final bool obscureText;
  final bool autofocus;
  final TextInputAction textInputAction;
  final VoidCallback onVisibilityPressed;
  final ValueChanged<String> onChanged;
  final ValueChanged<String>? onSubmitted;

  @override
  Widget build(BuildContext context) => TextField(
    controller: controller,
    autofocus: autofocus,
    obscureText: obscureText,
    obscuringCharacter: '•',
    keyboardType: TextInputType.number,
    textInputAction: textInputAction,
    inputFormatters: [FilteringTextInputFormatter.digitsOnly],
    maxLength: 6,
    textAlign: TextAlign.center,
    style: const TextStyle(
      fontSize: 24,
      fontWeight: FontWeight.w700,
      letterSpacing: 10,
    ),
    onChanged: onChanged,
    onSubmitted: onSubmitted,
    decoration: InputDecoration(
      labelText: label,
      counterText: '',
      filled: true,
      fillColor: const Color(0xFFF6F9F8),
      prefixIcon: const Icon(Icons.pin_outlined),
      suffixIcon: IconButton(
        tooltip: obscureText ? 'Show PIN' : 'Hide PIN',
        onPressed: onVisibilityPressed,
        icon: Icon(
          obscureText
              ? Icons.visibility_outlined
              : Icons.visibility_off_outlined,
        ),
      ),
      border: OutlineInputBorder(
        borderRadius: BorderRadius.circular(16),
        borderSide: BorderSide.none,
      ),
      enabledBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(16),
        borderSide: const BorderSide(color: AppPalette.border),
      ),
      focusedBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(16),
        borderSide: const BorderSide(color: AppPalette.text, width: 2),
      ),
    ),
  );
}

class _PinLengthIndicator extends StatelessWidget {
  const _PinLengthIndicator({required this.length});

  final int length;

  @override
  Widget build(BuildContext context) => Row(
    mainAxisAlignment: MainAxisAlignment.center,
    children: List.generate(
      6,
      (index) => AnimatedContainer(
        duration: const Duration(milliseconds: 180),
        width: index < length ? 22 : 8,
        height: 6,
        margin: const EdgeInsets.symmetric(horizontal: 3),
        decoration: BoxDecoration(
          color: index < length ? AppPalette.text : AppPalette.border,
          borderRadius: BorderRadius.circular(20),
        ),
      ),
    ),
  );
}

class _EvidenceSettingsCard extends StatelessWidget {
  const _EvidenceSettingsCard({
    required this.access,
    required this.changing,
    required this.onTap,
    required this.onChanged,
  });

  final EvidenceAccessStatus access;
  final bool changing;
  final VoidCallback onTap;
  final ValueChanged<bool> onChanged;

  @override
  Widget build(BuildContext context) => Card(
    elevation: 0,
    color: Colors.white,
    shape: RoundedRectangleBorder(
      borderRadius: BorderRadius.circular(18),
      side: const BorderSide(color: AppPalette.border),
    ),
    child: ListTile(
      contentPadding: const EdgeInsets.all(16),
      onTap: onTap,
      leading: Container(
        width: 48,
        height: 48,
        decoration: const BoxDecoration(
          color: Color(0xFFFFF3D6),
          shape: BoxShape.circle,
        ),
        child: Icon(
          access.isEnabled
              ? Icons.folder_special_outlined
              : Icons.folder_off_outlined,
          color: const Color(0xFFF59E0B),
        ),
      ),
      title: const Text(
        'Evidence Management',
        style: TextStyle(fontWeight: FontWeight.w800),
      ),
      subtitle: Text(
        access.isEnabled
            ? 'ON · PIN required to open'
            : 'OFF · Evidence remains safely stored',
      ),
      trailing: changing
          ? const SizedBox.square(
              dimension: 24,
              child: CircularProgressIndicator(strokeWidth: 2),
            )
          : Switch(value: access.isEnabled, onChanged: onChanged),
    ),
  );
}

class _ProfileData {
  const _ProfileData({required this.user, required this.evidenceAccess});

  final UserModel? user;
  final EvidenceAccessStatus? evidenceAccess;
}

class _UserInfoSection extends StatelessWidget {
  const _UserInfoSection({required this.user});
  final UserModel? user;

  @override
  Widget build(BuildContext context) {
    if (user == null) return const SizedBox();
    return Card(
      elevation: 0,
      color: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(24),
        side: const BorderSide(color: AppPalette.border),
      ),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 12),
        child: Column(
          children: [
            const Padding(
              padding: EdgeInsets.fromLTRB(18, 6, 18, 14),
              child: ProfileSectionTitle(
                title: 'Personal information',
                icon: Icons.badge_outlined,
              ),
            ),
            _InfoRow(
              icon: Icons.email_outlined,
              label: 'Email',
              value: user!.email,
            ),
            const Divider(height: 1, indent: 56),
            _InfoRow(
              icon: Icons.phone_outlined,
              label: 'Phone',
              value: user!.phoneNumber ?? 'Not provided',
            ),
            const Divider(height: 1, indent: 56),
            _InfoRow(
              icon: Icons.person_outline,
              label: 'Account Type',
              value: user!.userType,
            ),
            const Divider(height: 1, indent: 56),
            _InfoRow(
              icon: Icons.star_outline,
              label: 'Credibility Score',
              value: '${user!.credibilityScore} pts',
              trailing: IconButton(
                icon: const Icon(
                  Icons.chevron_right_rounded,
                  color: AppPalette.text,
                ),
                onPressed: () =>
                    Navigator.pushNamed(context, AppRoutes.credibility),
              ),
            ),
            if (user!.userType == 'Supporter' ||
                (user!.supportPoints != null && user!.supportPoints! > 0)) ...[
              const Divider(height: 1, indent: 56),
              _InfoRow(
                icon: Icons.volunteer_activism_outlined,
                label: 'Support Points',
                value: '${user!.supportPoints ?? 0} pts',
                trailing: IconButton(
                  icon: const Icon(
                    Icons.chevron_right_rounded,
                    color: Color(0xFF0284C7),
                  ),
                  onPressed: () =>
                      Navigator.pushNamed(context, AppRoutes.credibility),
                ),
              ),
            ],
            if (user!.userType == 'Customer') ...[
              const Divider(height: 1, indent: 56),
              _InfoRow(
                icon: Icons.transgender_outlined,
                label: 'Gender',
                value: user!.gender ?? 'Not provided',
              ),
              const Divider(height: 1, indent: 56),
              _InfoRow(
                icon: Icons.calendar_today_outlined,
                label: 'Date of Birth',
                value: user!.dateOfBirth != null
                    ? user!.dateOfBirth!.split('T')[0]
                    : 'Not provided',
              ),
              const Divider(height: 1, indent: 56),
              _InfoRow(
                icon: Icons.home_outlined,
                label: 'Address',
                value: user!.address ?? 'Not provided',
              ),
            ],
          ],
        ),
      ),
    );
  }
}

class _InfoRow extends StatelessWidget {
  const _InfoRow({
    required this.icon,
    required this.label,
    required this.value,
    this.trailing,
  });

  final IconData icon;
  final String label;
  final String value;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) {
    return ListTile(
      dense: true,
      leading: Container(
        width: 34,
        height: 34,
        decoration: BoxDecoration(
          color: AppPalette.primarySoft,
          borderRadius: BorderRadius.circular(11),
        ),
        child: Icon(icon, size: 18, color: const Color(0xFF6F8C38)),
      ),
      title: Text(
        label,
        style: const TextStyle(color: AppPalette.textMuted, fontSize: 12),
      ),
      subtitle: Text(
        value,
        style: const TextStyle(
          color: AppPalette.text,
          fontSize: 14,
          fontWeight: FontWeight.w600,
        ),
      ),
      trailing: trailing,
    );
  }
}
