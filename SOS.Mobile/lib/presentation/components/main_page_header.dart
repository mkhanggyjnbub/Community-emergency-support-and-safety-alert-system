import 'package:material_ui/material_ui.dart';

import '../../app/theme.dart';
import 'notification_bell.dart';

class MainPageHeader extends StatelessWidget implements PreferredSizeWidget {
  const MainPageHeader({
    required this.title,
    this.leading,
    this.actions = const [],
    this.backgroundColor = AppPalette.ground,
    super.key,
  });

  final String title;
  final Widget? leading;
  final List<Widget> actions;
  final Color backgroundColor;

  @override
  Size get preferredSize => const Size.fromHeight(kToolbarHeight);

  @override
  Widget build(BuildContext context) {
    return AppBar(
      key: const ValueKey('main-page-header'),
      titleSpacing: leading == null ? 20 : 0,
      title: Text(
        title,
        maxLines: 1,
        overflow: TextOverflow.ellipsis,
        style: const TextStyle(
          color: Colors.white,
          fontSize: 20,
          fontWeight: FontWeight.w800,
        ),
      ),
      leading: leading,
      backgroundColor: backgroundColor,
      foregroundColor: Colors.white,
      flexibleSpace: backgroundColor == AppPalette.ground
          ? const DecoratedBox(
              decoration: BoxDecoration(
                gradient: LinearGradient(
                  begin: Alignment.centerLeft,
                  end: Alignment.centerRight,
                  colors: [AppPalette.headerStart, AppPalette.headerEnd],
                ),
              ),
            )
          : null,
      surfaceTintColor: Colors.transparent,
      scrolledUnderElevation: 0,
      actions: [...actions, const NotificationBell(), const SizedBox(width: 6)],
    );
  }
}
