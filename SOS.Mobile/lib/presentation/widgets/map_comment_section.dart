import '../../models/report_model.dart';
import '../components/sos_user_profile_popup.dart';
import '../../providers/session_provider.dart';
import '../screens/report/submit_report_screen.dart';

import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../models/comment_model.dart';
import '../../providers/comment_provider.dart';
import '../../providers/credibility_provider.dart';

class MapCommentSection extends StatefulWidget {
  const MapCommentSection({
    super.key,
    required this.targetType,
    required this.targetId,
  });

  final String targetType;
  final String targetId;

  @override
  State<MapCommentSection> createState() => _MapCommentSectionState();
}

class _MapCommentSectionState extends State<MapCommentSection> {
  final GlobalKey _sectionKey = GlobalKey();
  CommentProvider? _provider;
  bool _activated = false;

  CommentTarget get _target =>
      CommentTarget(widget.targetType, widget.targetId);

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _provider ??= context.read<CommentProvider>();
    if (_activated) return;
    _activated = true;
    // open() notifies listeners, so wait until the initial build is complete.
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted) return;
      unawaited(_provider!.open(_target));
    });
  }

  @override
  void didUpdateWidget(covariant MapCommentSection oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.targetType != widget.targetType ||
        oldWidget.targetId != widget.targetId) {
      final previousTarget = CommentTarget(
        oldWidget.targetType,
        oldWidget.targetId,
      );
      final nextTarget = _target;
      unawaited(() async {
        await _provider?.close(previousTarget);
        if (mounted && _target.key == nextTarget.key) {
          await _provider?.open(nextTarget);
        }
      }());
    }
  }

  @override
  void dispose() {
    unawaited(_provider?.close(_target));
    super.dispose();
  }

  Future<void> _collapse(CommentProvider provider) async {
    provider.collapse();
    await WidgetsBinding.instance.endOfFrame;
    final sectionContext = _sectionKey.currentContext;
    if (!mounted || sectionContext == null || !sectionContext.mounted) return;
    await Scrollable.ensureVisible(
      sectionContext,
      duration: const Duration(milliseconds: 220),
      curve: Curves.easeOut,
      alignment: 0,
    );
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Padding(
      key: _sectionKey,
      padding: const EdgeInsets.only(top: 16),
      child: DecoratedBox(
        decoration: BoxDecoration(
          border: Border(top: BorderSide(color: theme.dividerColor)),
        ),
        child: Padding(
          padding: const EdgeInsets.only(top: 12),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Expanded(
                    child: Consumer<CommentProvider>(
                      builder: (_, provider, _) {
                        final matches = provider.target?.key == _target.key;
                        return Text(
                          matches && provider.state != CommentLoadState.idle
                              ? 'Comments (${provider.totalCount})'
                              : 'Comments',
                          style: theme.textTheme.titleMedium?.copyWith(
                            fontWeight: FontWeight.w800,
                          ),
                        );
                      },
                    ),
                  ),
                  Consumer<CommentProvider>(
                    builder: (_, provider, _) => DropdownButton<String>(
                      value: provider.sort,
                      items: const [
                        DropdownMenuItem(
                          value: 'newest',
                          child: Text('Newest'),
                        ),
                        DropdownMenuItem(
                          value: 'oldest',
                          child: Text('Oldest'),
                        ),
                      ],
                      onChanged:
                          provider.target?.key != _target.key ||
                              provider.state == CommentLoadState.loading ||
                              provider.isLoadingMore ||
                              provider.isRefreshing ||
                              provider.isSubmitting
                          ? null
                          : (value) {
                              if (value != null) {
                                unawaited(provider.changeSort(value));
                              }
                            },
                    ),
                  ),
                ],
              ),
              Consumer<CommentProvider>(
                builder: (_, provider, _) => provider.isRefreshing
                    ? const LinearProgressIndicator(minHeight: 2)
                    : const SizedBox.shrink(),
              ),
              Consumer<CommentProvider>(
                builder: (context, provider, _) {
                  if (provider.target?.key != _target.key ||
                      provider.state == CommentLoadState.loading) {
                    return const Padding(
                      padding: EdgeInsets.symmetric(vertical: 18),
                      child: Center(
                        child: SizedBox.square(
                          dimension: 24,
                          child: CircularProgressIndicator(strokeWidth: 2.5),
                        ),
                      ),
                    );
                  }
                  if (provider.state == CommentLoadState.error) {
                    return _CommentError(
                      message: provider.errorMessage,
                      onRetry: provider.retry,
                    );
                  }
                  return Column(
                    children: [
                      if (provider.errorMessage != null)
                        Padding(
                          padding: const EdgeInsets.only(bottom: 8),
                          child: Text(
                            provider.errorMessage!,
                            textAlign: TextAlign.center,
                            style: TextStyle(color: theme.colorScheme.error),
                          ),
                        ),
                      if (provider.visibleComments.isEmpty)
                        const Padding(
                          padding: EdgeInsets.symmetric(vertical: 16),
                          child: Text('No comments yet.'),
                        )
                      else
                        ...provider.visibleComments.map(
                          (comment) => _CommentTile(comment: comment),
                        ),
                      if (provider.isLoadingMore)
                        const Padding(
                          padding: EdgeInsets.symmetric(vertical: 12),
                          child: Row(
                            mainAxisAlignment: MainAxisAlignment.center,
                            children: [
                              SizedBox.square(
                                dimension: 18,
                                child: CircularProgressIndicator(
                                  strokeWidth: 2,
                                ),
                              ),
                              SizedBox(width: 10),
                              Text('Loading more...'),
                            ],
                          ),
                        )
                      else if (provider.loadMoreErrorMessage != null)
                        Padding(
                          padding: const EdgeInsets.symmetric(vertical: 8),
                          child: Column(
                            children: [
                              Text(
                                provider.loadMoreErrorMessage!,
                                textAlign: TextAlign.center,
                                style: TextStyle(
                                  color: theme.colorScheme.error,
                                ),
                              ),
                              TextButton(
                                onPressed: () => unawaited(provider.loadMore()),
                                child: const Text('Retry'),
                              ),
                            ],
                          ),
                        )
                      else if (provider.canLoadMore)
                        SizedBox(
                          width: double.infinity,
                          child: TextButton(
                            onPressed: () => unawaited(provider.loadMore()),
                            child: const Text('View more'),
                          ),
                        )
                      else if (provider.canCollapse)
                        SizedBox(
                          width: double.infinity,
                          child: TextButton(
                            onPressed: () => unawaited(_collapse(provider)),
                            child: const Text('Show less'),
                          ),
                        ),
                    ],
                  );
                },
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _CommentTile extends StatelessWidget {
  const _CommentTile({required this.comment});

  final MapComment comment;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    void openAuthor() => SosUserProfilePopup.showMapCreator(
      context,
      targetType: 'comment',
      targetId: comment.id,
    );
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 8),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          InkWell(
            onTap: openAuthor,
            customBorder: const CircleBorder(),
            child: CircleAvatar(
              radius: 18,
              backgroundImage: comment.author.avatarUrl?.isNotEmpty == true
                  ? NetworkImage(comment.author.avatarUrl!)
                  : null,
              child: comment.author.avatarUrl?.isNotEmpty == true
                  ? null
                  : Text(
                      comment.author.fullName.isEmpty
                          ? 'U'
                          : comment.author.fullName[0].toUpperCase(),
                    ),
            ),
          ),
          const SizedBox(width: 10),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Expanded(
                      child: InkWell(
                        onTap: openAuthor,
                        child: Text(
                          comment.author.fullName,
                          style: const TextStyle(fontWeight: FontWeight.w700),
                        ),
                      ),
                    ),
                    Text(
                      _formatTime(comment.createdAt),
                      style: theme.textTheme.bodySmall,
                    ),
                    if (comment.canDelete)
                      IconButton(
                        tooltip: 'Delete comment',
                        visualDensity: VisualDensity.compact,
                        constraints: const BoxConstraints(
                          minWidth: 36,
                          minHeight: 36,
                        ),
                        onPressed: () =>
                            unawaited(_handleAction(context, 'delete')),
                        icon: const Icon(Icons.delete_outline, size: 20),
                      ),
                    if (comment.canReport)
                      IconButton(
                        tooltip: 'Report comment',
                        visualDensity: VisualDensity.compact,
                        constraints: const BoxConstraints(
                          minWidth: 36,
                          minHeight: 36,
                        ),
                        onPressed: () =>
                            unawaited(_handleAction(context, 'report')),
                        icon: const Icon(Icons.outlined_flag, size: 20),
                      ),
                  ],
                ),
                Text(
                  comment.content,
                  style: theme.textTheme.bodyMedium?.copyWith(height: 1.4),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }

  Future<void> _handleAction(BuildContext context, String action) async {
    final provider = context.read<CommentProvider>();
    if (action == 'delete') {
      final confirmed = await showDialog<bool>(
        context: context,
        builder: (dialogContext) => AlertDialog(
          title: const Text('Delete comment?'),
          content: const Text('This comment will no longer be visible.'),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(dialogContext, false),
              child: const Text('Cancel'),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(dialogContext, true),
              child: const Text('Delete'),
            ),
          ],
        ),
      );
      if (confirmed == true) await provider.delete(comment);
      return;
    }
    if (!comment.canReport ||
        comment.author.userId ==
            context.read<SessionProvider>().currentUser?.id) {
      return;
    }
    await openUserReport(
      context,
      ReportTarget(type: 'comment', id: comment.id, name: comment.content),
    );
  }

  static String _formatTime(DateTime value) {
    final local = value.toLocal();
    String two(int number) => number.toString().padLeft(2, '0');
    return '${two(local.day)}/${two(local.month)} ${two(local.hour)}:${two(local.minute)}';
  }
}

class MapCommentComposer extends StatefulWidget {
  const MapCommentComposer({super.key});

  @override
  State<MapCommentComposer> createState() => _MapCommentComposerState();
}

class _MapCommentComposerState extends State<MapCommentComposer> {
  final TextEditingController _controller = TextEditingController();

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final credibility = context.watch<CredibilityProvider?>();
    return Consumer<CommentProvider>(
      builder: (context, provider, _) {
        final access = credibility?.accessFor('COMMENT_CREATE');
        final restricted = access?.isAllowed != true;
        final hasQuota =
            (access?.maxUsage ?? 0) > 0 &&
            (access?.windowMinutes ?? 0) > 0 &&
            access?.remainingUsage != null;
        void showRestriction() {
          final score = credibility?.accessStatus?.score;
          final required = access?.requiredScore ?? 20;
          ScaffoldMessenger.of(context).showSnackBar(
            SnackBar(
              content: Text(
                access == null
                    ? credibility?.accessErrorMessage ??
                          'Unable to verify comment access. Check your connection and try again.'
                    : 'Creating comments requires at least $required credibility points.'
                          '${score == null ? '' : ' Current score: $score.'}',
              ),
            ),
          );
        }

        return Padding(
          padding: const EdgeInsets.only(top: 10),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              TextField(
                controller: _controller,
                readOnly: restricted,
                onTap: restricted ? showRestriction : null,
                maxLength: 1000,
                minLines: 1,
                maxLines: 4,
                onChanged: (_) => setState(() {}),
                decoration: InputDecoration(
                  hintText: 'Write a comment...',
                  border: const OutlineInputBorder(),
                  suffixIcon: IconButton(
                    tooltip: restricted
                        ? 'Comments are locked by your credibility score'
                        : provider.isCommentCooldownActive
                        ? 'Please wait ${provider.commentCooldownSeconds} seconds'
                        : 'Post comment',
                    onPressed: restricted
                        ? showRestriction
                        : provider.isSubmitting ||
                              provider.isRefreshing ||
                              provider.isCommentCooldownActive ||
                              _controller.text.trim().isEmpty
                        ? null
                        : () async {
                            final sent = await provider.create(
                              _controller.text,
                            );
                            if (sent && context.mounted) {
                              _controller.clear();
                              await credibility?.fetchAccessStatus();
                              FocusScope.of(context).unfocus();
                              setState(() {});
                              ScaffoldMessenger.of(context).showSnackBar(
                                SnackBar(
                                  content: Text(
                                    provider.errorMessage ?? 'Comment posted.',
                                  ),
                                ),
                              );
                            }
                          },
                    icon: provider.isSubmitting
                        ? const SizedBox.square(
                            dimension: 18,
                            child: CircularProgressIndicator(strokeWidth: 2),
                          )
                        : provider.isCommentCooldownActive
                        ? Text(
                            'Wait ${provider.commentCooldownSeconds}s',
                            style: Theme.of(context).textTheme.labelSmall,
                          )
                        : const Icon(Icons.send_outlined),
                  ),
                ),
              ),
              if (hasQuota && access?.isAllowed == true)
                Padding(
                  padding: const EdgeInsets.only(top: 6),
                  child: Text(
                    '${access?.remainingUsage ?? 0} of ${access!.maxUsage} comments remain in the current quota window.',
                    style: Theme.of(context).textTheme.bodySmall,
                  ),
                ),
              if (provider.errorMessage != null)
                Padding(
                  padding: const EdgeInsets.only(top: 4),
                  child: Text(
                    provider.errorMessage!,
                    style: TextStyle(
                      color: Theme.of(context).colorScheme.error,
                    ),
                  ),
                ),
            ],
          ),
        );
      },
    );
  }
}

class _CommentError extends StatelessWidget {
  const _CommentError({required this.message, required this.onRetry});

  final String? message;
  final Future<void> Function() onRetry;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 12),
    child: Column(
      children: [
        Text(
          message ?? 'Unable to load comments.',
          textAlign: TextAlign.center,
        ),
        TextButton(
          onPressed: () => unawaited(onRetry()),
          child: const Text('Retry'),
        ),
      ],
    ),
  );
}
