import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../models/contact_model.dart';
import '../../../providers/contact_management_provider.dart';
import '../../../providers/session_provider.dart';
import '../../../services/device_contacts_service.dart';
import '../../components/notification_bell.dart';

class ContactScreen extends StatefulWidget {
  const ContactScreen({super.key});

  @override
  State<ContactScreen> createState() => _ContactScreenState();
}

class _ContactScreenState extends State<ContactScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    final user = context.read<SessionProvider>().currentUser;
    if (user != null) {
      await context.read<ContactManagementProvider>().load(user);
    }
  }

  void _notice(String message) {
    if (mounted) {
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(SnackBar(content: Text(message)));
    }
  }

  Future<void> _edit([ContactModel? contact]) async {
    final name = TextEditingController(text: contact?.contactName ?? '');
    final phone = TextEditingController(text: contact?.phoneNumber ?? '');
    final formKey = GlobalKey<FormState>();
    final values = await showDialog<(String, String)>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: Text(contact == null ? 'Thêm liên hệ' : 'Sửa liên hệ'),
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
                validator: (value) =>
                    value == null ||
                        DeviceContactsService.normalizePhone(value) == null
                    ? 'Số điện thoại không hợp lệ.'
                    : null,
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
            child: const Text('Lưu'),
          ),
        ],
      ),
    );
    name.dispose();
    phone.dispose();
    if (values == null || !mounted) return;
    try {
      final provider = context.read<ContactManagementProvider>();
      if (contact == null) {
        await provider.create(values.$1, values.$2);
      } else {
        await provider.update(contact.contactId, values.$1, values.$2);
      }
      _notice('Đã lưu liên hệ trên thiết bị.');
    } catch (error) {
      _notice('Không thể lưu liên hệ: $error');
    }
  }

  Future<void> _delete(ContactModel contact) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: const Text('Xóa liên hệ?'),
        content: Text('Xóa ${contact.contactName} khỏi danh sách liên hệ?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialog, false),
            child: const Text('Hủy'),
          ),
          TextButton(
            onPressed: () => Navigator.pop(dialog, true),
            child: const Text('Xóa'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    try {
      await context.read<ContactManagementProvider>().delete(contact.contactId);
      _notice('Đã xóa liên hệ trên thiết bị.');
    } catch (error) {
      _notice('Không thể xóa liên hệ: $error');
    }
  }

  Future<void> _importDeviceContact() async {
    final provider = context.read<ContactManagementProvider>();
    try {
      final choices = await DeviceContactsService().readContacts();
      if (!mounted) return;
      if (choices.isEmpty) {
        _notice('No usable phone numbers were found on this device.');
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
                const Padding(
                  padding: EdgeInsets.all(16),
                  child: Text('Choose one contact to add'),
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
      if (chosen == null || !mounted) return;
      if (provider.contacts.any((item) => item.phoneNumber == chosen.phone)) {
        _notice('This phone number is already in your contacts.');
        return;
      }
      await provider.create(chosen.name, chosen.phone);
      _notice('Contact added.');
    } on ContactsPermissionDenied {
      if (mounted) {
        _notice('Contacts permission denied. Enable it in device settings.');
      }
    } catch (failure) {
      if (mounted) {
        _notice('Could not add contact: $failure');
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final provider = context.watch<ContactManagementProvider>();
    return Scaffold(
      appBar: AppBar(
        title: const Text('Contacts'),
        actions: const [NotificationBell()],
      ),
      floatingActionButton: FloatingActionButton.extended(
        onPressed:
            provider.busy || provider.state != ContactManagementState.loaded
            ? null
            : () => _edit(),
        icon: const Icon(Icons.person_add_outlined),
        label: const Text('Thêm liên hệ'),
      ),
      body: switch (provider.state) {
        ContactManagementState.idle || ContactManagementState.loading =>
          const Center(child: CircularProgressIndicator()),
        ContactManagementState.error => Center(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(provider.failure?.message ?? 'Không thể tải liên hệ.'),
              TextButton(onPressed: _load, child: const Text('Thử lại')),
            ],
          ),
        ),
        ContactManagementState.loaded => RefreshIndicator(
          onRefresh: _load,
          child: ListView(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 96),
            children: [
              OutlinedButton.icon(
                onPressed: provider.busy ? null : _importDeviceContact,
                icon: const Icon(Icons.contacts_outlined),
                label: const Text('Choose from device contacts'),
              ),
              const SizedBox(height: 12),
              Text(
                '${provider.contacts.length} liên hệ',
                style: Theme.of(context).textTheme.titleLarge,
              ),
              const SizedBox(height: 12),
              if (provider.contacts.isEmpty)
                const Padding(
                  padding: EdgeInsets.all(24),
                  child: Text('Chưa có liên hệ nào.'),
                ),
              for (final contact in provider.contacts)
                Card(
                  child: ListTile(
                    leading: const CircleAvatar(
                      child: Icon(Icons.person_outline),
                    ),
                    title: Text(contact.contactName),
                    subtitle: Text(
                      [
                        contact.phoneNumber ?? 'Chưa có số điện thoại',
                        if (contact.email != null) contact.email!,
                        'SOS: ${contact.notifyOnSos ? 'Bật' : 'Tắt'}',
                        'Vị trí: ${contact.shareLocation ? 'Bật' : 'Tắt'}',
                      ].join(' · '),
                    ),
                    trailing: Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        IconButton(
                          tooltip: 'Sửa',
                          icon: const Icon(Icons.edit_outlined),
                          onPressed: provider.busy
                              ? null
                              : () => _edit(contact),
                        ),
                        IconButton(
                          tooltip: 'Xóa',
                          icon: const Icon(Icons.delete_outline),
                          onPressed: provider.busy
                              ? null
                              : () => _delete(contact),
                        ),
                      ],
                    ),
                  ),
                ),
            ],
          ),
        ),
      },
    );
  }
}
