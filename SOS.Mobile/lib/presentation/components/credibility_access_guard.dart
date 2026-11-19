import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../providers/credibility_provider.dart';

Future<bool> ensureCredibilityFeatureAccess(
  BuildContext context,
  String featureCode, {
  required String action,
}) async {
  final provider = context.read<CredibilityProvider?>();
  if (provider == null) return true;
  var decision = provider.accessFor(featureCode);
  if (decision == null) {
    await provider.fetchAccessStatus();
    if (!context.mounted) return false;
    decision = provider.accessFor(featureCode);
  }
  if (decision?.isAllowed != false) return true;

  final currentScore = provider.accessStatus?.score;
  final requiredScore = decision!.requiredScore;
  final requiredText = requiredScore > 0
      ? ' This action requires at least $requiredScore credibility points.'
      : '';
  final scoreText = currentScore == null
      ? ''
      : ' Current score: $currentScore.';
  await showDialog<void>(
    context: context,
    builder: (dialogContext) => AlertDialog(
      title: const Text('Feature unavailable'),
      content: Text(
        'You cannot $action at your current credibility level.'
        '$requiredText$scoreText',
      ),
      actions: [
        FilledButton(
          onPressed: () => Navigator.pop(dialogContext),
          child: const Text('OK'),
        ),
      ],
    ),
  );
  return false;
}
