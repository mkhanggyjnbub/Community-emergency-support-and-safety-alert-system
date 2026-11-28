import 'package:material_ui/material_ui.dart';

import '../../../app/theme.dart';
import '../../components/app_page_chrome.dart';
import '../../components/main_bottom_navigation.dart';
import '../../components/main_page_header.dart';

class SosHistoryScreen extends StatelessWidget {
  const SosHistoryScreen({super.key});

  @override
  Widget build(BuildContext context) => Scaffold(
    backgroundColor: AppPalette.ground,
    appBar: const MainPageHeader(title: 'Timer', leading: BackButton()),
    body: const Padding(
      padding: EdgeInsets.fromLTRB(20, 18, 20, 24),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          AppPageIntro(
            icon: Icons.timer_rounded,
            title: 'Safety timer',
            subtitle:
                'Set a check-in time and let your trusted contacts know if you need help.',
          ),
          SizedBox(height: 18),
          Expanded(
            child: AppSurfacePanel(
              child: Center(
                child: Text(
                  'Timer screen placeholder',
                  textAlign: TextAlign.center,
                ),
              ),
            ),
          ),
        ],
      ),
    ),
    bottomNavigationBar: const MainBottomNavigation(selectedIndex: 1),
  );
}
