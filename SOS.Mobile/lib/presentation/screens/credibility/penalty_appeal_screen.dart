import 'package:material_ui/material_ui.dart';

import '../../../data/repositories/credibility_repository.dart';
import '../../../models/app_failure.dart';
import '../../../models/penalty_appeal_model.dart';

class PenaltyAppealScreen extends StatefulWidget {
  const PenaltyAppealScreen({
    super.key,
    required this.repository,
    this.initialId,
  });

  final PenaltyAppealRepository repository;
  final String? initialId;

  @override
  State<PenaltyAppealScreen> createState() => _PenaltyAppealScreenState();
}

class _PenaltyAppealScreenState extends State<PenaltyAppealScreen> {
  int _page = 1;
  late Future<PenaltyAppealPageModel> _results;

  @override
  void initState() {
    super.initState();
    _results = widget.repository.getPenaltyAppeals(_page);
    final id = widget.initialId;
    if (id != null) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) _open(id);
      });
    }
  }

  void _load(int page) {
    setState(() {
      _page = page;
      _results = widget.repository.getPenaltyAppeals(page);
    });
  }

  Future<void> _open(String id) async {
    await Navigator.push<void>(
      context,
      MaterialPageRoute(
        builder: (_) =>
            _PenaltyAppealDetail(repository: widget.repository, id: id),
      ),
    );
    if (mounted) _load(_page);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Penalty Appeals')),
    body: FutureBuilder<PenaltyAppealPageModel>(
      future: _results,
      builder: (context, snapshot) {
        if (snapshot.connectionState == ConnectionState.waiting) {
          return const Center(child: CircularProgressIndicator());
        }
        if (snapshot.hasError) {
          return _AppealError(error: snapshot.error, retry: () => _load(_page));
        }
        final page = snapshot.requireData;
        if (page.items.isEmpty) {
          return const Center(child: Text('No penalty decisions to display.'));
        }
        return ListView(
          padding: const EdgeInsets.all(16),
          children: [
            for (final item in page.items)
              Card(
                child: ListTile(
                  title: Text(item.violation),
                  subtitle: Text(item.status),
                  trailing: const Icon(Icons.chevron_right),
                  onTap: () => _open(item.id),
                ),
              ),
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                TextButton(
                  onPressed: _page > 1 ? () => _load(_page - 1) : null,
                  child: const Text('Previous'),
                ),
                TextButton(
                  onPressed: _page * page.pageSize < page.total
                      ? () => _load(_page + 1)
                      : null,
                  child: const Text('Next'),
                ),
              ],
            ),
          ],
        );
      },
    ),
  );
}

class _PenaltyAppealDetail extends StatefulWidget {
  const _PenaltyAppealDetail({required this.repository, required this.id});

  final PenaltyAppealRepository repository;
  final String id;

  @override
  State<_PenaltyAppealDetail> createState() => _PenaltyAppealDetailState();
}

class _PenaltyAppealDetailState extends State<_PenaltyAppealDetail> {
  final _form = GlobalKey<FormState>();
  final _reason = TextEditingController();
  late Future<PenaltyAppealModel> _item;
  bool _sending = false;
  String? _feedback;

  @override
  void initState() {
    super.initState();
    _item = widget.repository.getPenaltyAppeal(widget.id);
  }

  @override
  void dispose() {
    _reason.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (_sending || !_form.currentState!.validate()) return;
    setState(() {
      _sending = true;
      _feedback = null;
    });
    try {
      final item = await widget.repository.submitPenaltyAppeal(
        widget.id,
        _reason.text.trim(),
      );
      if (!mounted) return;
      setState(() => _item = Future.value(item));
    } catch (error) {
      if (mounted) setState(() => _feedback = _message(error));
    } finally {
      if (mounted) setState(() => _sending = false);
    }
  }

  String _date(PenaltyAppealModel item, String key) {
    final date = item.date(key);
    if (date == null) return '—';
    final locale = MaterialLocalizations.of(context);
    return '${locale.formatMediumDate(date)} ${locale.formatTimeOfDay(TimeOfDay.fromDateTime(date))}';
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Penalty decision')),
    body: FutureBuilder<PenaltyAppealModel>(
      future: _item,
      builder: (context, snapshot) {
        if (snapshot.connectionState == ConnectionState.waiting) {
          return const Center(child: CircularProgressIndicator());
        }
        if (snapshot.hasError) {
          return _AppealError(
            error: snapshot.error,
            retry: () => setState(
              () => _item = widget.repository.getPenaltyAppeal(widget.id),
            ),
          );
        }
        final item = snapshot.requireData;
        final isAccount = item.text('scope') == 'account';
        final deadline = item.date('appealDeadline');
        final issued = _date(item, 'issuedAt');
        return ListView(
          padding: const EdgeInsets.all(16),
          children: [
            Text(
              item.violation,
              style: Theme.of(context).textTheme.headlineSmall,
            ),
            Text(item.text('description')),
            const SizedBox(height: 12),
            Text('Severity: ${item.text('severity')}'),
            Text('Credibility points deducted: ${item.text('deductedPoints')}'),
            Text(
              'Support Points deducted: ${item.text('deductedSupportPoints')}',
            ),
            Text('Penalty scope: ${item.text('scope')}'),
            if (isAccount)
              Text(
                'Duration: ${item.data['permanent'] == true ? 'Permanent' : "${item.text('durationMinutes')} minutes"}',
              ),
            Text('Issued: $issued'),
            Text('Appeal deadline: ${_date(item, 'appealDeadline')}'),
            if (item.canAppeal && deadline != null)
              Text(
                'Time remaining: ${deadline.difference(DateTime.now()).inHours.clamp(0, 168)} hours',
              ),
            if (isAccount && item.status != 'accepted') ...[
              Text('Suspension start: ${_date(item, 'suspendedFrom')}'),
              if (item.data['permanent'] != true)
                Text('Suspension end: ${_date(item, 'suspendedUntil')}'),
              if (item.status == 'pending')
                const Text(
                  'The suspension takes effect on its start date if the appeal is still pending.',
                ),
            ],
            if (item.date('supporterSuspendedUntil') != null &&
                item.status != 'accepted')
              Text(
                'Supporter privileges suspended until: ${_date(item, 'supporterSuspendedUntil')}',
              ),
            Text('Appeal status: ${item.status}'),
            if (item.text('appealReason').isNotEmpty)
              Text('Appeal reason: ${item.text('appealReason')}'),
            if (item.text('reviewNote').isNotEmpty)
              Text('Review note: ${item.text('reviewNote')}'),
            if (_feedback != null) Text(_feedback!),
            if (item.canAppeal) ...[
              const SizedBox(height: 16),
              Form(
                key: _form,
                child: TextFormField(
                  controller: _reason,
                  enabled: !_sending,
                  decoration: const InputDecoration(labelText: 'Appeal reason'),
                  minLines: 3,
                  maxLines: 6,
                  maxLength: 2000,
                  validator: (text) => (text?.trim().length ?? 0) < 5
                      ? 'Enter at least 5 characters.'
                      : null,
                ),
              ),
              FilledButton(
                onPressed: _sending ? null : _submit,
                child: Text(_sending ? 'Submitting…' : 'Submit appeal'),
              ),
            ],
          ],
        );
      },
    ),
  );
}

String _message(Object? error) =>
    error is AppFailure ? error.message : 'Unable to load the appeal.';

class _AppealError extends StatelessWidget {
  const _AppealError({required this.error, required this.retry});

  final Object? error;
  final VoidCallback retry;

  @override
  Widget build(BuildContext context) => Center(
    child: Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        Text(_message(error)),
        TextButton(onPressed: retry, child: const Text('Retry')),
      ],
    ),
  );
}
