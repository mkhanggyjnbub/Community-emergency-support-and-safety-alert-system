import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';
import '../../../models/evidence_access.dart';
import '../../../providers/evidence_access_provider.dart';

class EvidenceAccessScreen extends StatefulWidget {
  const EvidenceAccessScreen({super.key});
  @override
  State<EvidenceAccessScreen> createState() => _EvidenceAccessScreenState();
}

class _EvidenceAccessScreenState extends State<EvidenceAccessScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<EvidenceAccessProvider>().load();
    });
  }

  String _date(DateTime value) {
    final d = value.toLocal();
    return '${d.day.toString().padLeft(2, '0')}/${d.month.toString().padLeft(2, '0')}/${d.year} ${d.hour.toString().padLeft(2, '0')}:${d.minute.toString().padLeft(2, '0')}';
  }

  Future<void> _approve(EvidenceAccessRequestModel request) async {
    final provider = context.read<EvidenceAccessProvider>();
    if (!await provider.sendOtp(request.id) || !mounted) {
      _error(provider);
      return;
    }
    final controller = TextEditingController();
    final otp = await showDialog<String>(
      context: context,
      barrierDismissible: false,
      builder: (dialog) => AlertDialog(
        title: const Text('Verify approval'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'A 6-digit code was sent to your verified email. It expires in 5 minutes.',
            ),
            const SizedBox(height: 12),
            TextField(
              controller: controller,
              autofocus: true,
              keyboardType: TextInputType.number,
              maxLength: 6,
              obscureText: true,
              decoration: const InputDecoration(labelText: 'Approval OTP'),
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialog),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(dialog, controller.text.trim()),
            child: const Text('Approve'),
          ),
        ],
      ),
    );
    controller.dispose();
    if (otp == null || !RegExp(r'^\d{6}$').hasMatch(otp) || !mounted) return;
    if (!await provider.approve(request.id, otp) && mounted) _error(provider);
  }

  void _error(EvidenceAccessProvider provider) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(content: Text(provider.error ?? 'Request failed.')),
    );
  }

  @override
  Widget build(BuildContext context) => DefaultTabController(
    length: 2,
    child: Scaffold(
      appBar: AppBar(
        title: const Text('Evidence access'),
        bottom: const TabBar(
          tabs: [
            Tab(text: 'Requests'),
            Tab(text: 'Active grants'),
          ],
        ),
      ),
      body: Consumer<EvidenceAccessProvider>(
        builder: (context, provider, _) {
          if (provider.busy &&
              provider.requests.isEmpty &&
              provider.grants.isEmpty) {
            return const Center(child: CircularProgressIndicator());
          }
          return RefreshIndicator(
            onRefresh: provider.load,
            child: TabBarView(
              children: [_requests(provider), _grants(provider)],
            ),
          );
        },
      ),
    ),
  );

  Widget _requests(EvidenceAccessProvider provider) {
    if (provider.requests.isEmpty) {
      return ListView(
        children: const [
          Padding(
            padding: EdgeInsets.all(32),
            child: Center(child: Text('No Evidence access requests.')),
          ),
        ],
      );
    }
    return ListView.builder(
      padding: const EdgeInsets.all(16),
      itemCount: provider.requests.length,
      itemBuilder: (context, index) {
        final request = provider.requests[index];
        return Card(
          child: Padding(
            padding: const EdgeInsets.all(16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Expanded(
                      child: Text(
                        request.adminName,
                        style: Theme.of(context).textTheme.titleMedium,
                      ),
                    ),
                    Chip(label: Text(request.status.toUpperCase())),
                  ],
                ),
                Text(request.reason),
                const SizedBox(height: 8),
                Text(
                  '${request.evidenceIds.length} Evidence · ${request.permissions.join(' + ')}',
                ),
                Text(
                  'Request expires: ${_date(request.expiresAt)}',
                  style: Theme.of(context).textTheme.bodySmall,
                ),
                if (request.status == 'pending')
                  Row(
                    mainAxisAlignment: MainAxisAlignment.end,
                    children: [
                      TextButton(
                        onPressed: provider.busy
                            ? null
                            : () async {
                                if (!await provider.reject(request.id)) {
                                  _error(provider);
                                }
                              },
                        child: const Text('Reject'),
                      ),
                      FilledButton(
                        onPressed: provider.busy
                            ? null
                            : () => _approve(request),
                        child: const Text('Approve'),
                      ),
                    ],
                  ),
              ],
            ),
          ),
        );
      },
    );
  }

  Widget _grants(EvidenceAccessProvider provider) {
    if (provider.grants.isEmpty) {
      return ListView(
        children: const [
          Padding(
            padding: EdgeInsets.all(32),
            child: Center(child: Text('No granted Evidence access.')),
          ),
        ],
      );
    }
    return ListView.builder(
      padding: const EdgeInsets.all(16),
      itemCount: provider.grants.length,
      itemBuilder: (context, index) {
        final grant = provider.grants[index];
        return Card(
          child: ListTile(
            title: Text(grant.adminName),
            subtitle: Text(
              '${grant.permissions.join(' + ')} · ${grant.evidenceIds.length} Evidence\nExpires: ${_date(grant.expiresAt)}',
            ),
            isThreeLine: true,
            trailing: grant.status == 'active'
                ? TextButton(
                    onPressed: provider.busy
                        ? null
                        : () async {
                            if (!await provider.revoke(grant.id)) {
                              _error(provider);
                            }
                          },
                    child: const Text('Revoke'),
                  )
                : Chip(label: Text(grant.status)),
          ),
        );
      },
    );
  }
}
