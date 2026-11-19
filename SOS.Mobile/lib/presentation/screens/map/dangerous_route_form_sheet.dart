import 'package:material_ui/material_ui.dart';

class DangerousRouteDraft {
  const DangerousRouteDraft({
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

class CreateDangerousRouteSheet extends StatefulWidget {
  const CreateDangerousRouteSheet({
    super.key,
    this.initialName = '',
    this.initialDescription = '',
    this.initialRiskLevel = 'unknown',
    this.initialVisibility = 'public',
    this.initialExpiresAt,
    this.isUpdate = false,
  });

  final String initialName;
  final String initialDescription;
  final String initialRiskLevel;
  final String initialVisibility;
  final DateTime? initialExpiresAt;
  final bool isUpdate;

  @override
  State<CreateDangerousRouteSheet> createState() =>
      _CreateDangerousRouteSheetState();
}

class _CreateDangerousRouteSheetState extends State<CreateDangerousRouteSheet> {
  final _formKey = GlobalKey<FormState>();
  late final TextEditingController _name;
  late final TextEditingController _description;
  late String _riskLevel;
  DateTime? _expiresAt;
  late String _visibility;

  @override
  void initState() {
    super.initState();
    _name = TextEditingController(text: widget.initialName);
    _description = TextEditingController(text: widget.initialDescription);
    _riskLevel = widget.initialRiskLevel;
    _visibility = widget.initialVisibility;
    _expiresAt = widget.initialExpiresAt ??
        (widget.initialVisibility == 'public'
            ? DateTime.now().toUtc().add(const Duration(hours: 24))
            : null);
  }

  @override
  void dispose() {
    _name.dispose();
    _description.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Padding(
    padding: EdgeInsets.fromLTRB(
      20,
      18,
      20,
      MediaQuery.viewInsetsOf(context).bottom + 24,
    ),
    child: Form(
      key: _formKey,
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            widget.isUpdate ? 'Request route update' : 'Create dangerous route',
            style: Theme.of(
              context,
            ).textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w800),
          ),
          const SizedBox(height: 6),
          Text(
            widget.isUpdate
                ? 'Your changes will remain pending until a map moderator approves them.'
                : 'The two selected map points will be connected as one route. No 200 m restriction applies.',
          ),
          const SizedBox(height: 18),
          TextFormField(
            controller: _name,
            maxLength: 150,
            decoration: const InputDecoration(
              labelText: 'Route name',
              border: OutlineInputBorder(),
            ),
            validator: (value) => value == null || value.trim().isEmpty
                ? 'Enter a route name.'
                : null,
          ),
          const SizedBox(height: 12),
          TextFormField(
            controller: _description,
            maxLength: 2000,
            minLines: 2,
            maxLines: 4,
            decoration: const InputDecoration(
              labelText: 'Description',
              border: OutlineInputBorder(),
            ),
          ),
          const SizedBox(height: 12),
          DropdownButtonFormField<String>(
            initialValue: _riskLevel,
            decoration: const InputDecoration(
              labelText: 'Risk level',
              border: OutlineInputBorder(),
            ),
            items: const [
              DropdownMenuItem(value: 'unknown', child: Text('Unknown')),
              DropdownMenuItem(value: 'low', child: Text('Low')),
              DropdownMenuItem(value: 'medium', child: Text('Medium')),
              DropdownMenuItem(value: 'high', child: Text('High')),
              DropdownMenuItem(value: 'critical', child: Text('Critical')),
            ],
            onChanged: (value) => _riskLevel = value ?? 'unknown',
          ),
          const SizedBox(height: 12),
          DropdownButtonFormField<String>(
            initialValue: _visibility,
            decoration: const InputDecoration(
              labelText: 'Who can see it?',
              border: OutlineInputBorder(),
            ),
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
              _visibility = value ?? 'public';
              if (_visibility == 'public' && _expiresAt == null) {
                _expiresAt = DateTime.now().toUtc().add(
                  const Duration(hours: 24),
                );
              }
            }),
          ),
          const SizedBox(height: 12),
          _RouteExpiryField(
            value: _expiresAt,
            onPick: _selectExpiry,
            onClear: _visibility == 'private'
                ? () => setState(() => _expiresAt = null)
                : null,
            isRequired: _visibility == 'public',
          ),
          const SizedBox(height: 18),
          SizedBox(
            width: double.infinity,
            child: FilledButton.icon(
              onPressed: () {
                if (!_formKey.currentState!.validate()) return;
                if (_visibility == 'public' && _expiresAt == null) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    const SnackBar(
                      content: Text(
                        'Public dangerous routes require an expiry time.',
                      ),
                    ),
                  );
                  return;
                }
                Navigator.pop(
                  context,
                  DangerousRouteDraft(
                    name: _name.text.trim(),
                    description: _description.text.trim(),
                    riskLevel: _riskLevel,
                    visibility: _visibility,
                    expiresAt: _expiresAt,
                  ),
                );
              },
              icon: const Icon(Icons.route_outlined),
              label: Text(
                widget.isUpdate
                    ? 'Request update'
                    : _visibility == 'private'
                    ? 'Save privately'
                    : 'Submit for approval',
              ),
            ),
          ),
        ],
      ),
    ),
  );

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
}

class _RouteExpiryField extends StatelessWidget {
  const _RouteExpiryField({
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
