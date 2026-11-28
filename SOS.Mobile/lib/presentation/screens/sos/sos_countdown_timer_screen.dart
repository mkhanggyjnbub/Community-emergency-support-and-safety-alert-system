import 'dart:async';
import 'dart:math' as math;

import 'package:cupertino_ui/cupertino_ui.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../providers/sos_provider.dart';
import '../../components/main_bottom_navigation.dart';
import '../../components/main_tabs.dart';
import '../../components/sos_close_dialog.dart';

typedef SosCountdownElapsed = FutureOr<void> Function();

class SosCountdownTimerScreen extends StatefulWidget {
  const SosCountdownTimerScreen({
    super.key,
    this.initialSeconds,
    this.onTimerElapsed,
    this.showBottomNavigation = true,
  }) : assert(initialSeconds == null || initialSeconds > 0);

  final int? initialSeconds;
  final SosCountdownElapsed? onTimerElapsed;
  final bool showBottomNavigation;

  @override
  State<SosCountdownTimerScreen> createState() =>
      _SosCountdownTimerScreenState();
}

class _SosCountdownTimerScreenState extends State<SosCountdownTimerScreen> {
  Timer? _timer;
  int? _savedSeconds;
  int _remainingSeconds = 0;
  bool _isRunning = false;
  bool _isTriggeringSos = false;
  bool _hasRestoredPersistedTimer = false;
  String? _errorMessage;

  @override
  void initState() {
    super.initState();
    _savedSeconds = widget.initialSeconds;
    _remainingSeconds = widget.initialSeconds ?? 0;
    _hasRestoredPersistedTimer = widget.initialSeconds != null;
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final sos = context.watch<SosProvider?>();
    if (_hasRestoredPersistedTimer || sos?.countdownTimerLoaded != true) {
      return;
    }
    _hasRestoredPersistedTimer = true;
    _savedSeconds = sos?.savedCountdownTimerSeconds;
    _remainingSeconds = _savedSeconds ?? 0;
    _errorMessage = sos?.countdownTimerErrorMessage;
  }

  Future<void> _editDuration() async {
    if (_isRunning || _isTriggeringSos) return;
    final duration = await showModalBottomSheet<int>(
      context: context,
      showDragHandle: true,
      isScrollControlled: true,
      builder: (_) => _DurationEditor(
        initialSeconds: _savedSeconds ?? 30,
        isEditing: _savedSeconds != null,
      ),
    );
    if (!mounted || duration == null) return;
    try {
      final sos = context.read<SosProvider?>();
      if (sos != null) await sos.saveCountdownTimerDuration(duration);
      if (!mounted) return;
      setState(() {
        _savedSeconds = duration;
        _remainingSeconds = duration;
        _errorMessage = null;
      });
    } catch (_) {
      if (!mounted) return;
      setState(() {
        _errorMessage = 'Unable to save the timer. Please try again.';
      });
    }
  }

  void _startCountdown() {
    final duration = _savedSeconds;
    final sos = context.read<SosProvider?>();
    if (duration == null || _isRunning || _isTriggeringSos) return;
    if (sos?.isSosActive ?? false) return;

    _timer?.cancel();
    setState(() {
      _remainingSeconds = duration;
      _isRunning = true;
      _errorMessage = null;
    });
    _timer = Timer.periodic(const Duration(seconds: 1), _tick);
  }

  void _tick(Timer timer) {
    if (_remainingSeconds > 1) {
      setState(() => _remainingSeconds--);
      return;
    }

    timer.cancel();
    setState(() {
      _remainingSeconds = 0;
      _isRunning = false;
      _isTriggeringSos = true;
    });
    unawaited(_triggerSos());
  }

  Future<void> _triggerSos() async {
    try {
      if (widget.onTimerElapsed case final callback?) {
        await callback();
      } else {
        await context.read<SosProvider>().startTrigger(
          countdownSecondsOverride: 0,
        );
      }
    } catch (_) {
      if (!mounted) return;
      setState(() {
        _errorMessage = 'Unable to activate SOS. Please try again.';
      });
    } finally {
      if (mounted) {
        setState(() {
          _isTriggeringSos = false;
          _remainingSeconds = _savedSeconds ?? 0;
        });
      }
    }
  }

  void _cancelCountdown() {
    _timer?.cancel();
    setState(() {
      _isRunning = false;
      _remainingSeconds = _savedSeconds ?? 0;
    });
  }

  Future<void> _deleteTimer() async {
    if (_savedSeconds == null || _isRunning || _isTriggeringSos) return;

    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Delete countdown timer?'),
        content: const Text(
          'This removes the saved duration and resets the timer to 00:00:00.',
        ),
        actions: [
          TextButton(
            key: const Key('cancel-delete-countdown-timer'),
            onPressed: () => Navigator.pop(dialogContext, false),
            child: const Text('Cancel'),
          ),
          FilledButton(
            key: const Key('confirm-delete-countdown-timer'),
            onPressed: () => Navigator.pop(dialogContext, true),
            child: const Text('Delete'),
          ),
        ],
      ),
    );
    if (!mounted || confirmed != true) return;

    try {
      final sos = context.read<SosProvider?>();
      if (sos != null) await sos.deleteCountdownTimer();
      if (!mounted) return;
      _timer?.cancel();
      setState(() {
        _savedSeconds = null;
        _remainingSeconds = 0;
        _isRunning = false;
        _errorMessage = null;
      });
    } catch (_) {
      if (!mounted) return;
      setState(() {
        _errorMessage = 'Unable to delete the timer. Please try again.';
      });
    }
  }

  void _close() {
    _timer?.cancel();
    if (_isRunning) {
      setState(() {
        _isRunning = false;
        _remainingSeconds = _savedSeconds ?? 0;
      });
    }
    final tabs = MainTabScope.maybeOf(context);
    if (tabs != null) {
      tabs.select(0);
      return;
    }
    Navigator.of(context).maybePop();
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final sos = context.watch<SosProvider?>();
    final isSosActive = sos?.isSosActive ?? false;

    return Scaffold(
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        leading: IconButton(
          tooltip: 'Close timer',
          onPressed: _close,
          icon: const Icon(Icons.close_rounded),
        ),
        title: const Text('SOS countdown timer'),
      ),
      body: SafeArea(
        child: LayoutBuilder(
          builder: (context, constraints) {
            return SingleChildScrollView(
              padding: const EdgeInsets.fromLTRB(20, 16, 20, 24),
              child: Center(
                child: ConstrainedBox(
                  constraints: BoxConstraints(
                    maxWidth: 520,
                    minHeight: math.max(0, constraints.maxHeight - 40),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      Text(
                        _isRunning
                            ? 'Countdown active'
                            : isSosActive
                            ? 'SOS is active'
                            : 'Countdown timer',
                        style: Theme.of(context).textTheme.headlineSmall,
                      ),
                      const SizedBox(height: 6),
                      Text(
                        _isRunning
                            ? 'Cancel before the timer reaches zero to stop this activation.'
                            : isSosActive
                            ? 'The timer finished and activated the main SOS flow.'
                            : 'Create one duration. When it ends, the main SOS flow uses your current SOS settings.',
                        style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                          color: AppPalette.textMuted,
                        ),
                      ),
                      const SizedBox(height: 24),
                      if (_savedSeconds == null)
                        _CreateTimerArea(onTap: _editDuration)
                      else if (_isRunning || _isTriggeringSos)
                        _RunningTimer(
                          remainingSeconds: _remainingSeconds,
                          totalSeconds: _savedSeconds!,
                          triggeringSos: _isTriggeringSos,
                          onCancel: _isTriggeringSos ? null : _cancelCountdown,
                        )
                      else
                        _SavedTimer(
                          seconds: _savedSeconds!,
                          sosActive: isSosActive,
                          stoppingSos: sos?.isStoppingSos ?? false,
                          onEdit: _editDuration,
                          onDelete: isSosActive ? null : _deleteTimer,
                          onStart: isSosActive ? null : _startCountdown,
                          onStopSos: isSosActive && sos != null
                              ? () => confirmAndStopActiveSos(context, sos)
                              : null,
                        ),
                      if (_errorMessage case final message?) ...[
                        const SizedBox(height: 12),
                        Text(
                          message,
                          textAlign: TextAlign.center,
                          style: const TextStyle(color: AppPalette.emergency),
                        ),
                      ],
                    ],
                  ),
                ),
              ),
            );
          },
        ),
      ),
      bottomNavigationBar: widget.showBottomNavigation
          ? const MainBottomNavigation(selectedIndex: 3)
          : null,
    );
  }
}

class _CreateTimerArea extends StatelessWidget {
  const _CreateTimerArea({required this.onTap});

  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Semantics(
      button: true,
      label: 'Create SOS countdown timer',
      child: Material(
        key: const Key('create-countdown-timer'),
        color: AppPalette.surface,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(20),
          side: const BorderSide(color: AppPalette.border),
        ),
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          onTap: onTap,
          child: SizedBox(
            height: 300,
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 22),
              child: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  Container(
                    width: 158,
                    height: 158,
                    decoration: BoxDecoration(
                      shape: BoxShape.circle,
                      gradient: const LinearGradient(
                        begin: Alignment.topLeft,
                        end: Alignment.bottomRight,
                        colors: [
                          AppPalette.primaryGradientStart,
                          AppPalette.primarySoft,
                        ],
                      ),
                      border: Border.all(
                        color: AppPalette.primaryDark,
                        width: 5,
                      ),
                      boxShadow: const [
                        BoxShadow(
                          color: Color(0x3008783F),
                          blurRadius: 22,
                          offset: Offset(0, 9),
                        ),
                      ],
                    ),
                    child: const Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      children: [
                        Icon(
                          Icons.timer_outlined,
                          color: AppPalette.primaryDark,
                          size: 34,
                        ),
                        SizedBox(height: 8),
                        Text(
                          '00:00:00',
                          style: TextStyle(
                            color: AppPalette.primaryInk,
                            fontSize: 24,
                            fontWeight: FontWeight.w800,
                            letterSpacing: 1.2,
                          ),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(height: 22),
                  const Row(
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: [
                      Icon(
                        Icons.add_circle_rounded,
                        key: Key('create-countdown-timer-icon'),
                        size: 27,
                        color: AppPalette.primaryDark,
                      ),
                      SizedBox(width: 8),
                      Flexible(
                        child: FittedBox(
                          fit: BoxFit.scaleDown,
                          child: Text(
                            'Add countdown',
                            style: TextStyle(
                              color: AppPalette.primaryDark,
                              fontSize: 15,
                              fontWeight: FontWeight.w800,
                            ),
                          ),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 5),
                  const Text(
                    'Tap to choose a duration',
                    style: TextStyle(color: AppPalette.textMuted, fontSize: 12),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _SavedTimer extends StatelessWidget {
  const _SavedTimer({
    required this.seconds,
    required this.sosActive,
    required this.stoppingSos,
    required this.onEdit,
    required this.onDelete,
    required this.onStart,
    required this.onStopSos,
  });

  final int seconds;
  final bool sosActive;
  final bool stoppingSos;
  final VoidCallback onEdit;
  final Future<void> Function()? onDelete;
  final VoidCallback? onStart;
  final Future<void> Function()? onStopSos;

  @override
  Widget build(BuildContext context) {
    return DecoratedBox(
      decoration: BoxDecoration(
        color: AppPalette.surface,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppPalette.border),
      ),
      child: Padding(
        padding: const EdgeInsets.all(20),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        _formatDuration(seconds),
                        key: const Key('saved-countdown-duration'),
                        style: const TextStyle(
                          color: AppPalette.text,
                          fontSize: 32,
                          height: 1,
                          fontWeight: FontWeight.w600,
                          fontFeatures: [FontFeature.tabularFigures()],
                        ),
                      ),
                      const SizedBox(height: 8),
                      Text(
                        sosActive ? 'Main SOS active' : 'Ready to start',
                        style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                          color: AppPalette.textMuted,
                        ),
                      ),
                    ],
                  ),
                ),
                IconButton(
                  key: const Key('edit-countdown-timer'),
                  tooltip: 'Change duration',
                  onPressed: sosActive ? null : onEdit,
                  icon: const Icon(Icons.edit_outlined),
                ),
              ],
            ),
            const SizedBox(height: 20),
            if (sosActive)
              OutlinedButton.icon(
                key: const Key('stop-active-sos'),
                onPressed: stoppingSos || onStopSos == null
                    ? null
                    : () => unawaited(onStopSos!()),
                icon: const Icon(Icons.stop_circle_outlined),
                label: Text(
                  stoppingSos ? 'Stopping SOS...' : 'Stop active SOS',
                ),
              )
            else
              Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  FilledButton.icon(
                    key: const Key('start-countdown-timer'),
                    onPressed: onStart,
                    icon: const Icon(Icons.play_arrow_rounded),
                    label: const Text('Start countdown'),
                  ),
                  const SizedBox(height: 8),
                  TextButton.icon(
                    key: const Key('delete-countdown-timer'),
                    onPressed: onDelete == null
                        ? null
                        : () => unawaited(onDelete!()),
                    icon: const Icon(Icons.delete_outline_rounded),
                    label: const Text('Delete timer'),
                    style: TextButton.styleFrom(
                      foregroundColor: AppPalette.emergency,
                    ),
                  ),
                ],
              ),
          ],
        ),
      ),
    );
  }
}

class _RunningTimer extends StatelessWidget {
  const _RunningTimer({
    required this.remainingSeconds,
    required this.totalSeconds,
    required this.triggeringSos,
    required this.onCancel,
  });

  final int remainingSeconds;
  final int totalSeconds;
  final bool triggeringSos;
  final VoidCallback? onCancel;

  @override
  Widget build(BuildContext context) {
    return DecoratedBox(
      decoration: BoxDecoration(
        color: AppPalette.surface,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppPalette.border),
      ),
      child: Padding(
        padding: const EdgeInsets.all(20),
        child: Column(
          children: [
            SizedBox.square(
              dimension: 172,
              child: CustomPaint(
                painter: _CountdownRingPainter(
                  progress: totalSeconds == 0
                      ? 0
                      : remainingSeconds / totalSeconds,
                ),
                child: Center(
                  child: triggeringSos
                      ? const SizedBox.square(
                          dimension: 32,
                          child: CircularProgressIndicator(strokeWidth: 3),
                        )
                      : Text(
                          _formatDuration(remainingSeconds),
                          key: const Key('running-countdown-duration'),
                          style: const TextStyle(
                            color: AppPalette.text,
                            fontSize: 32,
                            fontWeight: FontWeight.w600,
                            fontFeatures: [FontFeature.tabularFigures()],
                          ),
                        ),
                ),
              ),
            ),
            const SizedBox(height: 16),
            Text(
              triggeringSos ? 'Activating main SOS...' : 'Time remaining',
              style: Theme.of(
                context,
              ).textTheme.bodyMedium?.copyWith(color: AppPalette.textMuted),
            ),
            const SizedBox(height: 24),
            OutlinedButton.icon(
              key: const Key('cancel-countdown-timer'),
              onPressed: onCancel,
              icon: const Icon(Icons.close_rounded),
              label: const Text('Cancel countdown'),
            ),
          ],
        ),
      ),
    );
  }
}

class _DurationEditor extends StatefulWidget {
  const _DurationEditor({
    required this.initialSeconds,
    required this.isEditing,
  });

  final int initialSeconds;
  final bool isEditing;

  @override
  State<_DurationEditor> createState() => _DurationEditorState();
}

class _DurationEditorState extends State<_DurationEditor> {
  static const _maximumSeconds = Duration.hoursPerDay * 60 * 60;

  late int _hours;
  late int _minutes;
  late int _seconds;
  late final FixedExtentScrollController _hourController;
  late final FixedExtentScrollController _minuteController;
  late final FixedExtentScrollController _secondController;

  @override
  void initState() {
    super.initState();
    final duration = widget.initialSeconds.clamp(1, _maximumSeconds);
    _hours = duration ~/ 3600;
    _minutes = duration % 3600 ~/ 60;
    _seconds = duration % 60;
    _hourController = FixedExtentScrollController(initialItem: _hours);
    _minuteController = FixedExtentScrollController(initialItem: _minutes);
    _secondController = FixedExtentScrollController(initialItem: _seconds);
  }

  int get _durationSeconds => _hours * 3600 + _minutes * 60 + _seconds;

  void _selectHour(int value) {
    setState(() {
      _hours = value;
      if (value == 24) {
        _minutes = 0;
        _seconds = 0;
      }
    });
    if (value == 24) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (!mounted) return;
        _minuteController.animateToItem(
          0,
          duration: const Duration(milliseconds: 180),
          curve: Curves.easeOut,
        );
        _secondController.animateToItem(
          0,
          duration: const Duration(milliseconds: 180),
          curve: Curves.easeOut,
        );
      });
    }
  }

  @override
  void dispose() {
    _hourController.dispose();
    _minuteController.dispose();
    _secondController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return SafeArea(
      child: Padding(
        padding: EdgeInsets.fromLTRB(
          24,
          4,
          24,
          24 + MediaQuery.viewInsetsOf(context).bottom,
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text(
              widget.isEditing
                  ? 'Update countdown timer'
                  : 'Create countdown timer',
              style: Theme.of(context).textTheme.titleLarge,
            ),
            const SizedBox(height: 6),
            Text(
              'Scroll each column to choose up to 24 hours.',
              style: Theme.of(
                context,
              ).textTheme.bodyMedium?.copyWith(color: AppPalette.textMuted),
            ),
            const SizedBox(height: 18),
            Row(
              children: [
                Expanded(
                  child: _DurationWheel(
                    key: const Key('countdown-hours-wheel'),
                    label: 'Hours',
                    controller: _hourController,
                    itemCount: 25,
                    onSelectedItemChanged: _selectHour,
                  ),
                ),
                const _DurationSeparator(),
                Expanded(
                  child: _DurationWheel(
                    key: const Key('countdown-minutes-wheel'),
                    label: 'Minutes',
                    controller: _minuteController,
                    itemCount: 60,
                    enabled: _hours != 24,
                    onSelectedItemChanged: (value) {
                      setState(() => _minutes = value);
                    },
                  ),
                ),
                const _DurationSeparator(),
                Expanded(
                  child: _DurationWheel(
                    key: const Key('countdown-seconds-wheel'),
                    label: 'Seconds',
                    controller: _secondController,
                    itemCount: 60,
                    enabled: _hours != 24,
                    onSelectedItemChanged: (value) {
                      setState(() => _seconds = value);
                    },
                  ),
                ),
              ],
            ),
            const SizedBox(height: 18),
            FilledButton(
              key: const Key('save-countdown-duration'),
              onPressed: _durationSeconds == 0
                  ? null
                  : () => Navigator.pop(context, _durationSeconds),
              child: const Text('Save timer'),
            ),
          ],
        ),
      ),
    );
  }
}

class _DurationWheel extends StatelessWidget {
  const _DurationWheel({
    super.key,
    required this.label,
    required this.controller,
    required this.itemCount,
    required this.onSelectedItemChanged,
    this.enabled = true,
  });

  final String label;
  final FixedExtentScrollController controller;
  final int itemCount;
  final ValueChanged<int> onSelectedItemChanged;
  final bool enabled;

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        Text(label, style: Theme.of(context).textTheme.bodySmall),
        const SizedBox(height: 4),
        AnimatedOpacity(
          duration: const Duration(milliseconds: 160),
          opacity: enabled ? 1 : .45,
          child: IgnorePointer(
            ignoring: !enabled,
            child: SizedBox(
              height: 176,
              child: CupertinoPicker.builder(
                scrollController: controller,
                itemExtent: 44,
                diameterRatio: 1.25,
                squeeze: 1,
                useMagnifier: true,
                magnification: 1.08,
                selectionOverlay: const DecoratedBox(
                  decoration: BoxDecoration(
                    border: Border.symmetric(
                      horizontal: BorderSide(color: AppPalette.border),
                    ),
                  ),
                ),
                childCount: itemCount,
                onSelectedItemChanged: onSelectedItemChanged,
                itemBuilder: (context, index) => Center(
                  child: Text(
                    index.toString().padLeft(2, '0'),
                    style: const TextStyle(
                      color: AppPalette.text,
                      fontSize: 24,
                      fontWeight: FontWeight.w600,
                      fontFeatures: [FontFeature.tabularFigures()],
                    ),
                  ),
                ),
              ),
            ),
          ),
        ),
      ],
    );
  }
}

class _DurationSeparator extends StatelessWidget {
  const _DurationSeparator();

  @override
  Widget build(BuildContext context) {
    return const Padding(
      padding: EdgeInsets.only(top: 38),
      child: Text(
        ':',
        style: TextStyle(
          color: AppPalette.textMuted,
          fontSize: 24,
          fontWeight: FontWeight.w600,
        ),
      ),
    );
  }
}

class _CountdownRingPainter extends CustomPainter {
  const _CountdownRingPainter({required this.progress});

  final double progress;

  @override
  void paint(Canvas canvas, Size size) {
    final center = size.center(Offset.zero);
    final radius = (size.shortestSide - 12) / 2;
    final trackPaint = Paint()
      ..color = AppPalette.primarySoft
      ..style = PaintingStyle.stroke
      ..strokeWidth = 10;
    final progressPaint = Paint()
      ..color = AppPalette.primaryDark
      ..style = PaintingStyle.stroke
      ..strokeCap = StrokeCap.round
      ..strokeWidth = 10;

    canvas.drawCircle(center, radius, trackPaint);
    canvas.drawArc(
      Rect.fromCircle(center: center, radius: radius),
      -math.pi / 2,
      math.pi * 2 * progress.clamp(0, 1),
      false,
      progressPaint,
    );
  }

  @override
  bool shouldRepaint(covariant _CountdownRingPainter oldDelegate) =>
      oldDelegate.progress != progress;
}

String _formatDuration(int seconds) {
  final hours = seconds ~/ 3600;
  final minutes = seconds % 3600 ~/ 60;
  final remainingSeconds = seconds % 60;
  return '${hours.toString().padLeft(2, '0')}:'
      '${minutes.toString().padLeft(2, '0')}:'
      '${remainingSeconds.toString().padLeft(2, '0')}';
}
