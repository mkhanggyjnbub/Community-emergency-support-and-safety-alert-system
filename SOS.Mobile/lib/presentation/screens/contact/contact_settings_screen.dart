import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../models/app_failure.dart';
import '../../../providers/contact_provider.dart';
import '../../../providers/session_provider.dart';
import '../../../services/device_contacts_service.dart';

class ContactSettingsScreen extends StatefulWidget {
  const ContactSettingsScreen({super.key});
  @override
  State<ContactSettingsScreen> createState() => _ContactSettingsScreenState();
}

class _DraftContact {
  _DraftContact(
    this.id,
    this.name,
    this.phone,
    this.sms,
    this.call,
    this.priority,
  );
  final String? id;
  String name;
  String? phone;
  bool sms;
  bool call;
  int priority;
  Map<String, dynamic> toJson() => {
    'contactId': id,
    'contactName': name,
    'phoneNumber': phone,
    'smsEnabled': sms,
    'callEnabled': call,
    'priorityOrder': priority,
  };
}

class _ContactSettingsScreenState extends State<ContactSettingsScreen> {
  final _name = TextEditingController();
  final _phone = TextEditingController();
  final _message = TextEditingController();
  final _device = DeviceContactsService();
  List<_DraftContact> _contacts = [];
  bool _ready = false;
  bool _saving = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  @override
  void dispose() {
    _name.dispose();
    _phone.dispose();
    _message.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    final user = context.read<SessionProvider>().currentUser;
    if (user == null) return;
    await context.read<ContactProvider>().load(user);
    if (mounted &&
        context.read<ContactProvider>().state == ContactLoadState.loaded) {
      _restore();
    }
  }

  void _normalize() {
    var priority = 0;
    for (final item in _contacts) {
      item.priority = item.call ? ++priority : 0;
    }
  }

  void _restore() {
    final saved = context.read<ContactProvider>();
    setState(() {
      _contacts = saved.contacts
          .map(
            (item) => _DraftContact(
              item.contactId,
              item.contactName,
              item.phoneNumber,
              item.smsEnabled,
              item.callEnabled,
              item.priorityOrder,
            ),
          )
          .toList();
      _message.text = saved.smsContent;
      _ready = true;
      _normalize();
    });
  }

  void _notice(String message) => ScaffoldMessenger.of(
    context,
  ).showSnackBar(SnackBar(content: Text(message)));

  void _add(String name, String phone) {
    if (name.trim().isEmpty || phone.trim().isEmpty) {
      _notice('Hãy nhập tên và số điện thoại.');
      return;
    }
    final normalized = DeviceContactsService.normalizePhone(phone);
    if (normalized == null) {
      _notice('Số phải theo E.164 hoặc là số di động Việt Nam hợp lệ.');
      return;
    }
    if (_contacts.any(
      (item) =>
          item.phone != null &&
          DeviceContactsService.normalizePhone(item.phone!) == normalized,
    )) {
      _notice('Số điện thoại đã có trong danh sách.');
      return;
    }
    setState(() {
      _contacts.add(
        _DraftContact(null, name.trim(), normalized, true, false, 0),
      );
      _name.clear();
      _phone.clear();
    });
  }

  Future<void> _edit(_DraftContact contact) async {
    final name = TextEditingController(text: contact.name);
    final phone = TextEditingController(text: contact.phone ?? '');
    final formKey = GlobalKey<FormState>();
    final values = await showDialog<(String, String)>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: const Text('Sửa liên hệ'),
        content: Form(
          key: formKey,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              TextFormField(
                controller: name,
                maxLength: 150,
                decoration: const InputDecoration(labelText: 'Tên liên hệ'),
                validator: (value) => value == null || value.trim().isEmpty
                    ? 'Hãy nhập tên liên hệ.'
                    : null,
              ),
              TextFormField(
                controller: phone,
                keyboardType: TextInputType.phone,
                decoration: const InputDecoration(labelText: 'Số điện thoại'),
                validator: (value) {
                  final normalized = value == null
                      ? null
                      : DeviceContactsService.normalizePhone(value);
                  if (normalized == null) return 'Số điện thoại không hợp lệ.';
                  if (_contacts.any(
                    (item) =>
                        item != contact &&
                        item.phone != null &&
                        DeviceContactsService.normalizePhone(item.phone!) ==
                            normalized,
                  )) {
                    return 'Số điện thoại đã có trong danh sách.';
                  }
                  return null;
                },
              ),
            ],
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialog),
            child: const Text('Hủy'),
          ),
          FilledButton(
            onPressed: () {
              if (formKey.currentState!.validate()) {
                Navigator.pop(dialog, (
                  name.text.trim(),
                  DeviceContactsService.normalizePhone(phone.text)!,
                ));
              }
            },
            child: const Text('Áp dụng'),
          ),
        ],
      ),
    );
    name.dispose();
    phone.dispose();
    if (values == null || !mounted) return;
    setState(() {
      contact.name = values.$1;
      contact.phone = values.$2;
    });
  }

  Future<void> _chooseDevice({bool family = false}) async {
    try {
      final all = await _device.readContacts();
      if (!mounted) return;
      final choices = family ? _device.familySuggestions(all) : all;
      if (choices.isEmpty) {
        _notice(
          family
              ? 'Không tìm thấy gợi ý người thân.'
              : 'Danh bạ không có số điện thoại.',
        );
        return;
      }
      final chosen = await showModalBottomSheet<DeviceContactChoice>(
        context: context,
        isScrollControlled: true,
        builder: (sheet) => SafeArea(
          child: SizedBox(
            height: MediaQuery.sizeOf(sheet).height * .7,
            child: Column(
              children: [
                Padding(
                  padding: const EdgeInsets.all(16),
                  child: Text(
                    family ? 'Gợi ý người thân' : 'Chọn từ danh bạ',
                    style: Theme.of(sheet).textTheme.titleLarge,
                  ),
                ),
                Expanded(
                  child: ListView.builder(
                    itemCount: choices.length,
                    itemBuilder: (_, index) => ListTile(
                      title: Text(choices[index].name),
                      subtitle: Text(choices[index].phone),
                      onTap: () => Navigator.pop(sheet, choices[index]),
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      );
      if (chosen != null && mounted) _add(chosen.name, chosen.phone);
    } on ContactsPermissionDenied {
      if (mounted) _notice('Cần cấp quyền đọc danh bạ để chọn liên hệ.');
    } catch (_) {
      if (mounted) _notice('Không thể đọc danh bạ thiết bị.');
    }
  }

  void _move(_DraftContact contact, int direction) {
    final calls = _contacts.where((item) => item.call).toList();
    final target = calls.indexOf(contact) + direction;
    if (target < 0 || target >= calls.length) return;
    setState(() {
      final other = calls[target];
      final first = _contacts.indexOf(contact),
          second = _contacts.indexOf(other);
      _contacts[first] = other;
      _contacts[second] = contact;
      _normalize();
    });
  }

  Future<void> _save() async {
    if (_saving) return;
    setState(() => _saving = true);
    final draft = _contacts.map((item) => item.toJson()).toList();
    final content = _message.text;
    try {
      await context.read<ContactProvider>().save(draft, content);
      if (!mounted) return;
      _restore();
      _notice('Đã lưu cài đặt liên hệ.');
    } on AppFailure catch (error) {
      if (error.kind != FailureKind.conflict || !mounted) {
        if (mounted) _notice('Không thể lưu: ${error.message}');
        return;
      }
      await _resolveConflict(draft, content);
    } catch (error) {
      if (mounted) _notice('Không thể lưu: $error');
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  Future<void> _resolveConflict(
    List<Map<String, dynamic>> draft,
    String content,
  ) async {
    final choice = await showDialog<_ContactConflictChoice>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: const Text('Cài đặt đã thay đổi'),
        content: const Text(
          'Cài đặt liên hệ đã được thay đổi trên thiết bị khác. '
          'Bạn muốn dùng bản trên máy chủ hay giữ thay đổi hiện tại?',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialog),
            child: const Text('Hủy'),
          ),
          TextButton(
            onPressed: () =>
                Navigator.pop(dialog, _ContactConflictChoice.useServer),
            child: const Text('Dùng bản máy chủ'),
          ),
          FilledButton(
            onPressed: () =>
                Navigator.pop(dialog, _ContactConflictChoice.keepLocal),
            child: const Text('Giữ thay đổi của tôi'),
          ),
        ],
      ),
    );
    if (!mounted || choice == null) return;

    final provider = context.read<ContactProvider>();
    final user = context.read<SessionProvider>().currentUser;
    try {
      if (choice == _ContactConflictChoice.useServer) {
        if (user == null) {
          throw const AppFailure(
            FailureKind.unauthorized,
            'Vui lòng đăng nhập lại.',
          );
        }
        await provider.load(user);
        if (!mounted) return;
        if (provider.state != ContactLoadState.loaded) {
          throw provider.failure ??
              const AppFailure(
                FailureKind.server,
                'Không thể tải cài đặt từ máy chủ.',
              );
        }
        _restore();
        _notice('Đã tải cài đặt mới nhất từ máy chủ.');
        return;
      }

      await provider.save(
        draft,
        content,
        conflictResolution: ContactConflictResolution.keepLocal,
      );
      if (!mounted) return;
      _restore();
      _notice('Đã lưu thay đổi của bạn trên phiên bản mới nhất.');
    } on AppFailure catch (error) {
      if (mounted) _notice('Không thể xử lý xung đột: ${error.message}');
    } catch (error) {
      if (mounted) _notice('Không thể xử lý xung đột: $error');
    }
  }

  @override
  Widget build(BuildContext context) {
    final provider = context.watch<ContactProvider>();
    final sms = _contacts.where((item) => item.sms).length;
    final calls = _contacts.where((item) => item.call).length;
    return Scaffold(
      appBar: AppBar(title: const Text('Setting Contact')),
      body: provider.state == ContactLoadState.error
          ? Center(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Text(provider.failure?.message ?? 'Không thể tải liên hệ.'),
                  TextButton(onPressed: _load, child: const Text('Thử lại')),
                ],
              ),
            )
          : !_ready
          ? const Center(child: CircularProgressIndicator())
          : SafeArea(
              child: Column(
                children: [
                  Expanded(
                    child: ListView(
                      padding: const EdgeInsets.all(16),
                      children: [
                        Row(
                          children: [
                            Expanded(
                              child: Text(
                                'Danh sách số SOS',
                                style: Theme.of(context).textTheme.titleLarge,
                              ),
                            ),
                            Text('${_contacts.length} số'),
                          ],
                        ),
                        const SizedBox(height: 12),
                        TextField(
                          controller: _name,
                          maxLength: 150,
                          decoration: const InputDecoration(
                            labelText: 'Tên liên hệ',
                            border: OutlineInputBorder(),
                          ),
                        ),
                        TextField(
                          controller: _phone,
                          keyboardType: TextInputType.phone,
                          decoration: const InputDecoration(
                            labelText: 'Thêm số điện thoại',
                            border: OutlineInputBorder(),
                          ),
                        ),
                        const SizedBox(height: 8),
                        Wrap(
                          spacing: 8,
                          runSpacing: 8,
                          children: [
                            OutlinedButton.icon(
                              onPressed: () => _chooseDevice(),
                              icon: const Icon(Icons.contacts_outlined),
                              label: const Text('Mở danh bạ'),
                            ),
                            FilledButton.icon(
                              onPressed: () => _add(_name.text, _phone.text),
                              icon: const Icon(Icons.add),
                              label: const Text('+ Thêm số'),
                            ),
                            TextButton.icon(
                              onPressed: () => _chooseDevice(family: true),
                              icon: const Icon(Icons.family_restroom),
                              label: const Text('Gợi ý người thân từ danh bạ'),
                            ),
                          ],
                        ),
                        const SizedBox(height: 8),
                        Text('Đã chọn SMS: $sms số. Đã chọn Gọi: $calls số.'),
                        if (sms == 0 && calls == 0)
                          const Padding(
                            padding: EdgeInsets.only(top: 8),
                            child: Text(
                              'Chưa có liên hệ nhận SOS. Bạn vẫn có thể kích hoạt SOS.',
                            ),
                          ),
                        const SizedBox(height: 12),
                        for (final contact in _contacts)
                          Card(
                            margin: const EdgeInsets.only(bottom: 10),
                            child: Padding(
                              padding: const EdgeInsets.all(12),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Row(
                                    children: [
                                      const CircleAvatar(
                                        child: Icon(Icons.person_outline),
                                      ),
                                      const SizedBox(width: 10),
                                      Expanded(
                                        child: Column(
                                          crossAxisAlignment:
                                              CrossAxisAlignment.start,
                                          children: [
                                            Text(
                                              contact.name,
                                              style: const TextStyle(
                                                fontWeight: FontWeight.bold,
                                              ),
                                            ),
                                            Text(
                                              contact.phone ??
                                                  'Chưa có số điện thoại',
                                            ),
                                          ],
                                        ),
                                      ),
                                      IconButton(
                                        tooltip: 'Sửa liên hệ',
                                        icon: const Icon(Icons.edit_outlined),
                                        onPressed: () => _edit(contact),
                                      ),
                                      IconButton(
                                        tooltip: 'Xóa liên hệ',
                                        icon: const Icon(Icons.delete_outline),
                                        onPressed: () => setState(() {
                                          _contacts.remove(contact);
                                          _normalize();
                                        }),
                                      ),
                                    ],
                                  ),
                                  Text(
                                    'SMS: ${contact.sms ? 'Bật' : 'Tắt'}   Gọi: ${contact.call ? 'Bật' : 'Tắt'}',
                                  ),
                                  if (contact.call)
                                    Text('Thứ tự gọi: ${contact.priority}'),
                                  Wrap(
                                    spacing: 8,
                                    children: [
                                      FilterChip(
                                        label: const Text('SMS'),
                                        selected: contact.sms,
                                        onSelected: contact.phone == null
                                            ? null
                                            : (value) => setState(
                                                () => contact.sms = value,
                                              ),
                                      ),
                                      FilterChip(
                                        label: const Text('Gọi'),
                                        selected: contact.call,
                                        onSelected: contact.phone == null
                                            ? null
                                            : (value) => setState(() {
                                                contact.call = value;
                                                _normalize();
                                              }),
                                      ),
                                      TextButton(
                                        onPressed: contact.call
                                            ? () => _move(contact, -1)
                                            : null,
                                        child: const Text('Lên trên'),
                                      ),
                                      TextButton(
                                        onPressed: contact.call
                                            ? () => _move(contact, 1)
                                            : null,
                                        child: const Text('Xuống dưới'),
                                      ),
                                    ],
                                  ),
                                ],
                              ),
                            ),
                          ),
                        Text(
                          'Nội dung gửi SMS',
                          style: Theme.of(context).textTheme.titleLarge,
                        ),
                        const SizedBox(height: 8),
                        TextField(
                          controller: _message,
                          maxLines: 4,
                          maxLength: 2000,
                          decoration: const InputDecoration(
                            border: OutlineInputBorder(),
                            hintText: 'Nhập nội dung SOS gửi qua SMS',
                          ),
                        ),
                      ],
                    ),
                  ),
                  Padding(
                    padding: const EdgeInsets.all(16),
                    child: Row(
                      children: [
                        Expanded(
                          child: OutlinedButton(
                            onPressed: _saving ? null : _restore,
                            child: const Text('Hủy'),
                          ),
                        ),
                        const SizedBox(width: 12),
                        Expanded(
                          child: FilledButton(
                            onPressed: _saving ? null : _save,
                            child: Text(_saving ? 'Đang lưu…' : 'Lưu'),
                          ),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
    );
  }
}

enum _ContactConflictChoice { useServer, keepLocal }
