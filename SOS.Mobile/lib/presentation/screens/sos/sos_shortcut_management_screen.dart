import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../models/sos_shortcut_model.dart';
import '../../../providers/sos_provider.dart';

class SosShortcutManagementScreen extends StatefulWidget {
  const SosShortcutManagementScreen({
    super.key,
    required this.initialShortcuts,
    this.initialSlot,
    this.createShortcut = false,
  });

  final List<SosShortcutItem?> initialShortcuts;
  final int? initialSlot;
  final bool createShortcut;

  @override
  State<SosShortcutManagementScreen> createState() =>
      _SosShortcutManagementScreenState();
}

class _SosShortcutManagementScreenState
    extends State<SosShortcutManagementScreen> {
  late final List<SosShortcutItem?> _shortcuts;
  int? _editingSlot;
  bool _creatingSlot = false;

  @override
  void initState() {
    super.initState();
    _shortcuts = List<SosShortcutItem?>.generate(
      4,
      (index) => index < widget.initialShortcuts.length
          ? widget.initialShortcuts[index]
          : null,
    );
    _editingSlot = widget.initialSlot;
    if (widget.createShortcut) {
      final emptySlot = _shortcuts.indexOf(null);
      if (_editingSlot == null && emptySlot >= 0) _editingSlot = emptySlot;
      _creatingSlot = _editingSlot != null;
    }
  }

  void _editSlot(int index) => setState(() {
    _editingSlot = index;
    _creatingSlot = widget.createShortcut;
  });

  void _deleteSlot(int index) => setState(() => _shortcuts[index] = null);

  void _saveShortcut(SosShortcutItem shortcut) {
    final slot = _editingSlot;
    if (slot == null) return;
    setState(() {
      _shortcuts[slot] = shortcut;
      _editingSlot = null;
      _creatingSlot = false;
    });
  }

  Future<void> _finish() async {
    try {
      await context.read<SosProvider>().saveShortcuts(_shortcuts);
      if (!mounted) return;
      Navigator.of(
        context,
      ).pop(List<SosShortcutItem?>.unmodifiable(_shortcuts));
    } catch (_) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text(
            'Unable to save shortcuts on this device. Please try again.',
          ),
        ),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final editingSlot = _editingSlot;
    return Scaffold(
      backgroundColor: const Color(0xFFF6F9F8),
      appBar: AppBar(
        backgroundColor: const Color(0xFFF6F9F8),
        surfaceTintColor: Colors.transparent,
        leading: IconButton(
          tooltip: editingSlot == null ? 'Back' : 'Cancel editing',
          onPressed: editingSlot == null
              ? Navigator.of(context).pop
              : () => setState(() => _editingSlot = null),
          icon: const Icon(Icons.arrow_back_ios_new_rounded),
        ),
        title: Text(
          editingSlot == null
              ? widget.createShortcut
                    ? 'Create SOS Shortcut'
                    : 'SOS Shortcuts'
              : _creatingSlot || _shortcuts[editingSlot] == null
              ? 'Create SOS Shortcut'
              : 'Edit SOS Shortcut',
        ),
      ),
      body: SafeArea(
        child: editingSlot == null
            ? _ShortcutSlotsView(
                shortcuts: _shortcuts,
                createMode: widget.createShortcut,
                onEdit: _editSlot,
                onDelete: _deleteSlot,
                onSave: _finish,
              )
            : _ShortcutEditor(
                key: ValueKey('shortcut-editor-$editingSlot'),
                slotIndex: editingSlot,
                initialValue: _creatingSlot ? null : _shortcuts[editingSlot],
                onSave: _saveShortcut,
              ),
      ),
    );
  }
}

class _ShortcutSlotsView extends StatelessWidget {
  const _ShortcutSlotsView({
    required this.shortcuts,
    required this.createMode,
    required this.onEdit,
    required this.onDelete,
    required this.onSave,
  });

  final List<SosShortcutItem?> shortcuts;
  final bool createMode;
  final ValueChanged<int> onEdit;
  final ValueChanged<int> onDelete;
  final VoidCallback onSave;

  @override
  Widget build(BuildContext context) {
    final usedCount = shortcuts.whereType<SosShortcutItem>().length;
    return ListView(
      padding: const EdgeInsets.fromLTRB(20, 12, 20, 24),
      children: [
        Container(
          padding: const EdgeInsets.all(18),
          decoration: BoxDecoration(
            color: const Color(0xFFEFFAF6),
            borderRadius: BorderRadius.circular(20),
            border: Border.all(color: const Color(0xFFB9E8D8)),
          ),
          child: Row(
            children: [
              const Icon(
                Icons.grid_view_rounded,
                color: Color(0xFF0FAD7E),
                size: 32,
              ),
              const SizedBox(width: 14),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      '$usedCount/4 slots in use',
                      style: const TextStyle(
                        color: Color(0xFF172033),
                        fontSize: 18,
                        fontWeight: FontWeight.w800,
                      ),
                    ),
                    const SizedBox(height: 4),
                    const Text(
                      'You can create up to 4 shortcuts. Delete or replace a slot to use another type.',
                      style: TextStyle(
                        color: Color(0xFF64748B),
                        fontSize: 13,
                        height: 1.4,
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: 20),
        if (createMode && usedCount == 4) ...[
          const Text('Select a slot to replace with a new shortcut.'),
          const SizedBox(height: 12),
        ],
        const Text(
          '4 SHORTCUT SLOTS',
          style: TextStyle(
            color: Color(0xFF475569),
            fontSize: 12,
            fontWeight: FontWeight.w800,
            letterSpacing: 1.1,
          ),
        ),
        const SizedBox(height: 10),
        GridView.builder(
          shrinkWrap: true,
          physics: const NeverScrollableScrollPhysics(),
          itemCount: 4,
          gridDelegate: const SliverGridDelegateWithFixedCrossAxisCount(
            crossAxisCount: 2,
            mainAxisSpacing: 12,
            crossAxisSpacing: 12,
            childAspectRatio: .78,
          ),
          itemBuilder: (context, index) => _ShortcutSlotCard(
            key: ValueKey('shortcut-slot-$index'),
            index: index,
            shortcut: shortcuts[index],
            createMode: createMode,
            onEdit: () => onEdit(index),
            onDelete: () => onDelete(index),
          ),
        ),
        const SizedBox(height: 22),
        FilledButton.icon(
          key: const ValueKey('save-shortcut-slots'),
          onPressed: onSave,
          icon: const Icon(Icons.check_rounded),
          label: const Text('Save 4 slots'),
          style: FilledButton.styleFrom(
            backgroundColor: const Color(0xFF0FAD7E),
            minimumSize: const Size.fromHeight(52),
          ),
        ),
      ],
    );
  }
}

class _ShortcutSlotCard extends StatelessWidget {
  const _ShortcutSlotCard({
    super.key,
    required this.index,
    required this.shortcut,
    required this.createMode,
    required this.onEdit,
    required this.onDelete,
  });

  final int index;
  final SosShortcutItem? shortcut;
  final bool createMode;
  final VoidCallback onEdit;
  final VoidCallback onDelete;

  @override
  Widget build(BuildContext context) {
    final item = shortcut;
    if (item == null) {
      return InkWell(
        key: ValueKey('add-shortcut-slot-$index'),
        onTap: onEdit,
        borderRadius: BorderRadius.circular(20),
        child: Container(
          padding: const EdgeInsets.all(14),
          decoration: BoxDecoration(
            color: Colors.white,
            borderRadius: BorderRadius.circular(20),
            border: Border.all(
              color: const Color(0xFF94A3B8),
              style: BorderStyle.solid,
            ),
          ),
          child: Column(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Container(
                width: 52,
                height: 52,
                decoration: const BoxDecoration(
                  color: Color(0xFFEFFAF6),
                  shape: BoxShape.circle,
                ),
                child: const Icon(
                  Icons.add_rounded,
                  color: Color(0xFF0FAD7E),
                  size: 30,
                ),
              ),
              const SizedBox(height: 12),
              Text(
                'Slot ${index + 1}',
                style: const TextStyle(fontWeight: FontWeight.w800),
              ),
              const SizedBox(height: 4),
              const Text(
                'Create shortcut',
                style: TextStyle(color: Color(0xFF64748B), fontSize: 12),
              ),
            ],
          ),
        ),
      );
    }

    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: item.color.withValues(alpha: .32)),
        boxShadow: const [
          BoxShadow(
            color: Color(0x0F0F172A),
            blurRadius: 12,
            offset: Offset(0, 5),
          ),
        ],
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Container(
                width: 46,
                height: 46,
                decoration: BoxDecoration(
                  color: item.color.withValues(alpha: .12),
                  shape: BoxShape.circle,
                ),
                child: Icon(item.icon, color: item.color),
              ),
              IconButton(
                key: ValueKey('delete-shortcut-$index'),
                tooltip: 'Delete shortcut',
                onPressed: onDelete,
                icon: const Icon(
                  Icons.delete_outline_rounded,
                  color: Color(0xFFDC2626),
                ),
              ),
            ],
          ),
          const Spacer(),
          Text(
            'Slot ${index + 1}',
            style: const TextStyle(
              color: Color(0xFF64748B),
              fontSize: 11,
              fontWeight: FontWeight.w700,
            ),
          ),
          const SizedBox(height: 3),
          Text(
            item.name,
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
            style: const TextStyle(
              color: Color(0xFF172033),
              fontSize: 16,
              fontWeight: FontWeight.w800,
            ),
          ),
          const SizedBox(height: 8),
          Wrap(
            spacing: 6,
            runSpacing: 4,
            children: [
              if (item.notifyContacts)
                const _FeatureBadge(
                  icon: Icons.campaign_rounded,
                  label: 'Supporter',
                ),
              if (item.notifySafetyCircle)
                const _FeatureBadge(
                  icon: Icons.groups_rounded,
                  label: 'Safety Circle',
                ),
              if (item.useContactSettings)
                const _FeatureBadge(
                  icon: Icons.contacts_rounded,
                  label: 'Contact',
                ),
              if (item.autoRecordEvidence)
                const _FeatureBadge(
                  icon: Icons.mic_rounded,
                  label: 'Record audio',
                ),
            ],
          ),
          const SizedBox(height: 8),
          SizedBox(
            width: double.infinity,
            child: OutlinedButton.icon(
              key: ValueKey('replace-shortcut-$index'),
              onPressed: onEdit,
              icon: Icon(
                createMode ? Icons.add_rounded : Icons.edit_outlined,
                size: 18,
              ),
              label: Text(createMode ? 'Create' : 'Edit'),
            ),
          ),
        ],
      ),
    );
  }
}

class _FeatureBadge extends StatelessWidget {
  const _FeatureBadge({required this.icon, required this.label});

  final IconData icon;
  final String label;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 3),
      decoration: BoxDecoration(
        color: const Color(0xFFEFFAF6),
        borderRadius: BorderRadius.circular(20),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(icon, size: 13, color: const Color(0xFF07865F)),
          const SizedBox(width: 3),
          Text(
            label,
            style: const TextStyle(
              color: Color(0xFF07865F),
              fontSize: 10,
              fontWeight: FontWeight.w700,
            ),
          ),
        ],
      ),
    );
  }
}

class _ShortcutEditor extends StatefulWidget {
  const _ShortcutEditor({
    super.key,
    required this.slotIndex,
    required this.initialValue,
    required this.onSave,
  });

  final int slotIndex;
  final SosShortcutItem? initialValue;
  final ValueChanged<SosShortcutItem> onSave;

  @override
  State<_ShortcutEditor> createState() => _ShortcutEditorState();
}

class _ShortcutEditorState extends State<_ShortcutEditor> {
  final _formKey = GlobalKey<FormState>();
  late final TextEditingController _nameController;
  late SosShortcutType _type;
  late bool _notifyContacts;
  late bool _notifySafetyCircle;
  late bool _useContactSettings;
  late bool _autoRecordEvidence;

  @override
  void initState() {
    super.initState();
    _nameController = TextEditingController(text: widget.initialValue?.name);
    _type = widget.initialValue?.type ?? SosShortcutType.other;
    _notifyContacts = widget.initialValue?.notifyContacts ?? false;
    _notifySafetyCircle = widget.initialValue?.notifySafetyCircle ?? false;
    _useContactSettings = widget.initialValue?.useContactSettings ?? true;
    _autoRecordEvidence = widget.initialValue?.autoRecordEvidence ?? false;
  }

  @override
  void dispose() {
    _nameController.dispose();
    super.dispose();
  }

  void _submit() {
    if (!_formKey.currentState!.validate()) return;
    widget.onSave(
      SosShortcutItem(
        name: _nameController.text.trim(),
        type: _type,
        notifyContacts: _notifyContacts,
        notifySafetyCircle: _notifySafetyCircle,
        useContactSettings: _useContactSettings,
        autoRecordEvidence: _autoRecordEvidence,
      ),
    );
  }

  Future<void> _changeAutoRecordEvidence(bool enabled) async {
    if (!enabled) {
      setState(() => _autoRecordEvidence = false);
      return;
    }

    var granted = false;
    try {
      granted = await context.read<SosProvider>().requestRecordingPermission();
    } catch (_) {
      granted = false;
    }
    if (!mounted) return;
    if (granted) {
      setState(() => _autoRecordEvidence = true);
      return;
    }
    ScaffoldMessenger.of(context).showSnackBar(
      const SnackBar(
        content: Text(
          'Microphone permission is required to record SOS audio as evidence.',
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Form(
      key: _formKey,
      child: ListView(
        padding: const EdgeInsets.fromLTRB(20, 12, 20, 24),
        children: [
          Container(
            padding: const EdgeInsets.all(18),
            decoration: BoxDecoration(
              color: Colors.white,
              borderRadius: BorderRadius.circular(20),
              border: Border.all(color: const Color(0xFFDCE7E3)),
            ),
            child: Row(
              children: [
                Container(
                  width: 48,
                  height: 48,
                  decoration: BoxDecoration(
                    color: _type.color.withValues(alpha: .12),
                    shape: BoxShape.circle,
                  ),
                  child: Icon(_type.icon, color: _type.color),
                ),
                const SizedBox(width: 14),
                Expanded(
                  child: Text(
                    'Configuring slot ${widget.slotIndex + 1}/4',
                    style: const TextStyle(
                      color: Color(0xFF172033),
                      fontSize: 17,
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 22),
          TextFormField(
            key: const ValueKey('shortcut-name-field'),
            controller: _nameController,
            maxLength: 50,
            textCapitalization: TextCapitalization.sentences,
            decoration: const InputDecoration(
              labelText: 'Shortcut name',
              hintText: 'For example: Pick up child, Allergy, Need police',
              prefixIcon: Icon(Icons.edit_outlined),
              filled: true,
              fillColor: Colors.white,
            ),
            validator: (value) => value == null || value.trim().isEmpty
                ? 'Shortcut name is required.'
                : null,
          ),
          const SizedBox(height: 16),
          const Text(
            'SELECT SHORTCUT TYPE',
            style: TextStyle(
              color: Color(0xFF475569),
              fontSize: 12,
              fontWeight: FontWeight.w800,
              letterSpacing: 1.1,
            ),
          ),
          const SizedBox(height: 10),
          RadioGroup<SosShortcutType>(
            groupValue: _type,
            onChanged: (value) => setState(() => _type = value!),
            child: Column(
              children: SosShortcutType.values
                  .map(
                    (type) => Padding(
                      padding: const EdgeInsets.only(bottom: 8),
                      child: RadioListTile<SosShortcutType>(
                        key: ValueKey('shortcut-type-${type.name}'),
                        value: type,
                        secondary: Icon(type.icon, color: type.color),
                        title: Text(type.label),
                        tileColor: Colors.white,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(14),
                          side: BorderSide(
                            color: _type == type
                                ? type.color
                                : const Color(0xFFDCE7E3),
                          ),
                        ),
                      ),
                    ),
                  )
                  .toList(),
            ),
          ),
          const SizedBox(height: 8),
          SwitchListTile.adaptive(
            key: const ValueKey('shortcut-notify-contacts'),
            value: _notifyContacts,
            onChanged: (value) => setState(() => _notifyContacts = value),
            secondary: const Icon(Icons.campaign_outlined),
            title: const Text('Notify Supporters and Dispatchers'),
            subtitle: const Text(
              'Send an SOS request to Supporters and Dispatchers so they can respond and help.',
            ),
            tileColor: Colors.white,
            shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(14),
              side: const BorderSide(color: Color(0xFFDCE7E3)),
            ),
          ),
          const SizedBox(height: 8),
          SwitchListTile.adaptive(
            key: const ValueKey('shortcut-notify-safety-circle'),
            value: _notifySafetyCircle,
            onChanged: (value) => setState(() => _notifySafetyCircle = value),
            secondary: const Icon(Icons.groups_outlined),
            title: const Text('Notify Safety Circle'),
            subtitle: const Text(
              'Send an SOS alert to accepted Safety Circle members.',
            ),
            tileColor: Colors.white,
            shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(14),
              side: const BorderSide(color: Color(0xFFDCE7E3)),
            ),
          ),
          const SizedBox(height: 8),
          SwitchListTile.adaptive(
            key: const ValueKey('shortcut-use-contact-settings'),
            value: _useContactSettings,
            onChanged: (value) => setState(() => _useContactSettings = value),
            secondary: const Icon(Icons.contacts_outlined),
            title: const Text('Use contact settings'),
            subtitle: const Text(
              'Send SMS messages and make calls using the configured emergency contact channels.',
            ),
            tileColor: Colors.white,
            shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(14),
              side: const BorderSide(color: Color(0xFFDCE7E3)),
            ),
          ),
          const SizedBox(height: 8),
          SwitchListTile.adaptive(
            key: const ValueKey('shortcut-auto-record'),
            value: _autoRecordEvidence,
            onChanged: _changeAutoRecordEvidence,
            secondary: const Icon(Icons.mic_none_rounded),
            title: const Text('Record audio automatically'),
            subtitle: const Text(
              'The audio recording will be saved as evidence when the SOS ends.',
            ),
            tileColor: Colors.white,
            shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(14),
              side: const BorderSide(color: Color(0xFFDCE7E3)),
            ),
          ),
          const SizedBox(height: 14),
          FilledButton.icon(
            key: const ValueKey('submit-shortcut-editor'),
            onPressed: _submit,
            icon: const Icon(Icons.check_rounded),
            label: Text(
              widget.initialValue == null ? 'Create shortcut' : 'Save changes',
            ),
            style: FilledButton.styleFrom(
              backgroundColor: const Color(0xFF0FAD7E),
              minimumSize: const Size.fromHeight(52),
            ),
          ),
        ],
      ),
    );
  }
}

extension SosShortcutTypeStyle on SosShortcutType {
  String get label => switch (this) {
    SosShortcutType.family => 'Family',
    SosShortcutType.medical => 'Medical',
    SosShortcutType.fire => 'Fire',
    SosShortcutType.police => 'Police',
    SosShortcutType.other => 'Other',
  };

  IconData get icon => switch (this) {
    SosShortcutType.family => Icons.family_restroom_rounded,
    SosShortcutType.medical => Icons.medical_services_outlined,
    SosShortcutType.fire => Icons.local_fire_department_outlined,
    SosShortcutType.police => Icons.shield_outlined,
    SosShortcutType.other => Icons.bolt_outlined,
  };

  Color get color => switch (this) {
    SosShortcutType.family => const Color(0xFF4F46E5),
    SosShortcutType.medical => const Color(0xFF10B981),
    SosShortcutType.fire => const Color(0xFFEF4444),
    SosShortcutType.police => const Color(0xFF0EA5A4),
    SosShortcutType.other => const Color(0xFF64748B),
  };
}

extension SosShortcutItemStyle on SosShortcutItem {
  IconData get icon => type.icon;

  Color get color => type.color;
}
