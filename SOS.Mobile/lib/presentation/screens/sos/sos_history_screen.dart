import 'package:flutter/material.dart';

import '../../components/main_bottom_navigation.dart';
import '../../components/main_page_header.dart';

class SosHistoryScreen extends StatelessWidget {
  const SosHistoryScreen({super.key});

  @override
  Widget build(BuildContext context) => const Scaffold(
    appBar: MainPageHeader(title: 'Schedule', leading: BackButton()),
    body: Center(child: Text('Schedule screen placeholder')),
    bottomNavigationBar: MainBottomNavigation(selectedIndex: 1),
  );
}
