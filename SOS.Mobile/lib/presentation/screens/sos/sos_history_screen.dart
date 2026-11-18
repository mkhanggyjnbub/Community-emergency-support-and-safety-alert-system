import 'package:material_ui/material_ui.dart';

import '../../components/main_bottom_navigation.dart';
import '../../components/main_page_header.dart';

class SosHistoryScreen extends StatelessWidget {
  const SosHistoryScreen({super.key});

  @override
  Widget build(BuildContext context) => const Scaffold(
    appBar: MainPageHeader(title: 'Timer', leading: BackButton()),
    body: Center(child: Text('Timer screen placeholder')),
    bottomNavigationBar: MainBottomNavigation(selectedIndex: 1),
  );
}
