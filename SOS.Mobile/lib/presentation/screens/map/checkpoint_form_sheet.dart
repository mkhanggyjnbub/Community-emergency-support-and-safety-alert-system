import 'package:material_ui/material_ui.dart';

class CreateCheckpointDraft {
  const CreateCheckpointDraft({
    required this.name,
    required this.description,
    required this.riskLevel,
    required this.visibility,
    this.expiresAt,
  });

  final String name;
  final String description;
  final String riskLevel;
  final String visibility;
  final DateTime? expiresAt;
}

class UpdateCheckpointDraft {
  const UpdateCheckpointDraft({
    required this.name,
    required this.description,
    required this.visibility,
    this.expiresAt,
  });

  final String name;
  final String description;
  final String visibility;
  final DateTime? expiresAt;
}

class CreateCheckpointSheet extends StatefulWidget {
  const CreateCheckpointSheet({required this.distanceMeters, super.key});

  final double distanceMeters;

  @override
  State<CreateCheckpointSheet> createState() => _CreateCheckpointSheetState();
}

class _CreateCheckpointSheetState extends State<CreateCheckpointSheet> {
  final _nameController = TextEditingController();
  final _descriptionController = TextEditingController();
  String _riskLevel = 'unknown';
  String _visibility = 'public';
  DateTime? _expiresAt = DateTime.now().toUtc().add(const Duration(hours: 24));

  Future<void> _selectExpiry() async {
    final now = DateTime.now();
    final initial = _expiresAt?.toLocal();
    final date = await showDatePicker(
      context: context,
      initialDate: initial != null && initial.isAfter(now) ? initial : now,
      firstDate: DateTime(now.year, now.month, now.day),
      lastDate: DateTime(now.year + 10),
    );
    if (date == null || !mounted) return;
    final time = await showTimePicker(
      context: context,
      initialTime: initial == null
          ? TimeOfDay.fromDateTime(now.add(const Duration(hours: 1)))
          : TimeOfDay.fromDateTime(initial),
    );
    if (time == null || !mounted) return;
    final selected = DateTime(
      date.year,
      date.month,
      date.day,
      time.hour,
      time.minute,
    );
    if (!selected.isAfter(DateTime.now())) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Expiry time must be in the future.')),
      );
      return;
    }
    setState(() => _expiresAt = selected.toUtc());
  }

  @override
  void dispose() {
    _nameController.dispose();
    _descriptionController.dispose();
    super.dispose();
  }

  void _submit() {
    if (_nameController.text.trim().isEmpty) return;
    if (_visibility == 'public' && _expiresAt == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Public checkpoints require an expiry time.'),
        ),
      );
      return;
    }
    Navigator.of(context).pop(
      CreateCheckpointDraft(
        name: _nameController.text,
        description: _descriptionController.text,
        riskLevel: _riskLevel,
        visibility: _visibility,
        expiresAt: _expiresAt,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: EdgeInsets.only(
        left: 20,
        top: 12,
        right: 20,
        bottom: MediaQuery.viewInsetsOf(context).bottom + 20,
      ),
      child: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Center(
              child: Container(
                width: 42,
                height: 4,
                decoration: BoxDecoration(
                  color: Theme.of(context).colorScheme.outlineVariant,
                  borderRadius: BorderRadius.circular(999),
                ),
              ),
            ),
            const SizedBox(height: 18),
            Text(
              'Create checkpoint',
              style: Theme.of(
                context,
              ).textTheme.headlineSmall?.copyWith(fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 6),
            Text(
              'Selected point is ${widget.distanceMeters.round()} m from your current location. Add details, then take a live photo.',
              style: TextStyle(
                color: Theme.of(context).colorScheme.primary,
                fontWeight: FontWeight.w600,
              ),
            ),
            const SizedBox(height: 16),
            TextField(
              controller: _nameController,
              maxLength: 150,
              autofocus: true,
              decoration: const InputDecoration(labelText: 'Name'),
            ),
            TextField(
              controller: _descriptionController,
              maxLength: 2000,
              maxLines: 3,
              decoration: const InputDecoration(labelText: 'Description'),
            ),
            DropdownButtonFormField<String>(
              initialValue: _riskLevel,
              decoration: const InputDecoration(labelText: 'Risk level'),
              items: const [
                DropdownMenuItem(value: 'unknown', child: Text('Unknown')),
                DropdownMenuItem(value: 'low', child: Text('Low')),
                DropdownMenuItem(value: 'medium', child: Text('Medium')),
                DropdownMenuItem(value: 'high', child: Text('High')),
                DropdownMenuItem(value: 'critical', child: Text('Critical')),
              ],
              onChanged: (value) {
                setState(() => _riskLevel = value ?? 'unknown');
              },
            ),
            const SizedBox(height: 12),
            _ExpiryField(
              value: _expiresAt,
              onPick: _selectExpiry,
              onClear: _visibility == 'private'
                  ? () => setState(() => _expiresAt = null)
                  : null,
              isRequired: _visibility == 'public',
            ),
            const SizedBox(height: 12),
            DropdownButtonFormField<String>(
              initialValue: _visibility,
              decoration: const InputDecoration(labelText: 'Who can see it?'),
              items: const [
                DropdownMenuItem(
                  value: 'public',
                  child: Text('Public - visible to everyone'),
                ),
                DropdownMenuItem(
                  value: 'private',
                  child: Text('Private - only visible to you'),
                ),
              ],
              onChanged: (value) {
                setState(() {
                  _visibility = value ?? 'public';
                  if (_visibility == 'public' && _expiresAt == null) {
                    _expiresAt = DateTime.now().toUtc().add(
                      const Duration(hours: 24),
                    );
                  }
                });
              },
            ),
            const SizedBox(height: 20),
            Row(
              mainAxisAlignment: MainAxisAlignment.end,
              children: [
                TextButton(
                  onPressed: () => Navigator.of(context).pop(),
                  child: const Text('Cancel'),
                ),
                const SizedBox(width: 8),
                FilledButton.icon(
                  onPressed: _submit,
                  icon: const Icon(Icons.camera_alt_outlined),
                  label: const Text('Take photo & submit'),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

class UpdateCheckpointSheet extends StatefulWidget {
  const UpdateCheckpointSheet({
    required this.initialName,
    required this.initialDescription,
    this.initialVisibility = 'public',
    this.initialExpiresAt,
    super.key,
  });

  final String initialName;
  final String initialDescription;
  final String initialVisibility;
  final DateTime? initialExpiresAt;

  @override
  State<UpdateCheckpointSheet> createState() => _UpdateCheckpointSheetState();
}

class _UpdateCheckpointSheetState extends State<UpdateCheckpointSheet> {
  late final TextEditingController _nameController;
  late final TextEditingController _descriptionController;
  late String _visibility;
  DateTime? _expiresAt;

  @override
  void initState() {
    super.initState();
    _nameController = TextEditingController(text: widget.initialName);
    _descriptionController = TextEditingController(
      text: widget.initialDescription,
    );
    _visibility = widget.initialVisibility;
    _expiresAt = widget.initialExpiresAt ??
        (widget.initialVisibility == 'public'
            ? DateTime.now().toUtc().add(const Duration(hours: 24))
            : null);
  }

  @override
  void dispose() {
    _nameController.dispose();
    _descriptionController.dispose();
    super.dispose();
  }

  void _submit() {
    if (_nameController.text.trim().isEmpty) return;
    if (_visibility == 'public' && _expiresAt == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Public checkpoints require an expiry time.'),
        ),
      );
      return;
    }
    Navigator.of(context).pop(
      UpdateCheckpointDraft(
        name: _nameController.text,
        description: _descriptionController.text,
        visibility: _visibility,
        expiresAt: _expiresAt,
      ),
    );
  }

  Future<void> _selectExpiry() async {
    final now = DateTime.now();
    final initial = _expiresAt?.toLocal();
    final date = await showDatePicker(
      context: context,
      initialDate: initial != null && initial.isAfter(now) ? initial : now,
      firstDate: DateTime(now.year, now.month, now.day),
      lastDate: DateTime(now.year + 10),
    );
    if (date == null || !mounted) return;
    final time = await showTimePicker(
      context: context,
      initialTime: initial == null
          ? TimeOfDay.fromDateTime(now.add(const Duration(hours: 1)))
          : TimeOfDay.fromDateTime(initial),
    );
    if (time == null || !mounted) return;
    final selected = DateTime(
      date.year,
      date.month,
      date.day,
      time.hour,
      time.minute,
    );
    if (!selected.isAfter(DateTime.now())) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Expiry time must be in the future.')),
      );
      return;
    }
    setState(() => _expiresAt = selected.toUtc());
  }

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: EdgeInsets.fromLTRB(
        20,
        20,
        20,
        MediaQuery.viewInsetsOf(context).bottom + 20,
      ),
      child: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text(
              'Request checkpoint update',
              style: Theme.of(context).textTheme.titleLarge,
            ),
            const SizedBox(height: 8),
            const Text(
              'The current checkpoint keeps its existing visibility until a map moderator approves these changes.',
            ),
            const SizedBox(height: 16),
            TextField(
              controller: _nameController,
              maxLength: 150,
              decoration: const InputDecoration(labelText: 'Name'),
            ),
            TextField(
              controller: _descriptionController,
              maxLength: 2000,
              maxLines: 3,
              decoration: const InputDecoration(labelText: 'Description'),
            ),
            DropdownButtonFormField<String>(
              initialValue: _visibility,
              decoration: const InputDecoration(labelText: 'Who can see it?'),
              items: const [
                DropdownMenuItem(
                  value: 'public',
                  child: Text('Public - visible to everyone'),
                ),
                DropdownMenuItem(
                  value: 'private',
                  child: Text('Private - only visible to you'),
                ),
              ],
              onChanged: (value) => setState(() {
                _visibility = value ?? _visibility;
                if (_visibility == 'public' && _expiresAt == null) {
                  _expiresAt = DateTime.now().toUtc().add(
                    const Duration(hours: 24),
                  );
                }
              }),
            ),
            const SizedBox(height: 12),
            _ExpiryField(
              value: _expiresAt,
              onPick: _selectExpiry,
              onClear: _visibility == 'private'
                  ? () => setState(() => _expiresAt = null)
                  : null,
              isRequired: _visibility == 'public',
            ),
            const SizedBox(height: 18),
            FilledButton(
              onPressed: _submit,
              child: const Text('Submit for approval'),
            ),
          ],
        ),
      ),
    );
  }
}

class _ExpiryField extends StatelessWidget {
  const _ExpiryField({
    required this.value,
    required this.onPick,
    required this.onClear,
    required this.isRequired,
  });

  final DateTime? value;
  final VoidCallback onPick;
  final VoidCallback? onClear;
  final bool isRequired;

  @override
  Widget build(BuildContext context) {
    final local = value?.toLocal();
    final label = local == null
        ? isRequired
              ? 'Choose when this public warning expires'
              : 'Until manually turned off'
        : '${MaterialLocalizations.of(context).formatMediumDate(local)} ${MaterialLocalizations.of(context).formatTimeOfDay(TimeOfDay.fromDateTime(local))}';
    return InputDecorator(
      decoration: const InputDecoration(
        labelText: 'Automatically hide at',
        border: OutlineInputBorder(),
      ).copyWith(
        helperText: isRequired
            ? 'Required for public warnings'
            : 'Optional for private warnings',
      ),
      child: Row(
        children: [
          Expanded(child: Text(label)),
          if (value != null && onClear != null)
            IconButton(
              onPressed: onClear,
              icon: const Icon(Icons.clear),
              tooltip: 'No expiry',
            ),
          IconButton(
            onPressed: onPick,
            icon: const Icon(Icons.event_outlined),
            tooltip: 'Choose date and time',
          ),
        ],
      ),
    );
  }
}
