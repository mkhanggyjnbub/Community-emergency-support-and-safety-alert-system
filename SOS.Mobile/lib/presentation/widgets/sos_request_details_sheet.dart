import 'package:material_ui/material_ui.dart';

import '../../models/sos_model.dart';

class SosRequestDetailsSheet extends StatelessWidget {
  const SosRequestDetailsSheet({super.key, required this.details});

  final Future<SosMapDetails> details;

  @override
  Widget build(BuildContext context) => SafeArea(
    top: false,
    child: Padding(
      padding: const EdgeInsets.fromLTRB(20, 8, 20, 24),
      child: FutureBuilder<SosMapDetails>(
        future: details,
        builder: (context, snapshot) {
          if (snapshot.connectionState != ConnectionState.done) {
            return const Center(
              child: Padding(
                padding: EdgeInsets.all(32),
                child: CircularProgressIndicator(),
              ),
            );
          }
          if (snapshot.hasError || !snapshot.hasData) {
            return const Padding(
              padding: EdgeInsets.symmetric(vertical: 24),
              child: Text(
                'Could not load SOS details. Close and select the marker to retry.',
                key: ValueKey('sos-request-details-error'),
              ),
            );
          }
          return _SosRequestDetailsContent(details: snapshot.data!);
        },
      ),
    ),
  );
}

class _SosRequestDetailsContent extends StatelessWidget {
  const _SosRequestDetailsContent({required this.details});

  final SosMapDetails details;

  @override
  Widget build(BuildContext context) {
    final imageUrl = _displayImageUrl(details);
    final fallback = _ImageFallback(name: details.requesterName);
    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          'SOS request details',
          style: Theme.of(
            context,
          ).textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w700),
        ),
        const SizedBox(height: 16),
        ClipRRect(
          borderRadius: BorderRadius.circular(16),
          child: AspectRatio(
            aspectRatio: 16 / 9,
            child: imageUrl == null
                ? fallback
                : Image.network(
                    imageUrl,
                    key: const ValueKey('sos-request-image'),
                    fit: BoxFit.cover,
                    errorBuilder: (_, _, _) => fallback,
                  ),
          ),
        ),
        const SizedBox(height: 18),
        _DetailRow(
          label: 'Sender',
          value: details.requesterName.trim().isEmpty
              ? 'Unknown sender'
              : details.requesterName.trim(),
        ),
        const SizedBox(height: 12),
        _DetailRow(
          label: 'Contact phone',
          value: details.requesterPhoneNumber?.trim().isNotEmpty == true
              ? details.requesterPhoneNumber!.trim()
              : 'Not provided',
        ),
      ],
    );
  }
}

String? _displayImageUrl(SosMapDetails details) {
  for (final value in [details.sosImageUrl, details.requesterAvatarUrl]) {
    final text = value?.trim();
    final uri = Uri.tryParse(text ?? '');
    if (text?.isNotEmpty == true &&
        uri != null &&
        (uri.scheme == 'https' || uri.scheme == 'http')) {
      return text;
    }
  }
  return null;
}

class _DetailRow extends StatelessWidget {
  const _DetailRow({required this.label, required this.value});

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) => Row(
    crossAxisAlignment: CrossAxisAlignment.start,
    children: [
      SizedBox(
        width: 112,
        child: Text(label, style: Theme.of(context).textTheme.bodySmall),
      ),
      Expanded(
        child: SelectableText(
          value,
          style: Theme.of(
            context,
          ).textTheme.bodyLarge?.copyWith(fontWeight: FontWeight.w600),
        ),
      ),
    ],
  );
}

class _ImageFallback extends StatelessWidget {
  const _ImageFallback({required this.name});

  final String name;

  @override
  Widget build(BuildContext context) {
    final initials = name
        .trim()
        .split(RegExp(r'\s+'))
        .where((part) => part.isNotEmpty)
        .take(2)
        .map((part) => part.characters.first.toUpperCase())
        .join();
    return ColoredBox(
      key: const ValueKey('sos-request-image-fallback'),
      color: Theme.of(context).colorScheme.surfaceContainerHighest,
      child: Center(
        child: Text(
          initials.isEmpty ? '?' : initials,
          style: Theme.of(context).textTheme.headlineMedium?.copyWith(
            color: Theme.of(context).colorScheme.onSurfaceVariant,
            fontWeight: FontWeight.w700,
          ),
        ),
      ),
    );
  }
}
