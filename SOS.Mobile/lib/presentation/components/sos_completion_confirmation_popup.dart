import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../../models/sos_model.dart';
import '../../services/rescue_completion_photo_service.dart';

bool isSupportedSosRequesterRole(String? userType) =>
    const {'customer', 'supporter'}.contains(userType?.trim().toLowerCase());

Future<void> showSosCompletionConfirmationPopup(
  BuildContext context,
  SosCompletionConfirmation confirmation, {
  required Future<void> Function() onConfirmed,
  required Future<void> Function(
    String reason,
    String? description,
    String? imagePath,
  )
  onNeedsMoreSupport,
}) => showDialog<void>(
  context: context,
  barrierDismissible: false,
  builder: (_) => _SosCompletionDialog(
    confirmation: confirmation,
    onConfirmed: onConfirmed,
    onNeedsMoreSupport: onNeedsMoreSupport,
  ),
);

class _SosCompletionDialog extends StatefulWidget {
  const _SosCompletionDialog({
    required this.confirmation,
    required this.onConfirmed,
    required this.onNeedsMoreSupport,
  });

  final SosCompletionConfirmation confirmation;
  final Future<void> Function() onConfirmed;
  final Future<void> Function(
    String reason,
    String? description,
    String? imagePath,
  )
  onNeedsMoreSupport;

  @override
  State<_SosCompletionDialog> createState() => _SosCompletionDialogState();
}

class _SosCompletionDialogState extends State<_SosCompletionDialog> {
  final _description = TextEditingController();
  final _photo = RescueCompletionPhotoService();
  Timer? _timer;
  String? _reason;
  String? _imagePath;
  String? _error;
  bool _showContinueForm = false;
  bool _busy = false;

  Duration get _remaining {
    final value = widget.confirmation.expiresAt.difference(
      DateTime.now().toUtc(),
    );
    return value.isNegative ? Duration.zero : value;
  }

  @override
  void initState() {
    super.initState();
    _timer = Timer.periodic(const Duration(seconds: 1), (_) {
      if (mounted) setState(() {});
    });
  }

  @override
  void dispose() {
    _timer?.cancel();
    _description.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final seconds = _remaining.inSeconds;
    final minutesText = (seconds ~/ 60).toString().padLeft(2, '0');
    final secondsText = (seconds % 60).toString().padLeft(2, '0');
    return AlertDialog(
      title: const Text('Has your rescue been completed?'),
      content: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            const Text(
              'A Supporter reported that assistance is complete. Confirm the result before the timer ends.',
            ),
            const SizedBox(height: 16),
            Semantics(
              liveRegion: true,
              label: '$minutesText minutes $secondsText seconds remaining',
              child: Text(
                '$minutesText:$secondsText',
                textAlign: TextAlign.center,
                style: Theme.of(context).textTheme.headlineMedium?.copyWith(
                  fontWeight: FontWeight.w700,
                  fontFeatures: const [FontFeature.tabularFigures()],
                ),
              ),
            ),
            if (_showContinueForm) ...[
              const SizedBox(height: 18),
              DropdownButtonFormField<String>(
                initialValue: _reason,
                decoration: const InputDecoration(
                  labelText: 'Why do you still need support?',
                ),
                items: const [
                  DropdownMenuItem(
                    value: 'support_incomplete',
                    child: Text('Support is not complete'),
                  ),
                  DropdownMenuItem(
                    value: 'condition_worsened',
                    child: Text('The situation became worse'),
                  ),
                  DropdownMenuItem(
                    value: 'supporter_left',
                    child: Text('The Supporter left too early'),
                  ),
                  DropdownMenuItem(value: 'other', child: Text('Other')),
                ],
                onChanged: _busy
                    ? null
                    : (value) => setState(() => _reason = value),
              ),
              const SizedBox(height: 12),
              TextField(
                controller: _description,
                enabled: !_busy,
                maxLength: 1000,
                minLines: 2,
                maxLines: 4,
                decoration: const InputDecoration(
                  labelText: 'Additional details (optional)',
                ),
              ),
              OutlinedButton.icon(
                onPressed: _busy
                    ? null
                    : () async {
                        final path = await _photo.capture();
                        if (mounted && path != null) {
                          setState(() => _imagePath = path);
                        }
                      },
                icon: const Icon(Icons.add_a_photo_outlined),
                label: Text(
                  _imagePath == null ? 'Add photo (optional)' : 'Photo added',
                ),
              ),
            ],
            if (_error != null) ...[
              const SizedBox(height: 12),
              Text(
                _error!,
                style: TextStyle(color: Theme.of(context).colorScheme.error),
              ),
            ],
          ],
        ),
      ),
      actions: _showContinueForm
          ? [
              TextButton(
                onPressed: _busy
                    ? null
                    : () => setState(() => _showContinueForm = false),
                child: const Text('Back'),
              ),
              FilledButton(
                onPressed: _busy ? null : _submitContinuation,
                child: _busy
                    ? const SizedBox.square(
                        dimension: 18,
                        child: CircularProgressIndicator(strokeWidth: 2),
                      )
                    : const Text('Continue SOS'),
              ),
            ]
          : [
              TextButton(
                onPressed: _busy
                    ? null
                    : () => setState(() => _showContinueForm = true),
                child: const Text('I still need support'),
              ),
              FilledButton(
                onPressed: _busy ? null : _confirm,
                child: _busy
                    ? const SizedBox.square(
                        dimension: 18,
                        child: CircularProgressIndicator(strokeWidth: 2),
                      )
                    : const Text('I received support'),
              ),
            ],
    );
  }

  Future<void> _confirm() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await widget.onConfirmed();
      if (mounted) Navigator.pop(context);
    } catch (error) {
      if (mounted) {
        setState(() {
          _busy = false;
          _error = _message(error);
        });
      }
    }
  }

  Future<void> _submitContinuation() async {
    if (_reason == null) {
      setState(() => _error = 'Select a reason before continuing the SOS.');
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await widget.onNeedsMoreSupport(
        _reason!,
        _description.text.trim().isEmpty ? null : _description.text.trim(),
        _imagePath,
      );
      if (mounted) Navigator.pop(context);
    } catch (error) {
      if (mounted) {
        setState(() {
          _busy = false;
          _error = _message(error);
        });
      }
    }
  }

  static String _message(Object error) =>
      error.toString().replaceFirst('API ', '').replaceFirst('Exception: ', '');
}
