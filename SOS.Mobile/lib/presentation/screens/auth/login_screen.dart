import 'pending_registration_card.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../providers/auth_provider.dart';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key, this.onContinueAsGuest});

  final VoidCallback? onContinueAsGuest;

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _formKey = GlobalKey<FormState>();
  final _emailController = TextEditingController();
  final _passwordController = TextEditingController();
  bool _hidePassword = true;
  bool _isGoogleSigningIn = false;
  String? _googleFeedback;

  @override
  void dispose() {
    _emailController.dispose();
    _passwordController.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (_isGoogleSigningIn || context.read<AuthProvider>().isSubmitting) return;
    FocusScope.of(context).unfocus();
    if (_formKey.currentState?.validate() != true) return;
    await context.read<AuthProvider>().login(
      _emailController.text,
      _passwordController.text,
    );
  }

  Future<void> _submitGoogle() async {
    final auth = context.read<AuthProvider>();
    if (_isGoogleSigningIn || auth.isSubmitting) return;
    FocusScope.of(context).unfocus();
    setState(() {
      _isGoogleSigningIn = true;
      _googleFeedback = null;
    });
    try {
      // Google sign-in does not require the email/password form to be valid.
      // The optional password is used only for secure existing-account linking.
      final signedIn = await auth.loginWithGoogle(_passwordController.text);
      if (mounted && !signedIn && auth.errorMessage == null) {
        setState(
          () => _googleFeedback =
              'Google sign-in was canceled or did not complete. Please try again.',
        );
      }
    } finally {
      if (mounted) setState(() => _isGoogleSigningIn = false);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    backgroundColor: AppPalette.ground,
    body: DecoratedBox(
      decoration: const BoxDecoration(
        gradient: LinearGradient(
          begin: Alignment.topCenter,
          end: Alignment.bottomCenter,
          colors: [
            AppPalette.headerStart,
            AppPalette.headerEnd,
            AppPalette.ground,
          ],
          stops: [0, 0.22, 0.48],
        ),
      ),
      child: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.fromLTRB(20, 36, 20, 28),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 420),
              child: Card(
                elevation: 4,
                shadowColor: const Color(0x29133B2E),
                color: Colors.white,
                shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(28),
                  side: const BorderSide(color: AppPalette.border),
                ),
                child: Padding(
                  padding: const EdgeInsets.all(28),
                  child: AutofillGroup(
                    child: Form(
                      key: _formKey,
                      child: Column(
                        mainAxisSize: MainAxisSize.min,
                        crossAxisAlignment: CrossAxisAlignment.stretch,
                        children: [
                          Center(
                            child: Container(
                              width: 76,
                              height: 76,
                              decoration: BoxDecoration(
                                gradient: const LinearGradient(
                                  begin: Alignment.topLeft,
                                  end: Alignment.bottomRight,
                                  colors: [
                                    AppPalette.primary,
                                    Color(0xFF22B760),
                                  ],
                                ),
                                borderRadius: BorderRadius.circular(24),
                                border: Border.all(
                                  color: Colors.white,
                                  width: 4,
                                ),
                                boxShadow: const [
                                  BoxShadow(
                                    color: Color(0x3322A564),
                                    blurRadius: 18,
                                    offset: Offset(0, 8),
                                  ),
                                ],
                              ),
                              child: const Icon(
                                Icons.groups_rounded,
                                size: 42,
                                color: Colors.white,
                              ),
                            ),
                          ),
                          const SizedBox(height: 20),
                          Text(
                            'Sign In',
                            textAlign: TextAlign.center,
                            style: Theme.of(context).textTheme.headlineSmall
                                ?.copyWith(fontWeight: FontWeight.w800),
                          ),
                          const SizedBox(height: 8),
                          const Text(
                            'Access your community safety and emergency support network.',
                            textAlign: TextAlign.center,
                            style: TextStyle(color: Color(0xFF64748B)),
                          ),
                          const SizedBox(height: 28),
                          TextFormField(
                            key: const ValueKey('login-email'),
                            controller: _emailController,
                            keyboardType: TextInputType.emailAddress,
                            textInputAction: TextInputAction.next,
                            autofillHints: const [AutofillHints.username],
                            autocorrect: false,
                            decoration: const InputDecoration(
                              labelText: 'Email address',
                              prefixIcon: Icon(Icons.email_outlined),
                              border: OutlineInputBorder(),
                            ),
                            validator: (value) {
                              final email = value?.trim() ?? '';
                              if (email.isEmpty) return 'Email is required.';
                              if (!RegExp(
                                r'^[^@\s]+@[^@\s]+\.[^@\s]+$',
                              ).hasMatch(email)) {
                                return 'Email is not valid.';
                              }
                              return null;
                            },
                          ),
                          const SizedBox(height: 16),
                          TextFormField(
                            key: const ValueKey('login-password'),
                            controller: _passwordController,
                            obscureText: _hidePassword,
                            textInputAction: TextInputAction.done,
                            autofillHints: const [AutofillHints.password],
                            onFieldSubmitted: (_) => _submit(),
                            decoration: InputDecoration(
                              labelText: 'Password',
                              prefixIcon: const Icon(Icons.lock_outline),
                              suffixIcon: IconButton(
                                tooltip: _hidePassword
                                    ? 'Show password'
                                    : 'Hide password',
                                onPressed: () => setState(
                                  () => _hidePassword = !_hidePassword,
                                ),
                                icon: Icon(
                                  _hidePassword
                                      ? Icons.visibility_outlined
                                      : Icons.visibility_off_outlined,
                                ),
                              ),
                              border: const OutlineInputBorder(),
                            ),
                            validator: (value) => value?.isNotEmpty == true
                                ? null
                                : 'Password is required.',
                          ),
                          Align(
                            alignment: Alignment.centerRight,
                            child: TextButton(
                              onPressed: () => Navigator.pushNamed(
                                context,
                                AppRoutes.forgotPassword,
                              ),
                              child: const Text('Forgot password?'),
                            ),
                          ),
                          Consumer<AuthProvider>(
                            builder: (_, auth, _) => Column(
                              crossAxisAlignment: CrossAxisAlignment.stretch,
                              children: [
                                SizedBox(
                                  height: 52,
                                  child: FilledButton(
                                    key: const ValueKey('login-submit'),
                                    onPressed:
                                        auth.isSubmitting || _isGoogleSigningIn
                                        ? null
                                        : _submit,
                                    child:
                                        auth.isSubmitting && !_isGoogleSigningIn
                                        ? const SizedBox.square(
                                            dimension: 22,
                                            child: CircularProgressIndicator(
                                              strokeWidth: 2,
                                              color: Colors.white,
                                            ),
                                          )
                                        : const Text('Sign in'),
                                  ),
                                ),
                                const SizedBox(height: 12),
                                OutlinedButton.icon(
                                  key: const ValueKey('google-login'),
                                  onPressed:
                                      auth.isSubmitting || _isGoogleSigningIn
                                      ? null
                                      : _submitGoogle,
                                  style: OutlinedButton.styleFrom(
                                    minimumSize: const Size.fromHeight(56),
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 16,
                                      vertical: 14,
                                    ),
                                    backgroundColor: AppPalette.primarySoft,
                                    foregroundColor: AppPalette.primaryInk,
                                    side: const BorderSide(
                                      color: AppPalette.border,
                                      width: 1.5,
                                    ),
                                    textStyle: const TextStyle(
                                      fontSize: 14,
                                      fontWeight: FontWeight.w700,
                                    ),
                                  ),
                                  icon: _isGoogleSigningIn
                                      ? const SizedBox.square(
                                          dimension: 20,
                                          child: CircularProgressIndicator(
                                            strokeWidth: 2,
                                          ),
                                        )
                                      : const Icon(
                                          Icons.account_circle_outlined,
                                          size: 22,
                                        ),
                                  label: Text(
                                    _isGoogleSigningIn
                                        ? 'Connecting to Google…'
                                        : 'Sign in with Google',
                                  ),
                                ),
                                if (_googleFeedback != null) ...[
                                  const SizedBox(height: 8),
                                  Semantics(
                                    liveRegion: true,
                                    child: Text(
                                      _googleFeedback!,
                                      key: const ValueKey(
                                        'google-login-feedback',
                                      ),
                                      style: const TextStyle(
                                        color: Color(0xFF606B52),
                                        fontSize: 13,
                                      ),
                                    ),
                                  ),
                                ],
                                const SizedBox(height: 12),
                                if (auth.errorMessage case final error?) ...[
                                  Semantics(
                                    liveRegion: true,
                                    child: Text(
                                      error,
                                      key: const ValueKey('login-error'),
                                      style: const TextStyle(
                                        color: Color(0xFFBA1A1A),
                                      ),
                                    ),
                                  ),
                                  const SizedBox(height: 14),
                                ],
                              ],
                            ),
                          ),
                          const SizedBox(height: 12),
                          if (widget.onContinueAsGuest != null)
                            TextButton(
                              onPressed:
                                  context.watch<AuthProvider>().isSubmitting ||
                                      _isGoogleSigningIn
                                  ? null
                                  : widget.onContinueAsGuest,
                              child: const Text('Continue as guest'),
                            ),
                          const PendingRegistrationCard(),
                          Wrap(
                            alignment: WrapAlignment.center,
                            crossAxisAlignment: WrapCrossAlignment.center,
                            children: [
                              const Text('Do not have an account?'),
                              TextButton(
                                onPressed: () => Navigator.pushNamed(
                                  context,
                                  AppRoutes.register,
                                ),
                                child: const Text('Register'),
                              ),
                            ],
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    ),
  );
}
