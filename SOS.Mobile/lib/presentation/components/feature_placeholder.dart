import 'package:material_ui/material_ui.dart';
import 'notification_bell.dart';

class FeaturePlaceholder extends StatelessWidget {
  const FeaturePlaceholder({required this.title, super.key});

  final String title;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: Text(title), actions: const [NotificationBell()]),
      body: Center(child: Text('$title screen placeholder')),
    );
  }
}
