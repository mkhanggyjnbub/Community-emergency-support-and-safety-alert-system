import 'dart:async';

import '../../components/logout_action_tile.dart';
import 'package:material_ui/material_ui.dart';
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
import '../../components/main_tabs.dart';
import '../../components/display_skeleton.dart';
import '../../components/notification_bell.dart';
import '../evidence/evidence_management_screen.dart';
import 'personal_information_screen.dart';

class SettingsScreen extends StatefulWidget {
  const SettingsScreen({super.key});

  @override
  State<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends State<SettingsScreen> {
  late Future<_ProfileData> _profileData;
  bool _changingEvidenceAccess = false;
  bool _changingEvidencePin = false;
  bool _recoveringEvidencePin = false;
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

  Widget _logoutTile() {
    final sharing = context.read<LiveLocationSharingService>();
    final auth = context.watch<AuthProvider>();
    return LogoutActionTile(
      key: const ValueKey('profile-logout-action'),
      enabled: !auth.isLoading,
      prepareLogout: () =>
          sharing.stop(requestTimeout: const Duration(seconds: 3)),
      logout: auth.logout,
    );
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
    setState(() {
      _profileData = _loadProfile();
    });
  }

  Future<void> _openContactSettings() async {
    await Navigator.pushNamed(context, AppRoutes.contactSettings);
    if (!mounted) return;
    await context.read<SessionProvider>().refreshProfile();
    if (!mounted) return;
    setState(() {
      _profileData = _loadProfile();
    });
    await _loadContactSummary();
  }

  Future<void> _openPersonalInformation(UserModel user) async {
    await context.read<ProfileProvider>().fetchProfile(force: true);
    if (!mounted) return;
    final latest = context.read<SessionProvider>().currentUser;
    if (latest == null || latest.id != user.id) return;
    await Navigator.of(context).push(
      MaterialPageRoute(builder: (_) => const PersonalInformationScreen()),
    );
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
      setState(() {
        _profileData = _loadProfile();
      });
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

  Future<void> _recoverEvidencePin(UserModel user) async {
    if (_recoveringEvidencePin) return;
    if (!context.read<ConnectivityProvider>().isOnline) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Connect to the internet to recover the Evidence PIN.'),
        ),
      );
      return;
    }

    final provider = context.read<EvidenceProvider>();
    setState(() => _recoveringEvidencePin = true);
    try {
      final expiresInSeconds = await provider.requestPinRecovery(user.id);
      if (!mounted) return;
      final recoveryToken = await showDialog<String>(
        context: context,
        barrierDismissible: false,
        builder: (_) => _EvidenceRecoveryOtpDialog(
          email: user.email,
          initialSeconds: expiresInSeconds,
          onVerify: (otp) => provider.verifyPinRecoveryOtp(user.id, otp),
          onResend: () => provider.requestPinRecovery(user.id),
        ),
      );
      if (recoveryToken == null || !mounted) return;

      final pins = await showDialog<(String, String)>(
        context: context,
        barrierDismissible: false,
        builder: (_) => const _ResetEvidencePinDialog(),
      );
      if (pins == null || !mounted) return;
      await provider.resetPin(user.id, recoveryToken, pins.$1, pins.$2);
      if (!mounted) return;
      setState(() {
        _profileData = _loadProfile();
      });
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('A new Evidence PIN has been created.')),
      );
    } catch (error) {
      if (!mounted) return;
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(SnackBar(content: Text(_evidenceRecoveryError(error))));
    } finally {
      if (mounted) setState(() => _recoveringEvidencePin = false);
    }
  }

  String _evidenceRecoveryError(Object error) => error is AppFailure
      ? error.message
      : 'Unable to recover the Evidence PIN. Please try again.';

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
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Profile'),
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
        actions: const [NotificationBell(), SizedBox(width: 6)],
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
                      onTap: () => _openPersonalInformation(user),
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
                  const ProfileSectionTitle(
                    title: 'COMMUNITY CREDIBILITY',
                    icon: Icons.verified_user_outlined,
                  ),
                  const SizedBox(height: 10),
                  if (user != null &&
                      [
                        'customer',
                        'supporter',
                      ].contains(user.userType.toLowerCase()))
                    ProfileActionTile(
                      icon: Icons.badge_outlined,
                      title: 'Identity verification · eKYC',
                      subtitle:
                          'Document and face checks · verification status',
                      onTap: () => Navigator.pushNamed(context, AppRoutes.ekyc),
                    ),
                  if (user?.userType == 'Customer')
                    ProfileActionTile(
                      icon: user?.supporterStatus?.toLowerCase() == 'demoted'
                          ? Icons.lock_clock_outlined
                          : Icons.volunteer_activism_outlined,
                      title: user?.supporterStatus?.toLowerCase() == 'demoted'
                          ? 'Supporter reinstatement'
                          : 'Register as Supporter',
                      subtitle:
                          user?.supporterStatus?.toLowerCase() == 'demoted'
                          ? 'View reinstatement eligibility and cooldown'
                          : 'Verified identity required',
                      onTap: () => Navigator.pushNamed(
                        context,
                        AppRoutes.supporterRegistration,
                      ),
                    ),
                  ProfileActionTile(
                    key: const ValueKey('community-credibility-tile'),
                    icon: Icons.verified_user_outlined,
                    title: 'Community Credibility',
                    subtitle:
                        user?.userType.toLowerCase() == 'supporter' ||
                            user?.supportPoints != null
                        ? 'Credibility: ${user?.credibilityScore ?? 0} / 100 · Support Points: ${user?.supportPoints ?? 0}'
                        : 'Credibility: ${user?.credibilityScore ?? 0} / 100 · View details',
                    onTap: () =>
                        Navigator.pushNamed(context, AppRoutes.credibility),
                  ),
                  const SizedBox(height: 24),
                  const ProfileSectionTitle(
                    title: 'SETTING',
                    icon: Icons.shield_outlined,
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
                    key: const ValueKey('iot-devices-tile'),
                    icon: Icons.bluetooth_outlined,
                    title: 'IoT devices',
                    subtitle: 'Connect and manage your ESP32 Bluetooth device.',
                    onTap: () =>
                        Navigator.pushNamed(context, AppRoutes.iotDevices),
                  ),
                  const SizedBox(height: 10),
                  ProfileActionTile(
                    icon: Icons.sms_outlined,
                    title: 'Emergency contacts',
                    subtitle: contactSubtitle,
                    onTap: _openContactSettings,
                  ),
                  const SizedBox(height: 24),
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
                    const SizedBox(height: 10),
                    ProfileActionTile(
                      key: const ValueKey('forgot-evidence-pin-tile'),
                      icon: Icons.mark_email_unread_outlined,
                      title: _recoveringEvidencePin
                          ? 'Sending recovery OTP...'
                          : 'Forgot Evidence PIN',
                      subtitle:
                          'Verify a 60-second email OTP, then create a new PIN',
                      onTap: () => _recoverEvidencePin(user),
                    ),
                  ],
                  const SizedBox(height: 10),
                  _logoutTile(),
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

class _EvidenceRecoveryOtpDialog extends StatefulWidget {
  const _EvidenceRecoveryOtpDialog({
    required this.email,
    required this.initialSeconds,
    required this.onVerify,
    required this.onResend,
  });

  final String email;
  final int initialSeconds;
  final Future<String> Function(String otp) onVerify;
  final Future<int> Function() onResend;

  @override
  State<_EvidenceRecoveryOtpDialog> createState() =>
      _EvidenceRecoveryOtpDialogState();
}

class _EvidenceRecoveryOtpDialogState
    extends State<_EvidenceRecoveryOtpDialog> {
  final _otpController = TextEditingController();
  Timer? _timer;
  late int _secondsLeft;
  bool _submitting = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _startCountdown(widget.initialSeconds);
  }

  @override
  void dispose() {
    _timer?.cancel();
    _otpController.dispose();
    super.dispose();
  }

  void _startCountdown(int seconds) {
    _timer?.cancel();
    _secondsLeft = seconds.clamp(1, 60);
    _timer = Timer.periodic(const Duration(seconds: 1), (timer) {
      if (!mounted) return;
      if (_secondsLeft <= 1) {
        timer.cancel();
        setState(() => _secondsLeft = 0);
      } else {
        setState(() => _secondsLeft--);
      }
    });
  }

  Future<void> _verify() async {
    if (_submitting) return;
    final otp = _otpController.text.trim();
    if (_secondsLeft == 0) {
      setState(() => _error = 'This OTP has expired. Send a new code.');
      return;
    }
    if (!RegExp(r'^\d{6}$').hasMatch(otp)) {
      setState(() => _error = 'OTP must contain exactly 6 digits.');
      return;
    }
    setState(() {
      _submitting = true;
      _error = null;
    });
    try {
      final recoveryToken = await widget.onVerify(otp);
      if (mounted) Navigator.pop(context, recoveryToken);
    } catch (error) {
      if (mounted) {
        setState(() {
          _error = error is AppFailure
              ? error.message
              : 'Unable to verify the OTP.';
        });
      }
    } finally {
      if (mounted) setState(() => _submitting = false);
    }
  }

  Future<void> _resend() async {
    if (_submitting || _secondsLeft > 0) return;
    setState(() {
      _submitting = true;
      _error = null;
    });
    try {
      final seconds = await widget.onResend();
      if (!mounted) return;
      _otpController.clear();
      setState(() => _startCountdown(seconds));
    } catch (error) {
      if (mounted) {
        setState(() {
          _error = error is AppFailure
              ? error.message
              : 'Unable to send a new OTP.';
        });
      }
    } finally {
      if (mounted) setState(() => _submitting = false);
    }
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    key: const ValueKey('evidence-recovery-otp-dialog'),
    icon: const Icon(Icons.mark_email_read_outlined, size: 36),
    title: const Text('Verify your email'),
    content: SizedBox(
      width: 360,
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Text(
            'Enter the 6-digit OTP sent to ${widget.email}. The code expires in 60 seconds.',
            textAlign: TextAlign.center,
          ),
          const SizedBox(height: 18),
          TextField(
            key: const ValueKey('evidence-recovery-otp-field'),
            controller: _otpController,
            autofocus: true,
            keyboardType: TextInputType.number,
            textInputAction: TextInputAction.done,
            inputFormatters: [FilteringTextInputFormatter.digitsOnly],
            maxLength: 6,
            textAlign: TextAlign.center,
            onChanged: (_) => setState(() => _error = null),
            onSubmitted: (_) => _verify(),
            decoration: InputDecoration(
              labelText: 'Email OTP',
              counterText: '',
              helperText: _secondsLeft > 0
                  ? 'Expires in ${_secondsLeft}s'
                  : 'OTP expired',
            ),
          ),
          if (_error != null) ...[
            const SizedBox(height: 10),
            Text(
              _error!,
              key: const ValueKey('evidence-recovery-otp-error'),
              style: TextStyle(color: Theme.of(context).colorScheme.error),
              textAlign: TextAlign.center,
            ),
          ],
        ],
      ),
    ),
    actions: [
      TextButton(
        onPressed: _submitting ? null : () => Navigator.pop(context),
        child: const Text('Cancel'),
      ),
      TextButton(
        key: const ValueKey('resend-evidence-recovery-otp-button'),
        onPressed: _submitting || _secondsLeft > 0 ? null : _resend,
        child: const Text('Send new OTP'),
      ),
      FilledButton(
        key: const ValueKey('verify-evidence-recovery-otp-button'),
        onPressed: _submitting || _secondsLeft == 0 ? null : _verify,
        child: Text(_submitting ? 'Verifying…' : 'Verify OTP'),
      ),
    ],
  );
}

class _ResetEvidencePinDialog extends StatefulWidget {
  const _ResetEvidencePinDialog();

  @override
  State<_ResetEvidencePinDialog> createState() =>
      _ResetEvidencePinDialogState();
}

class _ResetEvidencePinDialogState extends State<_ResetEvidencePinDialog> {
  final _pinController = TextEditingController();
  final _confirmationController = TextEditingController();
  bool _hidePin = true;
  bool _hideConfirmation = true;
  String? _error;

  @override
  void dispose() {
    _pinController.dispose();
    _confirmationController.dispose();
    super.dispose();
  }

  void _submit() {
    final pin = _pinController.text;
    final confirmation = _confirmationController.text;
    if (!RegExp(r'^\d{6}$').hasMatch(pin)) {
      setState(() => _error = 'PIN must contain exactly 6 digits.');
      return;
    }
    if (pin != confirmation) {
      setState(() => _error = 'The two new PIN values do not match.');
      return;
    }
    Navigator.pop(context, (pin, confirmation));
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    key: const ValueKey('reset-evidence-pin-dialog'),
    icon: const Icon(Icons.lock_reset_outlined, size: 36),
    title: const Text('Create a new Evidence PIN'),
    content: SizedBox(
      width: 360,
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const Text(
            'Enter the same 6-digit PIN twice.',
            textAlign: TextAlign.center,
          ),
          const SizedBox(height: 18),
          _EvidencePinField(
            controller: _pinController,
            label: 'New PIN',
            autofocus: true,
            obscureText: _hidePin,
            textInputAction: TextInputAction.next,
            onVisibilityPressed: () => setState(() => _hidePin = !_hidePin),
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
            const SizedBox(height: 10),
            Text(
              _error!,
              key: const ValueKey('reset-evidence-pin-error'),
              style: TextStyle(color: Theme.of(context).colorScheme.error),
            ),
          ],
        ],
      ),
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: const Text('Cancel'),
      ),
      FilledButton(
        key: const ValueKey('confirm-reset-evidence-pin-button'),
        onPressed: _submit,
        child: const Text('Create new PIN'),
      ),
    ],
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
      fillColor: AppPalette.ground,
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
