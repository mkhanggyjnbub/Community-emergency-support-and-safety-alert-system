import 'package:flutter/material.dart';

import 'notification_bell.dart';

class MainPageHeader extends StatelessWidget implements PreferredSizeWidget {
  const MainPageHeader({
    required this.title,
    this.leading,
    this.actions = const [],
    this.backgroundColor = const Color(0xFFF6F9F8),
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
      title: Text(title),
      leading: leading,
      backgroundColor: backgroundColor,
      surfaceTintColor: Colors.transparent,
      actions: [...actions, const NotificationBell()],
    );
  }
}
