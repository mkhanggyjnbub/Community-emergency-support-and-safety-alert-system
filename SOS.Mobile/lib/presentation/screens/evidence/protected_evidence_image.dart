import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../providers/evidence_provider.dart';

class ProtectedEvidenceImage extends StatefulWidget {
  const ProtectedEvidenceImage({
    super.key,
    required this.url,
    required this.fit,
    required this.errorBuilder,
  });

  final String url;
  final BoxFit fit;
  final WidgetBuilder errorBuilder;

  @override
  State<ProtectedEvidenceImage> createState() => _ProtectedEvidenceImageState();
}

class _ProtectedEvidenceImageState extends State<ProtectedEvidenceImage> {
  late Future<Uint8List> _bytes;
  bool _initialized = false;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (!_initialized) {
      _initialized = true;
      _load();
    }
  }

  @override
  void didUpdateWidget(covariant ProtectedEvidenceImage oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.url != widget.url) _load();
  }

  void _load() {
    _bytes = Future<List<int>>.sync(
      () => context.read<EvidenceProvider>().downloadFile(widget.url),
    ).then(Uint8List.fromList);
  }

  @override
  Widget build(BuildContext context) => FutureBuilder<Uint8List>(
    future: _bytes,
    builder: (context, snapshot) {
      if (snapshot.hasData) {
        return Image.memory(
          snapshot.data!,
          fit: widget.fit,
          gaplessPlayback: true,
        );
      }
      if (snapshot.hasError) return widget.errorBuilder(context);
      return Container(
        color: const Color(0xFFE7F5F0),
        alignment: Alignment.center,
        child: const SizedBox.square(
          dimension: 24,
          child: CircularProgressIndicator(strokeWidth: 2),
        ),
      );
    },
  );
}
