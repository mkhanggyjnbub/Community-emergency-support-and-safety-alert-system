import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../providers/contact_provider.dart';
import '../../../providers/session_provider.dart';

class ContactScreen extends StatefulWidget {
  const ContactScreen({super.key});

  @override
  State<ContactScreen> createState() => _ContactScreenState();
}

class _ContactScreenState extends State<ContactScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) _load();
    });
  }

  Future<void> _load() async {
    final user = context.read<SessionProvider>().currentUser;
    if (user != null) {
      await context.read<ContactProvider>().load(user);
    }
  }

  @override
  Widget build(BuildContext context) {
    final provider = context.watch<ContactProvider>();
    return Scaffold(
      appBar: AppBar(title: const Text('Contacts')),
      body: switch (provider.state) {
        ContactLoadState.idle || ContactLoadState.loading => const Center(
          child: CircularProgressIndicator(),
        ),
        ContactLoadState.error => Center(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(provider.failure?.message ?? 'Failed to load contacts.'),
              const SizedBox(height: 12),
              FilledButton(onPressed: _load, child: const Text('Try again')),
            ],
          ),
        ),
        ContactLoadState.loaded when provider.contacts.isEmpty => const Center(
          child: Text('No contacts have been added yet.'),
        ),
        ContactLoadState.loaded => RefreshIndicator(
          onRefresh: _load,
          child: ListView.separated(
            padding: const EdgeInsets.all(16),
            itemCount: provider.contacts.length,
            separatorBuilder: (_, _) => const SizedBox(height: 8),
            itemBuilder: (context, index) {
              final contact = provider.contacts[index];
              final details = [
                if (contact.phoneNumber?.isNotEmpty == true)
                  contact.phoneNumber!,
                if (contact.email?.isNotEmpty == true) contact.email!,
              ];
              return Card(
                child: ListTile(
                  title: Text(contact.contactName),
                  subtitle: Text(
                    details.isEmpty
                        ? 'No phone number or email saved.'
                        : details.join(' • '),
                  ),
                  trailing: contact.notifyOnSos
                      ? const Chip(label: Text('SOS recipient'))
                      : null,
                ),
              );
            },
          ),
        ),
      },
    );
  }
}
