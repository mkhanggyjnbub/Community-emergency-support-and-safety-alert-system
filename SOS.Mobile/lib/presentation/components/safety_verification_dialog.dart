import 'package:material_ui/material_ui.dart';

import '../../app/theme.dart';
import '../../models/safety_verification_model.dart';

class SafetyVerificationDialog extends StatelessWidget {
  const SafetyVerificationDialog({
    required this.targetName,
    required this.targetType,
    required this.expiresAt,
    super.key,
  });

  final String targetName;
  final String targetType;
  final DateTime? expiresAt;

  @override
  Widget build(BuildContext context) {
    final remaining = expiresAt?.difference(DateTime.now());
    final remainingLabel = _remainingLabel(remaining);
    return Dialog(
      insetPadding: const EdgeInsets.symmetric(horizontal: 22, vertical: 24),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(28)),
      clipBehavior: Clip.antiAlias,
      child: ConstrainedBox(
        constraints: const BoxConstraints(maxWidth: 430),
        child: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Container(
                padding: const EdgeInsets.fromLTRB(24, 24, 24, 22),
                decoration: const BoxDecoration(
                  gradient: LinearGradient(
                    begin: Alignment.topLeft,
                    end: Alignment.bottomRight,
                    colors: [
                      AppPalette.warningSoft,
                      AppPalette.primaryGradientStart,
                    ],
                  ),
                ),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Container(
                      width: 48,
                      height: 48,
                      decoration: BoxDecoration(
                        color: AppPalette.surface,
                        borderRadius: BorderRadius.circular(16),
                        boxShadow: const [
                          BoxShadow(color: Color(0x14000000), blurRadius: 16),
                        ],
                      ),
                      child: const Icon(
                        Icons.shield_outlined,
                        color: AppPalette.warning,
                        size: 27,
                      ),
                    ),
                    const SizedBox(height: 16),
                    Text(
                      'Is this warning still dangerous?',
                      style: Theme.of(context).textTheme.titleLarge,
                    ),
                    const SizedBox(height: 8),
                    Text(
                      targetName,
                      style: Theme.of(context).textTheme.titleMedium?.copyWith(
                        color: AppPalette.warning,
                      ),
                    ),
                    const SizedBox(height: 10),
                    Wrap(
                      spacing: 8,
                      runSpacing: 8,
                      children: [
                        _Badge(icon: _targetIcon, label: _targetLabel),
                        if (remainingLabel != null)
                          _Badge(
                            icon: Icons.schedule_outlined,
                            label: remainingLabel,
                          ),
                      ],
                    ),
                  ],
                ),
              ),
              Padding(
                padding: const EdgeInsets.fromLTRB(20, 18, 20, 20),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    Text(
                      'This warning has passed half of its active lifetime. Your on-site update helps the community extend it or mark the area safe early.',
                      style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                        color: AppPalette.textMuted,
                      ),
                    ),
                    const SizedBox(height: 18),
                    _AnswerButton(
                      icon: Icons.warning_amber_rounded,
                      title: 'Still dangerous',
                      subtitle: 'Keep this warning visible',
                      color: AppPalette.emergency,
                      background: AppPalette.emergencySoft,
                      answer: SafetyVerificationAnswer.dangerous,
                    ),
                    const SizedBox(height: 10),
                    _AnswerButton(
                      icon: Icons.verified_outlined,
                      title: 'The area is safe now',
                      subtitle: 'Suggest hiding the warning early',
                      color: const Color(0xFF34792C),
                      background: AppPalette.primarySoft,
                      answer: SafetyVerificationAnswer.safe,
                    ),
                    const SizedBox(height: 10),
                    _AnswerButton(
                      icon: Icons.help_outline_rounded,
                      title: 'I am not sure',
                      subtitle: 'Record feedback without changing it',
                      color: AppPalette.textMuted,
                      background: AppPalette.ground,
                      answer: SafetyVerificationAnswer.unknown,
                    ),
                    const SizedBox(height: 8),
                    TextButton(
                      onPressed: () => Navigator.pop(context),
                      child: const Text('Maybe later'),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  IconData get _targetIcon => switch (targetType) {
    'checkpoint' => Icons.place_outlined,
    'dangerous_route' => Icons.route_outlined,
    _ => Icons.layers_outlined,
  };

  String get _targetLabel => switch (targetType) {
    'checkpoint' => 'Safety checkpoint',
    'dangerous_route' => 'Dangerous route',
    _ => 'Danger zone',
  };

  static String? _remainingLabel(Duration? remaining) {
    if (remaining == null || remaining.isNegative) return null;
    if (remaining.inHours >= 1) return '${remaining.inHours}h remaining';
    return '${remaining.inMinutes.clamp(1, 59)}m remaining';
  }
}

class _Badge extends StatelessWidget {
  const _Badge({required this.icon, required this.label});

  final IconData icon;
  final String label;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
    decoration: BoxDecoration(
      color: AppPalette.surface.withValues(alpha: .84),
      borderRadius: BorderRadius.circular(999),
      border: Border.all(color: AppPalette.border),
    ),
    child: Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Icon(icon, size: 15, color: AppPalette.textMuted),
        const SizedBox(width: 6),
        Text(label, style: Theme.of(context).textTheme.bodySmall),
      ],
    ),
  );
}

class _AnswerButton extends StatelessWidget {
  const _AnswerButton({
    required this.icon,
    required this.title,
    required this.subtitle,
    required this.color,
    required this.background,
    required this.answer,
  });

  final IconData icon;
  final String title;
  final String subtitle;
  final Color color;
  final Color background;
  final SafetyVerificationAnswer answer;

  @override
  Widget build(BuildContext context) => Material(
    color: background,
    borderRadius: BorderRadius.circular(16),
    child: InkWell(
      borderRadius: BorderRadius.circular(16),
      onTap: () => Navigator.pop(context, answer),
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 13),
        child: Row(
          children: [
            Container(
              width: 40,
              height: 40,
              decoration: BoxDecoration(
                color: AppPalette.surface,
                borderRadius: BorderRadius.circular(13),
              ),
              child: Icon(icon, color: color),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(title, style: Theme.of(context).textTheme.titleMedium),
                  const SizedBox(height: 2),
                  Text(subtitle, style: Theme.of(context).textTheme.bodySmall),
                ],
              ),
            ),
            Icon(Icons.chevron_right_rounded, color: color),
          ],
        ),
      ),
    ),
  );
}
