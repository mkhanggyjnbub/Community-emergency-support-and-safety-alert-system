import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';
import '../../models/province_address_option.dart';
import '../../providers/profile_provider.dart';

class ProfileAddressFields extends StatefulWidget {
  const ProfileAddressFields({
    super.key,
    required this.initialAddress,
    required this.onChanged,
    this.enabled = true,
    this.loadOptions,
  });
  final String initialAddress;
  final ValueChanged<String?> onChanged;
  final bool enabled;
  final Future<List<ProvinceAddressOption>> Function()? loadOptions;

  @override
  State<ProfileAddressFields> createState() => _ProfileAddressFieldsState();
}

class _ProfileAddressFieldsState extends State<ProfileAddressFields> {
  final _province = TextEditingController();
  final _ward = TextEditingController();
  final _provinceFocus = FocusNode();
  final _wardFocus = FocusNode();
  List<ProvinceAddressOption> _options = [];
  bool _loading = true;
  bool _failed = false;
  bool _changed = false;
  String? _previousProvince;

  ProvinceAddressOption? get _selectedProvince {
    final name = matchAddressOption(
      _options.map((p) => p.name),
      _province.text,
    );
    for (final province in _options) {
      if (province.name == name) return province;
    }
    return null;
  }

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _failed = false;
    });
    try {
      final options =
          await (widget.loadOptions?.call() ??
              context.read<ProfileProvider>().getAddressOptions());
      if (!mounted) return;
      setState(() {
        _options = options;
        _loading = false;
        final separator = widget.initialAddress.indexOf(' - ');
        if (!_changed && separator > 0) {
          final province = matchAddressOption(
            options.map((p) => p.name),
            widget.initialAddress.substring(0, separator),
          );
          if (province != null) {
            final data = options.firstWhere((p) => p.name == province);
            final ward = matchAddressOption(
              data.wards,
              widget.initialAddress.substring(separator + 3),
            );
            if (ward != null) {
              _province.text = province;
              _ward.text = ward;
            }
          }
        }
        _previousProvince = _selectedProvince?.name;
      });
      _emit();
    } catch (_) {
      if (mounted) {
        setState(() {
          _loading = false;
          _failed = true;
        });
      }
    }
  }

  void _editProvince(String value) {
    setState(() {
      final current = _selectedProvince?.name;
      if (current != _previousProvince) _ward.clear();
      _previousProvince = current;
      _changed = true;
    });
    _emit();
  }

  void _emit() {
    final province = _selectedProvince;
    final ward = matchAddressOption(province?.wards ?? [], _ward.text);
    widget.onChanged(
      _province.text.trim().isEmpty && _ward.text.trim().isEmpty
          ? ''
          : province != null && ward != null
          ? '${province.name} - $ward'
          : null,
    );
  }

  Widget _field({
    required String label,
    required String keyName,
    required TextEditingController controller,
    required FocusNode focus,
    required List<String> values,
    required bool enabled,
    required void Function(String) onChanged,
    required String? Function(String?) validator,
  }) => LayoutBuilder(
    builder: (context, constraints) => RawAutocomplete<String>(
      textEditingController: controller,
      focusNode: focus,
      optionsBuilder: (value) => enabled
          ? values.where(
              (v) => addressSearchKey(v).contains(addressSearchKey(value.text)),
            )
          : const Iterable<String>.empty(),
      onSelected: onChanged,
      fieldViewBuilder: (context, fieldController, fieldFocus, submit) =>
          TextFormField(
            key: ValueKey(keyName),
            controller: fieldController,
            focusNode: fieldFocus,
            enabled: enabled,
            onChanged: onChanged,
            onFieldSubmitted: (_) => submit(),
            validator: validator,
            decoration: InputDecoration(
              labelText: label,
              hintText: 'Type to search or select',
              prefixIcon: const Icon(Icons.location_on_outlined),
            ),
          ),
      optionsViewBuilder: (context, select, options) => Align(
        alignment: Alignment.topLeft,
        child: Material(
          elevation: 4,
          borderRadius: BorderRadius.circular(12),
          child: SizedBox(
            width: constraints.maxWidth,
            height: 200,
            child: ListView.builder(
              padding: EdgeInsets.zero,
              itemCount: options.length,
              itemBuilder: (context, index) {
                final value = options.elementAt(index);
                return ListTile(title: Text(value), onTap: () => select(value));
              },
            ),
          ),
        ),
      ),
    ),
  );

  @override
  Widget build(BuildContext context) {
    final selected = _selectedProvince;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        _field(
          label: 'Province / City',
          keyName: 'address-province',
          controller: _province,
          focus: _provinceFocus,
          values: _options.map((p) => p.name).toList(),
          enabled: widget.enabled && !_loading && !_failed,
          onChanged: _editProvince,
          validator: (_) {
            return _selectedProvince == null
                ? 'Select a valid province/city first.'
                : null;
          },
        ),
        const SizedBox(height: 16),
        _field(
          label: 'Ward / Commune',
          keyName: 'address-ward',
          controller: _ward,
          focus: _wardFocus,
          values: selected?.wards ?? [],
          enabled: widget.enabled && selected != null && !_loading && !_failed,
          onChanged: (_) {
            _changed = true;
            _emit();
          },
          validator: (_) {
            return matchAddressOption(
                      _selectedProvince?.wards ?? [],
                      _ward.text,
                    ) ==
                    null
                ? 'Select a ward/commune belonging to this province.'
                : null;
          },
        ),
        if (_loading) const LinearProgressIndicator(),
        if (!_loading && !_failed && selected == null)
          Padding(
            padding: const EdgeInsets.only(top: 8),
            child: Text(
              !_changed && widget.initialAddress.isNotEmpty
                  ? 'Current address: ${widget.initialAddress}. Select both fields to replace it.'
                  : 'Select a province/city before choosing a ward/commune.',
              style: Theme.of(context).textTheme.bodySmall,
            ),
          ),
        if (_failed) ...[
          const Text(
            'Could not load address options. Retry before saving your profile.',
          ),
          TextButton(
            onPressed: _load,
            child: const Text('Retry address options'),
          ),
        ],
      ],
    );
  }

  @override
  void dispose() {
    _province.dispose();
    _ward.dispose();
    _provinceFocus.dispose();
    _wardFocus.dispose();
    super.dispose();
  }
}
