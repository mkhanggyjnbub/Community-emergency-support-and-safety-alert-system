import 'package:flutter/material.dart';

class DangerousRouteDraft {
  const DangerousRouteDraft({
    required this.name,
    required this.description,
    required this.riskLevel,
  });
  final String name;
  final String description;
  final String riskLevel;
}

class CreateDangerousRouteSheet extends StatefulWidget {
  const CreateDangerousRouteSheet({
    super.key,
    this.initialName = '',
    this.initialDescription = '',
    this.initialRiskLevel = 'unknown',
    this.isUpdate = false,
  });

  final String initialName;
  final String initialDescription;
  final String initialRiskLevel;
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

  @override
  void initState() {
    super.initState();
    _name = TextEditingController(text: widget.initialName);
    _description = TextEditingController(text: widget.initialDescription);
    _riskLevel = widget.initialRiskLevel;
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
          const SizedBox(height: 18),
          SizedBox(
            width: double.infinity,
            child: FilledButton.icon(
              onPressed: () {
                if (!_formKey.currentState!.validate()) return;
                Navigator.pop(
                  context,
                  DangerousRouteDraft(
                    name: _name.text.trim(),
                    description: _description.text.trim(),
                    riskLevel: _riskLevel,
                  ),
                );
              },
              icon: const Icon(Icons.route_outlined),
              label: Text(
                widget.isUpdate ? 'Request update' : 'Submit for approval',
              ),
            ),
          ),
        ],
      ),
    ),
  );
}
