import 'package:flutter/material.dart';

class CreateCheckpointDraft {
  const CreateCheckpointDraft({
    required this.name,
    required this.description,
    required this.riskLevel,
  });

  final String name;
  final String description;
  final String riskLevel;
}

class UpdateCheckpointDraft {
  const UpdateCheckpointDraft({required this.name, required this.description});

  final String name;
  final String description;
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

  @override
  void dispose() {
    _nameController.dispose();
    _descriptionController.dispose();
    super.dispose();
  }

  void _submit() {
    if (_nameController.text.trim().isEmpty) return;
    Navigator.of(context).pop(
      CreateCheckpointDraft(
        name: _nameController.text,
        description: _descriptionController.text,
        riskLevel: _riskLevel,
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
    super.key,
  });

  final String initialName;
  final String initialDescription;

  @override
  State<UpdateCheckpointSheet> createState() => _UpdateCheckpointSheetState();
}

class _UpdateCheckpointSheetState extends State<UpdateCheckpointSheet> {
  late final TextEditingController _nameController;
  late final TextEditingController _descriptionController;

  @override
  void initState() {
    super.initState();
    _nameController = TextEditingController(text: widget.initialName);
    _descriptionController = TextEditingController(
      text: widget.initialDescription,
    );
  }

  @override
  void dispose() {
    _nameController.dispose();
    _descriptionController.dispose();
    super.dispose();
  }

  void _submit() {
    if (_nameController.text.trim().isEmpty) return;
    Navigator.of(context).pop(
      UpdateCheckpointDraft(
        name: _nameController.text,
        description: _descriptionController.text,
      ),
    );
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
              'The current checkpoint stays public until a map moderator approves these changes.',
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
            const Text('Only the name and description can be changed.'),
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
