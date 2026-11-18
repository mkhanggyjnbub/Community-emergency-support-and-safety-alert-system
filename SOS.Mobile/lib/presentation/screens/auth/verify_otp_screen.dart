import '../../../data/repositories/auth_repository.dart';
import 'dart:async';
import 'package:material_ui/material_ui.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../providers/auth_provider.dart';

class VerifyOtpScreen extends StatefulWidget {
  const VerifyOtpScreen({super.key, required this.email});

  final String email;

  @override
  State<VerifyOtpScreen> createState() => _VerifyOtpScreenState();
}

class _VerifyOtpScreenState extends State<VerifyOtpScreen> {
  final _otpController = TextEditingController();
  Timer? _resendTimer;
  int _secondsLeft = 60;
  bool _verificationComplete = false;
  bool _restoring = true, _sessionMissing = false;
  DateTime? _codeExpiresAt;
  bool get _codeExpired =>
      _codeExpiresAt != null &&
      !DateTime.now().toUtc().isBefore(_codeExpiresAt!);
  Future<void> _restoreProgress() async {
    final auth = context.read<AuthProvider>();
    await auth.restorePendingRegistration();
    if (!mounted) return;
    final saved = auth.pendingRegistration;
    setState(() {
      _restoring = false;
      _sessionMissing =
          auth.repository is RegistrationRecoveryRepository &&
          (saved == null || saved.email != widget.email.trim().toLowerCase());
      if (saved != null && saved.email == widget.email.trim().toLowerCase()) {
        _codeExpiresAt = saved.expiresAt;
        _startCooldown(
          (saved.resendAt.difference(DateTime.now().toUtc()).inMilliseconds /
                  1000)
              .ceil()
              .clamp(0, 60),
        );
      } else {
        _startCooldown();
      }
    });
  }

  Future<void> _cancelVerification() async {
    final success = await context
        .read<AuthProvider>()
        .cancelPendingRegistration();
    if (!mounted || !success) return;
    Navigator.of(context).popUntil((route) => route.isFirst);
  }

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) _restoreProgress();
    });
  }

  void _startCooldown([int seconds = 60]) {
    _resendTimer?.cancel();
    final deadline = DateTime.now().add(Duration(seconds: seconds));
    _secondsLeft = seconds;
    _resendTimer = Timer.periodic(const Duration(seconds: 1), (timer) {
      if (!mounted) {
        timer.cancel();
        return;
      }
      setState(
        () => _secondsLeft =
            (deadline.difference(DateTime.now()).inMilliseconds / 1000)
                .ceil()
                .clamp(0, seconds),
      );
      if (_secondsLeft == 0) timer.cancel();
    });
  }

  Future<void> _resendOtp() async {
    final provider = context.read<AuthProvider>();
    final success = await provider.resendRegistrationOtp(widget.email);
    if (!mounted) return;
    if (success) {
      _otpController.clear();
      setState(() {
        _codeExpiresAt = provider.pendingRegistration?.expiresAt;
        _startCooldown();
      });
    } else if (provider.retryAfterSeconds != null) {
      setState(() => _startCooldown(provider.retryAfterSeconds!));
    }
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          success
              ? 'A new OTP has been sent.'
              : provider.error ?? 'Could not resend OTP',
        ),
      ),
    );
  }

  @override
  void dispose() {
    _resendTimer?.cancel();
    _otpController.dispose();
    super.dispose();
  }

  void _handleVerify() async {
    if (_verificationComplete ||
        _restoring ||
        _sessionMissing ||
        context.read<AuthProvider>().isLoading) {
      return;
    }
    if (_codeExpired) {
      setState(() {});
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Your code has expired. Request a new OTP.'),
        ),
      );
      return;
    }
    final otp = _otpController.text.trim();

    if (!RegExp(r'^\d{6}$').hasMatch(otp)) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Please enter exactly 6 digits')),
      );
      return;
    }

    final authProvider = context.read<AuthProvider>();
    final success = await authProvider.verifyOtp(widget.email, otp);

    if (!mounted) return;

    if (success) {
      setState(() => _verificationComplete = true);
      _resendTimer?.cancel();
      await showDialog<void>(
        context: context,
        barrierDismissible: false,
        builder: (dialogContext) => PopScope(
          canPop: false,
          child: AlertDialog(
            title: const Text('Registration successful'),
            content: const Text(
              'Your account has been created. Please sign in to continue.',
            ),
            actions: [
              TextButton(
                onPressed: () => Navigator.of(dialogContext).pop(),
                child: const Text('OK'),
              ),
            ],
          ),
        ),
      );
      if (!mounted) return;
      Navigator.of(context).pushNamedAndRemoveUntil('/login', (route) => false);
    } else {
      final error = authProvider.error ?? 'OTP Verification failed';
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(SnackBar(content: Text(error)));
    }
  }

  @override
  Widget build(BuildContext context) {
    final isLoading = context.watch<AuthProvider>().isLoading;
    final blocked = isLoading || _verificationComplete || _restoring;

    return Scaffold(
      backgroundColor: AppPalette.ground,
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Verify Email'),
      ),
      body: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.symmetric(horizontal: 24.0, vertical: 8.0),
          child: Column(
            mainAxisAlignment: MainAxisAlignment.center,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Card(
                elevation: 0,
                shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(26),
                  side: const BorderSide(color: AppPalette.border),
                ),
                color: Colors.white,
                child: Padding(
                  padding: const EdgeInsets.all(32.0),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      // Logo
                      Container(
                        width: 60,
                        height: 60,
                        margin: const EdgeInsets.only(bottom: 24),
                        decoration: BoxDecoration(
                          gradient: const LinearGradient(
                            colors: [AppPalette.primary, AppPalette.headerEnd],
                          ),
                          borderRadius: BorderRadius.circular(18),
                        ),
                        child: const Center(
                          child: Icon(
                            Icons.mark_email_read,
                            color: Colors.white,
                            size: 32,
                          ),
                        ),
                      ),

                      const Text(
                        'Verify Email',
                        textAlign: TextAlign.center,
                        style: TextStyle(
                          fontSize: 24,
                          fontWeight: FontWeight.w600,
                          color: Color(0xFF1E293B),
                        ),
                      ),
                      const SizedBox(height: 16),

                      Text(
                        'We\'ve sent a 6-digit verification code to:\n${widget.email}',
                        textAlign: TextAlign.center,
                        style: const TextStyle(
                          fontSize: 14,
                          color: Color(0xFF475569),
                          height: 1.5,
                        ),
                      ),
                      const SizedBox(height: 32),

                      // OTP Input
                      const Text(
                        'Verification Code',
                        style: TextStyle(
                          fontSize: 14,
                          fontWeight: FontWeight.w500,
                          color: Color(0xFF334155),
                        ),
                      ),
                      const SizedBox(height: 8),
                      TextField(
                        controller: _otpController,
                        inputFormatters: [
                          FilteringTextInputFormatter.digitsOnly,
                        ],
                        enabled: !blocked,
                        keyboardType: TextInputType.number,
                        textAlign: TextAlign.center,
                        style: const TextStyle(
                          fontSize: 24,
                          letterSpacing: 8.0,
                          fontWeight: FontWeight.bold,
                        ),
                        decoration: InputDecoration(
                          hintText: '000000',
                          hintStyle: const TextStyle(
                            color: Color(0xFFCBD5E1),
                            letterSpacing: 8.0,
                          ),
                          filled: true,
                          fillColor: const Color(0xFFF8FAFC),
                          border: OutlineInputBorder(
                            borderRadius: BorderRadius.circular(8),
                            borderSide: const BorderSide(
                              color: Color(0xFFE2E8F0),
                            ),
                          ),
                          enabledBorder: OutlineInputBorder(
                            borderRadius: BorderRadius.circular(8),
                            borderSide: const BorderSide(
                              color: Color(0xFFE2E8F0),
                            ),
                          ),
                          focusedBorder: OutlineInputBorder(
                            borderRadius: BorderRadius.circular(8),
                            borderSide: const BorderSide(
                              color: AppPalette.primaryDark,
                            ),
                          ),
                          contentPadding: const EdgeInsets.symmetric(
                            horizontal: 16,
                            vertical: 16,
                          ),
                        ),
                        maxLength: 6,
                      ),
                      const SizedBox(height: 24),

                      TextButton(
                        onPressed:
                            blocked || _sessionMissing || _secondsLeft > 0
                            ? null
                            : _resendOtp,
                        child: Text(
                          _secondsLeft > 0
                              ? 'Resend OTP in ${_secondsLeft}s'
                              : 'Resend OTP',
                        ),
                      ),

                      if (_restoring) const LinearProgressIndicator(),
                      if (_sessionMissing)
                        const Text(
                          'This verification session is no longer available. Please register again.',
                        ),
                      if (_codeExpired && !_sessionMissing)
                        const Text(
                          'Your code has expired. Request a new OTP to continue.',
                        ),
                      if (context
                              .watch<AuthProvider>()
                              .registrationRecoveryWarning
                          case final warning?)
                        Text(warning),
                      // Verify Button
                      ElevatedButton(
                        onPressed: blocked || _sessionMissing || _codeExpired
                            ? null
                            : _handleVerify,
                        style: ElevatedButton.styleFrom(
                          backgroundColor: AppPalette.primaryDark,
                          foregroundColor: Colors.white,
                          elevation: 0,
                          padding: const EdgeInsets.symmetric(vertical: 16),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(8),
                          ),
                          disabledBackgroundColor: const Color(0xFF94A3B8),
                        ),
                        child: isLoading
                            ? const SizedBox(
                                height: 20,
                                width: 20,
                                child: CircularProgressIndicator(
                                  strokeWidth: 2,
                                  valueColor: AlwaysStoppedAnimation<Color>(
                                    Colors.white,
                                  ),
                                ),
                              )
                            : const Text(
                                'Verify & Continue',
                                style: TextStyle(
                                  fontSize: 16,
                                  fontWeight: FontWeight.w600,
                                ),
                              ),
                      ),
                      TextButton(
                        onPressed: blocked ? null : _cancelVerification,
                        child: const Text('Cancel verification'),
                      ),
                    ],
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
