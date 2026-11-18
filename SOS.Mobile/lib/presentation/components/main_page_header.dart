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
      title: Text(title, maxLines: 1, overflow: TextOverflow.ellipsis),
      leading: leading,
      backgroundColor: backgroundColor,
      surfaceTintColor: Colors.transparent,
      scrolledUnderElevation: 0,
      actions: [...actions, const NotificationBell()],
    );
  }
}
