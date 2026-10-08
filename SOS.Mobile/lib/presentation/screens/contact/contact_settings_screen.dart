import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../models/app_failure.dart';
import '../../../providers/contact_provider.dart';
import '../../../providers/session_provider.dart';
import '../../../services/device_contacts_service.dart';
import '../../components/notification_bell.dart';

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
    this.shareLocation,
    this.priority,
  );
  final String? id;
  String name;
  String? phone;
  bool sms;
  bool call;
  bool shareLocation;
  int priority;
  _DraftContact copy() =>
      _DraftContact(id, name, phone, sms, call, shareLocation, priority);
  Map<String, dynamic> toJson() => {
    'contactId': id,
    'contactName': name,
    'phoneNumber': phone,
    'smsEnabled': sms,
    'callEnabled': call,
    'shareLocation': shareLocation,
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
              item.shareLocation,
              item.priorityOrder,
            ),
          )
          .toList();
      _message.text = saved.smsContent;
      _ready = true;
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
      _notice('Số di động Việt Nam phải có 10 chữ số và đầu số hợp lệ.');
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
    _changeDraft((draft) {
      draft.add(
        _DraftContact(null, name.trim(), normalized, true, false, false, 0),
      );
    }, normalize: true);
  }

  Future<void> _edit(_DraftContact contact) async {
    var name = contact.name;
    var phone = contact.phone ?? '';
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
                initialValue: name,
                onChanged: (value) => name = value,
                maxLength: 150,
                decoration: const InputDecoration(labelText: 'Tên liên hệ'),
                validator: (value) => value == null || value.trim().isEmpty
                    ? 'Hãy nhập tên liên hệ.'
                    : null,
              ),
              TextFormField(
                initialValue: phone,
                onChanged: (value) => phone = value,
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
                  name.trim(),
                  DeviceContactsService.normalizePhone(phone)!,
                ));
              }
            },
            child: const Text('Áp dụng'),
          ),
        ],
      ),
    );
    if (values == null || !mounted) return;
    await _changeDraft((draft) {
      final item = draft[_contacts.indexOf(contact)];
      item.name = values.$1;
      item.phone = values.$2;
    });
  }

  Future<void> _chooseDevice() async {
    try {
      final choices = await _device.readContacts();
      if (!mounted) return;
      if (choices.isEmpty) {
        _notice('Danh bạ không có số điện thoại.');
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
                    'Chọn từ danh bạ',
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

  Future<void> _remove(_DraftContact contact) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: const Text('Xóa liên hệ?'),
        content: Text('Xóa ${contact.name} khỏi danh sách liên hệ?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialog, false),
            child: const Text('Hủy'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(dialog, true),
            child: const Text('Xóa'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    await _changeDraft((draft) {
      draft.removeAt(_contacts.indexOf(contact));
    }, normalize: true);
  }

  Future<void> _autoAddFamily() async {
    if (_saving) return;
    setState(() => _saving = true);
    try {
      final added = await context
          .read<ContactProvider>()
          .autoAddSuggestedContacts(
            _contacts.map((item) => item.toJson()).toList(),
            _message.text,
          );
      if (!mounted) return;
      if (added > 0) _restore();
      _notice(
        added == 0
            ? 'Không có người thân hợp lệ mới để thêm.'
            : 'Đã lưu $added người thân trên thiết bị.',
      );
    } on ContactsPermissionDenied {
      if (mounted) _notice('Cần cấp quyền đọc danh bạ để thêm người thân.');
    } catch (error) {
      if (mounted) _notice('Không thể tự động thêm người thân: $error');
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  void _move(_DraftContact contact, int direction) {
    final index = _contacts.indexOf(contact);
    final target = index + direction;
    if (target < 0 || target >= _contacts.length) return;
    _changeDraft((draft) {
      final moved = draft[index];
      draft[index] = draft[target];
      draft[target] = moved;
    }, normalize: true);
  }

  Future<void> _changeDraft(
    void Function(List<_DraftContact>) change, {
    bool normalize = false,
  }) async {
    if (_saving) return;
    final draft = _contacts.map((item) => item.copy()).toList();
    change(draft);
    if (normalize) {
      for (var index = 0; index < draft.length; index++) {
        draft[index].priority = index + 1;
      }
    }
    await _save(draft);
  }

  Future<void> _save([List<_DraftContact>? draft]) async {
    if (_saving) return;
    setState(() => _saving = true);
    final payload = (draft ?? _contacts).map((item) => item.toJson()).toList();
    final content = _message.text;
    try {
      await context.read<ContactProvider>().save(payload, content);
      if (!mounted) return;
      _restore();
      _name.clear();
      _phone.clear();
      _notice('Đã lưu liên hệ và cài đặt trên thiết bị.');
    } on AppFailure catch (error) {
      if (error.kind != FailureKind.conflict || !mounted) {
        if (mounted) _notice('Không thể lưu: ${error.message}');
        return;
      }
      await _resolveConflict(payload, content);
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
          'Danh sách liên hệ trên thiết bị đã thay đổi. '
          'Bạn muốn tải bản đã lưu mới nhất hay giữ thay đổi hiện tại?',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialog),
            child: const Text('Hủy'),
          ),
          TextButton(
            onPressed: () =>
                Navigator.pop(dialog, _ContactConflictChoice.useSaved),
            child: const Text('Tải bản đã lưu'),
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
      if (choice == _ContactConflictChoice.useSaved) {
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
                'Không thể tải cài đặt trên thiết bị.',
              );
        }
        _restore();
        _notice('Đã tải cài đặt mới nhất trên thiết bị.');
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
      appBar: AppBar(
        title: const Text('Setting Contact'),
        actions: const [NotificationBell()],
      ),
      body: AbsorbPointer(
        absorbing: _saving,
        child: provider.state == ContactLoadState.error
            ? Center(
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Text(provider.failure?.message ?? 'Không thể tải liên hệ.'),
                    TextButton(onPressed: _load, child: const Text('Thử lại')),
                  ],
                ),
              )
            : !_ready || provider.state != ContactLoadState.loaded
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
                          const Text(
                            'Thêm, sửa, xóa liên hệ và chọn SMS, gọi, chia sẻ vị trí tại đây. '
                            'Dữ liệu được lưu trên thiết bị và dùng được khi ngoại tuyến.',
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
                                onPressed: _saving ? null : _autoAddFamily,
                                icon: const Icon(Icons.family_restroom),
                                label: const Text(
                                  'Gợi ý người thân từ danh bạ',
                                ),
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
                                          icon: const Icon(
                                            Icons.delete_outline,
                                          ),
                                          onPressed: () => _remove(contact),
                                        ),
                                      ],
                                    ),
                                    Text(
                                      'SMS: ${contact.sms ? 'Bật' : 'Tắt'}   Gọi: ${contact.call ? 'Bật' : 'Tắt'}',
                                    ),
                                    Text(
                                      'Báo SOS: ${contact.sms || contact.call ? 'Bật' : 'Tắt'}   Vị trí: ${contact.shareLocation ? 'Bật' : 'Tắt'}',
                                    ),
                                    Text('Thứ tự ưu tiên: ${contact.priority}'),
                                    Wrap(
                                      spacing: 8,
                                      children: [
                                        FilterChip(
                                          label: const Text('SMS'),
                                          selected: contact.sms,
                                          onSelected: contact.phone == null
                                              ? null
                                              : (value) =>
                                                    _changeDraft((draft) {
                                                      draft[_contacts.indexOf(
                                                                contact,
                                                              )]
                                                              .sms =
                                                          value;
                                                    }),
                                        ),
                                        FilterChip(
                                          label: const Text('Gọi'),
                                          selected: contact.call,
                                          onSelected: contact.phone == null
                                              ? null
                                              : (value) =>
                                                    _changeDraft((draft) {
                                                      draft[_contacts.indexOf(
                                                                contact,
                                                              )]
                                                              .call =
                                                          value;
                                                    }),
                                        ),
                                        FilterChip(
                                          label: const Text('Chia sẻ vị trí'),
                                          selected: contact.shareLocation,
                                          onSelected: (value) => _changeDraft((
                                            draft,
                                          ) {
                                            draft[_contacts.indexOf(contact)]
                                                    .shareLocation =
                                                value;
                                          }),
                                        ),
                                        TextButton(
                                          onPressed: _contacts.first == contact
                                              ? null
                                              : () => _move(contact, -1),
                                          child: const Text('Lên trên'),
                                        ),
                                        TextButton(
                                          onPressed: _contacts.last == contact
                                              ? null
                                              : () => _move(contact, 1),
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
      ),
    );
  }
}

enum _ContactConflictChoice { useSaved, keepLocal }
