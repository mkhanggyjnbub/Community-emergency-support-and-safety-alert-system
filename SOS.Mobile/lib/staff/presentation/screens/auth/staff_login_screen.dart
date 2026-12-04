import 'package:material_ui/material_ui.dart';

class StaffLoginScreen extends StatefulWidget {
  const StaffLoginScreen({
    super.key,
    required this.signIn,
    required this.signInWithGoogle,
    this.signingIn = false,
    this.error,
    this.googleFeedback,
  });

  final Future<void> Function(String email, String password) signIn;
  final Future<void> Function(String existingPassword) signInWithGoogle;
  final bool signingIn;
  final String? error;
  final String? googleFeedback;

  @override
  State<StaffLoginScreen> createState() => _StaffLoginScreenState();
}

class _StaffLoginScreenState extends State<StaffLoginScreen> {
  static const _ink = Color(0xFF123B2B);
  static const _muted = Color(0xFF5B7166);
  static const _border = Color(0xFFDCE9DF);
  static const _controlBorder = Color(0xFFB9CDBF);
  static final _emailPattern = RegExp(r'^[^\s@]+@[^\s@]+$');

  final _formKey = GlobalKey<FormState>();
  final _email = TextEditingController();
  final _password = TextEditingController();
  bool _hidePassword = true;

  Future<void> _submit() async {
    if (widget.signingIn || _formKey.currentState?.validate() != true) return;
    FocusScope.of(context).unfocus();
    await widget.signIn(_email.text.trim(), _password.text);
  }

  Future<void> _submitGoogle() async {
    if (widget.signingIn) return;
    FocusScope.of(context).unfocus();
    await widget.signInWithGoogle(_password.text);
  }

  @override
  void dispose() {
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  void _showStatus(String message) {
    FocusScope.of(context).unfocus();
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(content: Text(message)));
  }

  InputDecoration _fieldDecoration(
    String hint,
    IconData icon, {
    Widget? suffix,
  }) {
    final primary = Theme.of(context).colorScheme.primary;
    final outline = OutlineInputBorder(
      borderRadius: BorderRadius.circular(10),
      borderSide: const BorderSide(color: _controlBorder),
    );

    return InputDecoration(
      hintText: hint,
      hintStyle: const TextStyle(color: _muted, fontSize: 13),
      prefixIcon: Icon(icon, color: _muted, size: 19),
      suffixIcon: suffix,
      contentPadding: const EdgeInsets.symmetric(horizontal: 12, vertical: 16),
      border: outline,
      enabledBorder: outline,
      focusedBorder: outline.copyWith(
        borderSide: BorderSide(color: primary, width: 1.5),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final primary = Theme.of(context).colorScheme.primary;
    const label = TextStyle(
      color: _ink,
      fontSize: 13,
      fontWeight: FontWeight.w600,
    );
    final buttonShape = RoundedRectangleBorder(
      borderRadius: BorderRadius.circular(10),
    );

    return Scaffold(
      body: SafeArea(
        child: LayoutBuilder(
          builder: (context, viewport) => SingleChildScrollView(
            keyboardDismissBehavior: ScrollViewKeyboardDismissBehavior.onDrag,
            padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 24),
            child: ConstrainedBox(
              constraints: BoxConstraints(
                minHeight: viewport.maxHeight > 48
                    ? viewport.maxHeight - 48
                    : 0,
              ),
              child: Center(
                child: ConstrainedBox(
                  constraints: const BoxConstraints(maxWidth: 440),
                  child: DecoratedBox(
                    decoration: BoxDecoration(
                      color: Colors.white,
                      borderRadius: BorderRadius.circular(18),
                      border: Border.all(color: _border),
                    ),
                    child: Padding(
                      padding: const EdgeInsets.fromLTRB(24, 28, 24, 24),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.stretch,
                        children: [
                          Center(
                            child: ClipRRect(
                              borderRadius: BorderRadius.circular(16),
                              child: Image.asset(
                                'assets/staff/SOS_Community.png',
                                width: 68,
                                height: 68,
                                cacheWidth: 204,
                                semanticLabel: 'Community SOS',
                              ),
                            ),
                          ),
                          const SizedBox(height: 16),
                          Semantics(
                            header: true,
                            child: const Text(
                              'Staff Login',
                              textAlign: TextAlign.center,
                              style: TextStyle(
                                color: _ink,
                                fontSize: 25,
                                fontWeight: FontWeight.w800,
                                letterSpacing: -0.7,
                              ),
                            ),
                          ),
                          const SizedBox(height: 28),
                          AutofillGroup(
                            onDisposeAction: AutofillContextAction.cancel,
                            child: Form(
                              key: _formKey,
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.stretch,
                                children: [
                                  const Text(
                                    'Staff email address',
                                    style: label,
                                  ),
                                  const SizedBox(height: 8),
                                  Semantics(
                                    label: 'Staff email address',
                                    child: TextFormField(
                                      key: const ValueKey('staff-email'),
                                      controller: _email,
                                      keyboardType: TextInputType.emailAddress,
                                      textInputAction: TextInputAction.next,
                                      autofillHints: const [
                                        AutofillHints.username,
                                      ],
                                      autocorrect: false,
                                      decoration: _fieldDecoration(
                                        'staff@sossafety.org',
                                        Icons.mail_outline_rounded,
                                      ),
                                      validator: (value) {
                                        final email = value?.trim() ?? '';
                                        if (email.isEmpty) {
                                          return 'Enter your staff email address.';
                                        }
                                        if (!_emailPattern.hasMatch(email)) {
                                          return 'Enter a valid email address.';
                                        }
                                        return null;
                                      },
                                    ),
                                  ),
                                  const SizedBox(height: 10),
                                  Wrap(
                                    alignment: WrapAlignment.spaceBetween,
                                    crossAxisAlignment:
                                        WrapCrossAlignment.center,
                                    spacing: 8,
                                    children: [
                                      const Text('Password', style: label),
                                      TextButton(
                                        onPressed: () => _showStatus(
                                          'Password recovery is not available in this preview.',
                                        ),
                                        style: TextButton.styleFrom(
                                          padding: const EdgeInsets.symmetric(
                                            horizontal: 6,
                                          ),
                                          textStyle: Theme.of(context)
                                              .textTheme
                                              .labelLarge
                                              ?.copyWith(fontSize: 12),
                                        ),
                                        child: const Text('Forgot password?'),
                                      ),
                                    ],
                                  ),
                                  Semantics(
                                    label: 'Password',
                                    child: TextFormField(
                                      key: const ValueKey('staff-password'),
                                      controller: _password,
                                      obscureText: _hidePassword,
                                      textInputAction: TextInputAction.done,
                                      autofillHints: const [
                                        AutofillHints.password,
                                      ],
                                      autocorrect: false,
                                      enableSuggestions: false,
                                      onFieldSubmitted: (_) => _submit(),
                                      decoration: _fieldDecoration(
                                        'Enter your password',
                                        Icons.lock_outline_rounded,
                                        suffix: IconButton(
                                          tooltip: _hidePassword
                                              ? 'Show password'
                                              : 'Hide password',
                                          icon: Icon(
                                            _hidePassword
                                                ? Icons.visibility_outlined
                                                : Icons.visibility_off_outlined,
                                            color: _muted,
                                            size: 20,
                                          ),
                                          onPressed: () {
                                            setState(
                                              () => _hidePassword =
                                                  !_hidePassword,
                                            );
                                          },
                                        ),
                                      ),
                                      validator: (value) =>
                                          value == null || value.isEmpty
                                          ? 'Enter your password.'
                                          : null,
                                    ),
                                  ),
                                  const SizedBox(height: 20),
                                  if (widget.error case final error?)
                                    Padding(
                                      padding: const EdgeInsets.only(
                                        bottom: 12,
                                      ),
                                      child: Semantics(
                                        liveRegion: true,
                                        child: Text(
                                          error,
                                          style: TextStyle(
                                            color: Theme.of(
                                              context,
                                            ).colorScheme.error,
                                          ),
                                        ),
                                      ),
                                    ),
                                  FilledButton.icon(
                                    onPressed: widget.signingIn
                                        ? null
                                        : _submit,
                                    style: FilledButton.styleFrom(
                                      minimumSize: const Size.fromHeight(52),
                                      shape: buttonShape,
                                      backgroundColor: primary,
                                      foregroundColor: Colors.white,
                                    ),
                                    iconAlignment: IconAlignment.end,
                                    icon: const Icon(
                                      Icons.arrow_forward_rounded,
                                      size: 18,
                                    ),
                                    label: Text(
                                      widget.signingIn
                                          ? 'Signing in…'
                                          : 'Login as Staff',
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          ),
                          const Padding(
                            padding: EdgeInsets.symmetric(vertical: 18),
                            child: Row(
                              children: [
                                Expanded(child: Divider(color: _border)),
                                Padding(
                                  padding: EdgeInsets.symmetric(horizontal: 14),
                                  child: Text(
                                    'OR',
                                    style: TextStyle(
                                      color: _muted,
                                      fontSize: 11,
                                    ),
                                  ),
                                ),
                                Expanded(child: Divider(color: _border)),
                              ],
                            ),
                          ),
                          if (widget.googleFeedback case final feedback?)
                            Padding(
                              padding: const EdgeInsets.only(bottom: 12),
                              child: Semantics(
                                liveRegion: true,
                                child: Text(
                                  feedback,
                                  key: const ValueKey('staff-google-feedback'),
                                  style: const TextStyle(
                                    color: _muted,
                                    fontSize: 13,
                                  ),
                                ),
                              ),
                            ),
                          OutlinedButton.icon(
                            onPressed: widget.signingIn ? null : _submitGoogle,
                            style: OutlinedButton.styleFrom(
                              minimumSize: const Size.fromHeight(52),
                              shape: buttonShape,
                              side: const BorderSide(color: _controlBorder),
                              foregroundColor: _ink,
                            ),
                            icon: const ExcludeSemantics(
                              child: Text(
                                'G',
                                style: TextStyle(
                                  color: Color(0xFF4285F4),
                                  fontSize: 19,
                                  fontWeight: FontWeight.w800,
                                ),
                              ),
                            ),
                            label: const Text('Sign in with Google'),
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
    );
  }
}
