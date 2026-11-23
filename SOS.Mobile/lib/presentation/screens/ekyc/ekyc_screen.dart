import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';
import '../../../app/theme.dart';
import '../../../models/ekyc_model.dart';
import '../../../models/app_failure.dart';
import '../../../providers/ekyc_provider.dart';
import '../../../services/ekyc_camera_service.dart';
import '../../components/app_page_chrome.dart';

class EkycScreen extends StatefulWidget {
  const EkycScreen({super.key});
  @override
  State<EkycScreen> createState() => _EkycScreenState();
}

class _EkycScreenState extends State<EkycScreen> {
  final camera = EkycCameraService();
  EkycProvider? provider;
  bool capturing = false;
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) {
        provider = context.read<EkycProvider>();
        provider!.open();
      }
    });
  }

  @override
  void dispose() {
    provider?.closeScreen();
    super.dispose();
  }

  Future<void> capture(String slot, bool gallery) async {
    if (capturing) return;
    setState(() => capturing = true);
    try {
      final bytes = await camera.capture(slot, demoGallery: gallery);
      if (bytes != null) {
        if (!mounted) {
          bytes.fillRange(0, bytes.length, 0);
          return;
        }
        context.read<EkycProvider>().setPhoto(slot, bytes);
      }
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text(
              e is AppFailure ? e.message : 'Photo capture could not complete.',
            ),
          ),
        );
      }
    } finally {
      if (mounted) setState(() => capturing = false);
    }
  }

  Widget panel(Widget child) => Container(
    margin: const EdgeInsets.only(bottom: 16),
    child: Material(
      color: Colors.white,
      shape: RoundedRectangleBorder(
        side: const BorderSide(color: AppPalette.border),
        borderRadius: BorderRadius.circular(20),
      ),
      clipBehavior: Clip.antiAlias,
      child: Padding(padding: const EdgeInsets.all(20), child: child),
    ),
  );
  @override
  Widget build(BuildContext context) {
    final p = context.watch<EkycProvider>();
    final config = p.configuration;
    return Scaffold(
      backgroundColor: AppPalette.ground,
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Identity verification'),
      ),
      body: ListView(
        padding: const EdgeInsets.all(20),
        children: [
          const AppPageIntro(
            icon: Icons.verified_user_rounded,
            title: 'Verify your identity',
            subtitle:
                'Complete secure document and face checks for community features.',
          ),
          const SizedBox(height: 18),
          if (p.loading) const LinearProgressIndicator(),
          if (p.error != null)
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 12),
              child: Text(
                p.error!,
                style: const TextStyle(color: AppPalette.emergency),
              ),
            ),
          if (p.result != null) panel(EkycResultView(result: p.result!)),
          if (config != null && p.result?.isVerified != true)
            panel(
              Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Chip(
                    label: Text(
                      config.demoOnly
                          ? 'Mock · Demo only'
                          : 'VNPT · Automatic verification',
                    ),
                  ),
                  const SizedBox(height: 8),
                  Text(
                    config.demoOnly
                        ? 'Try the capture flow in demo mode. Mock does not analyze your photos or verify your identity.'
                        : 'Take clear photos of your ID card front, ID card back and your face. VNPT will check the photos automatically.',
                    style: TextStyle(fontSize: 14, height: 1.5),
                  ),
                  ExpansionTile(
                    tilePadding: EdgeInsets.zero,
                    title: const Text(
                      'Privacy and verification details',
                      style: TextStyle(fontSize: 13),
                    ),
                    children: [
                      Text(
                        config.notice,
                        style: const TextStyle(fontSize: 12, height: 1.5),
                      ),
                    ],
                  ),
                  Text(
                    'Up to ${config.attemptsPerDay} attempts per 24 hours. Wait at least ${config.cooldownSeconds} seconds between attempts.',
                    style: const TextStyle(
                      fontSize: 12,
                      color: AppPalette.textMuted,
                    ),
                  ),
                  if (config.demoOnly)
                    const Padding(
                      padding: EdgeInsets.only(top: 12),
                      child: Text(
                        'Gallery demo photos are not guaranteed to have been captured live in this session. Mock cannot verify your account.',
                        style: TextStyle(color: AppPalette.warning),
                      ),
                    ),
                  CheckboxListTile(
                    contentPadding: EdgeInsets.zero,
                    value: p.consent,
                    onChanged: p.locked || !config.available
                        ? null
                        : (value) => p.setConsent(value ?? false),
                    title: const Text(
                      'I agree to the processing of my ID photos and selfie as described above.',
                      style: TextStyle(fontSize: 13),
                    ),
                  ),
                ],
              ),
            ),
          if (config?.available == true) ...[
            if (!p.locked)
              for (final slot in const {
                'front': 'ID card front',
                'back': 'ID card back',
                'selfie': 'Selfie',
              }.entries)
                panel(
                  Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        slot.value,
                        style: const TextStyle(
                          fontSize: 17,
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                      const SizedBox(height: 12),
                      if (p.photos[slot.key] != null)
                        ClipRRect(
                          borderRadius: BorderRadius.circular(12),
                          child: Image.memory(
                            p.photos[slot.key]!,
                            height: 150,
                            width: double.infinity,
                            fit: BoxFit.contain,
                          ),
                        ),
                      Wrap(
                        spacing: 10,
                        children: [
                          OutlinedButton.icon(
                            onPressed: p.locked || !p.consent || capturing
                                ? null
                                : () => capture(slot.key, false),
                            icon: const Icon(Icons.camera_alt_outlined),
                            label: const Text('Take photo'),
                          ),
                          if (config!.demoOnly)
                            TextButton(
                              onPressed: p.locked || !p.consent || capturing
                                  ? null
                                  : () => capture(slot.key, true),
                              child: const Text('Choose demo photo'),
                            ),
                        ],
                      ),
                    ],
                  ),
                ),
            if (p.busy)
              const Padding(
                padding: EdgeInsets.all(12),
                child: LinearProgressIndicator(),
              ),
            if (!p.locked)
              FilledButton(
                onPressed: p.canSubmit && !capturing ? p.submit : null,
                child: Text(p.busy ? 'Processing…' : 'Submit verification'),
              ),
            Wrap(
              spacing: 12,
              children: [
                TextButton(
                  onPressed: p.refresh,
                  child: const Text('Refresh status'),
                ),
                TextButton(
                  onPressed: p.busy || p.result?.isVerified == true
                      ? null
                      : p.reset,
                  child: const Text('Start new attempt'),
                ),
              ],
            ),
          ],
          const Text(
            'Photos and OCR text are not saved by this app. This flow does not verify chip/C06 data.',
            style: TextStyle(
              fontSize: 12,
              color: AppPalette.textMuted,
              height: 1.7,
            ),
          ),
        ],
      ),
    );
  }
}

class EkycResultView extends StatelessWidget {
  const EkycResultView({super.key, required this.result});
  final EkycResult result;
  static const labels = {
    'draft': 'Ready to submit',
    'processing': 'Processing photos',
    'completed': 'Completed',
    'error': 'Could not complete',
    'legacy': 'Existing record',
    'pending': 'Not yet verified',
    'inconclusive': 'Unable to verify',
    'approved': 'Verified',
    'rejected': 'Not verified',
    'demo_only': 'Demo only',
    'DemoOnly': 'Demo only',
    'Extracted': 'Text extracted',
  };
  static const names = {
    'card-front-liveness': 'Document front photo check',
    'card-back-liveness': 'Document back photo check',
    'ocr': 'OCR extraction',
    'face-liveness': 'Selfie photo liveness check',
    'face-compare': 'Face-to-document photo comparison',
  };
  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.start,
    children: [
      const Text(
        'Verification result',
        style: TextStyle(fontSize: 19, fontWeight: FontWeight.w800),
      ),
      const SizedBox(height: 12),
      Text(result.provider == 'Mock' ? 'Mock · Demo only' : result.provider),
      Text(
        'Processing: ${labels[result.processingState] ?? result.processingState}\nChecks: ${labels[result.checkOutcome] ?? result.checkOutcome}\nDecision: ${labels[result.decisionState] ?? result.decisionState}',
        style: const TextStyle(height: 1.8),
      ),
      const SizedBox(height: 10),
      Text(result.guidance, style: const TextStyle(height: 1.7)),
      if (result.errorCode != null)
        Padding(
          padding: const EdgeInsets.only(top: 8),
          child: Text(
            'Support reference: ${result.errorCode}',
            style: const TextStyle(fontSize: 12, color: AppPalette.textMuted),
          ),
        ),
      for (final step in result.steps)
        Padding(
          padding: const EdgeInsets.symmetric(vertical: 12),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Icon(
                step.status == 'Passed'
                    ? Icons.check_circle_outline
                    : step.status == 'Failed'
                    ? Icons.cancel_outlined
                    : Icons.info_outline,
                color: step.status == 'Passed'
                    ? Colors.green.shade700
                    : step.status == 'Failed'
                    ? AppPalette.emergency
                    : step.status == 'Extracted'
                    ? Colors.blue.shade700
                    : AppPalette.warning,
              ),
              const SizedBox(width: 10),
              Expanded(child: Text(names[step.name] ?? 'Verification check')),
              const SizedBox(width: 8),
              Text(
                labels[step.status] ?? step.status,
                style: const TextStyle(fontWeight: FontWeight.w600),
              ),
            ],
          ),
        ),
    ],
  );
}
