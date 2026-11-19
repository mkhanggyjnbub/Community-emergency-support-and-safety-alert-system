import 'package:flutter/material.dart';

import '../../app/theme.dart';
import 'app_page_chrome.dart';
import 'notification_bell.dart';

class FeaturePlaceholder extends StatelessWidget {
  const FeaturePlaceholder({required this.title, super.key});

  final String title;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppPalette.ground,
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: Text(title),
        actions: const [NotificationBell()],
      ),
      body: Padding(
        padding: const EdgeInsets.fromLTRB(20, 18, 20, 24),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            AppPageIntro(
              icon: Icons.construction_rounded,
              title: title,
              subtitle: 'This community safety feature is being prepared.',
            ),
            const SizedBox(height: 18),
            Expanded(
              child: AppSurfacePanel(
                child: Center(child: Text('$title screen placeholder')),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
