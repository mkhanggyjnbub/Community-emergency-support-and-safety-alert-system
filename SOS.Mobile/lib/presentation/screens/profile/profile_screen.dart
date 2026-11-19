import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../models/user_model.dart';
import 'package:provider/provider.dart';
import '../../../providers/session_provider.dart';
import '../../../providers/profile_provider.dart';
import '../../components/display_skeleton.dart';
import '../../components/main_bottom_navigation.dart';

class ProfileScreen extends StatefulWidget {
  const ProfileScreen({super.key});

  @override
  State<ProfileScreen> createState() => _ProfileScreenState();
}

class _ProfileScreenState extends State<ProfileScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<ProfileProvider>().fetchProfile();
    });
  }

  Future<void> _openSosSettings() async {
    await Navigator.pushNamed(context, AppRoutes.sosSettings);
    if (!mounted) return;
    await context.read<SessionProvider>().refreshProfile();
  }

  @override
  Widget build(BuildContext context) {
    final data = _ProfileData(
      user: context.watch<SessionProvider>().currentUser,
    );
    final profile = context.watch<ProfileProvider>();
    return Scaffold(
      backgroundColor: AppPalette.ground,
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Profile'),
        backgroundColor: AppPalette.headerStart,
        foregroundColor: Colors.white,
        surfaceTintColor: Colors.transparent,
      ),
      body: RefreshIndicator(
        onRefresh: () => profile.fetchProfile(force: true),
        child: ListView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.fromLTRB(20, 8, 20, 24),
          children: [
            if (data.user == null)
              const DisplaySkeleton()
            else
              _ProfileHeader(user: data.user),
            if (profile.error != null) Text(profile.error!),
            const SizedBox(height: 24),
            const Text(
              'EMERGENCY SETTINGS',
              style: TextStyle(
                color: Color(0xFF64748B),
                fontSize: 12,
                fontWeight: FontWeight.w800,
                letterSpacing: 1.1,
              ),
            ),
            const SizedBox(height: 10),
            Card(
              elevation: 0,
              color: Colors.white,
              shape: RoundedRectangleBorder(
                borderRadius: BorderRadius.circular(18),
                side: const BorderSide(color: Color(0xFFDDE9E5)),
              ),
              child: ListTile(
                contentPadding: const EdgeInsets.all(16),
                onTap: _openSosSettings,
                leading: Container(
                  width: 48,
                  height: 48,
                  decoration: const BoxDecoration(
                    color: Color(0xFFD9FAED),
                    shape: BoxShape.circle,
                  ),
                  child: const Icon(
                    Icons.emergency_share_outlined,
                    color: AppPalette.primaryDark,
                  ),
                ),
                title: const Text(
                  'Setting SOS',
                  style: TextStyle(fontWeight: FontWeight.w800),
                ),
                subtitle: Padding(
                  padding: const EdgeInsets.only(top: 5),
                  child: Text(
                    data.user?.contentTemplate.trim().isNotEmpty == true
                        ? data.user!.contentTemplate.trim()
                        : 'I am in danger. Please help me!',
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
                trailing: const Icon(Icons.chevron_right_rounded),
              ),
            ),
            const SizedBox(height: 12),
            if (data.user != null) ...[
              if (data.user!.userType.toLowerCase() == 'supporter' ||
                  (data.user!.supportPoints != null &&
                      data.user!.supportPoints! > 0)) ...[
                Row(
                  children: [
                    Expanded(
                      child: Card(
                        elevation: 0,
                        color: Colors.white,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(18),
                          side: const BorderSide(color: Color(0xFFDDE9E5)),
                        ),
                        child: InkWell(
                          borderRadius: BorderRadius.circular(18),
                          onTap: () => Navigator.pushNamed(
                            context,
                            AppRoutes.credibility,
                          ),
                          child: Padding(
                            padding: const EdgeInsets.all(16),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Row(
                                  mainAxisAlignment:
                                      MainAxisAlignment.spaceBetween,
                                  children: [
                                    const Text(
                                      'Credibility score',
                                      style: TextStyle(
                                        fontSize: 12,
                                        fontWeight: FontWeight.w600,
                                        color: Color(0xFF64748B),
                                      ),
                                    ),
                                    Icon(
                                      Icons.verified_user_outlined,
                                      size: 18,
                                      color: data.user!.credibilityScore >= 80
                                          ? const Color(0xFF10B981)
                                          : const Color(0xFFEAB308),
                                    ),
                                  ],
                                ),
                                const SizedBox(height: 8),
                                Text(
                                  '${data.user!.credibilityScore} / 100',
                                  style: TextStyle(
                                    fontSize: 18,
                                    fontWeight: FontWeight.bold,
                                    color: data.user!.credibilityScore >= 80
                                        ? const Color(0xFF10B981)
                                        : (data.user!.credibilityScore >= 50
                                              ? const Color(0xFFEAB308)
                                              : const Color(0xFFEF4444)),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ),
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Card(
                        elevation: 0,
                        color: Colors.white,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(18),
                          side: const BorderSide(color: Color(0xFFDDE9E5)),
                        ),
                        child: InkWell(
                          borderRadius: BorderRadius.circular(18),
                          onTap: () => Navigator.pushNamed(
                            context,
                            AppRoutes.credibility,
                          ),
                          child: Padding(
                            padding: const EdgeInsets.all(16),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                const Row(
                                  mainAxisAlignment:
                                      MainAxisAlignment.spaceBetween,
                                  children: [
                                    Text(
                                      'Support points',
                                      style: TextStyle(
                                        fontSize: 12,
                                        fontWeight: FontWeight.w600,
                                        color: Color(0xFF64748B),
                                      ),
                                    ),
                                    Icon(
                                      Icons.volunteer_activism_outlined,
                                      size: 18,
                                      color: Color(0xFF0284C7),
                                    ),
                                  ],
                                ),
                                const SizedBox(height: 8),
                                Text(
                                  '${data.user!.supportPoints ?? 0} pts',
                                  style: const TextStyle(
                                    fontSize: 18,
                                    fontWeight: FontWeight.bold,
                                    color: Color(0xFF0284C7),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ),
                      ),
                    ),
                  ],
                ),
              ] else ...[
                Card(
                  elevation: 0,
                  color: Colors.white,
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(18),
                    side: const BorderSide(color: Color(0xFFDDE9E5)),
                  ),
                  child: ListTile(
                    contentPadding: const EdgeInsets.all(16),
                    onTap: () =>
                        Navigator.pushNamed(context, AppRoutes.credibility),
                    leading: Container(
                      width: 48,
                      height: 48,
                      decoration: const BoxDecoration(
                        color: Color(0xFFD9FAED),
                        shape: BoxShape.circle,
                      ),
                      child: const Icon(
                        Icons.verified_user_outlined,
                        color: AppPalette.primaryDark,
                      ),
                    ),
                    title: Row(
                      children: [
                        const Text(
                          'Trust score',
                          style: TextStyle(fontWeight: FontWeight.w800),
                        ),
                        const Spacer(),
                        Text(
                          '${data.user!.credibilityScore} / 100',
                          style: TextStyle(
                            fontWeight: FontWeight.bold,
                            color: data.user!.credibilityScore >= 80
                                ? const Color(0xFF10B981)
                                : (data.user!.credibilityScore >= 50
                                      ? const Color(0xFFEAB308)
                                      : const Color(0xFFEF4444)),
                          ),
                        ),
                      ],
                    ),
                    subtitle: Padding(
                      padding: const EdgeInsets.only(top: 5),
                      child: Text(
                        data.user!.credibilityScore >= 80
                            ? 'Highest priority for rescue coordination'
                            : (data.user!.credibilityScore >= 50
                                  ? 'Standard response priority'
                                  : 'Verification required before dispatch'),
                      ),
                    ),
                    trailing: const Icon(Icons.chevron_right_rounded),
                  ),
                ),
              ],
            ],
          ],
        ),
      ),
      bottomNavigationBar: const MainBottomNavigation(selectedIndex: 3),
    );
  }
}

class _ProfileHeader extends StatelessWidget {
  const _ProfileHeader({required this.user});

  final UserModel? user;

  @override
  Widget build(BuildContext context) {
    final name = user?.fullName ?? 'SOS user';
    final initial = name.trim().isEmpty ? 'S' : name.trim()[0].toUpperCase();
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(20),
      decoration: BoxDecoration(
        gradient: const LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [AppPalette.headerStart, AppPalette.headerEnd],
        ),
        borderRadius: BorderRadius.circular(24),
        boxShadow: const [
          BoxShadow(
            color: Color(0x30006F62),
            blurRadius: 22,
            offset: Offset(0, 9),
          ),
        ],
      ),
      child: Row(
        children: [
          Container(
            padding: const EdgeInsets.all(4),
            decoration: const BoxDecoration(
              color: Colors.white,
              shape: BoxShape.circle,
            ),
            child: CircleAvatar(
              radius: 34,
              backgroundColor: AppPalette.primarySoft,
              child: Text(
                initial,
                style: const TextStyle(
                  color: AppPalette.primaryDark,
                  fontSize: 28,
                  fontWeight: FontWeight.w800,
                ),
              ),
            ),
          ),
          const SizedBox(width: 14),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  name,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(
                    color: Colors.white,
                    fontSize: 20,
                    fontWeight: FontWeight.w800,
                  ),
                ),
                if (user?.phoneNumber case final phone?) ...[
                  const SizedBox(height: 4),
                  Text(
                    phone,
                    style: TextStyle(
                      color: Colors.white.withValues(alpha: 0.82),
                    ),
                  ),
                ],
              ],
            ),
          ),
          const Icon(Icons.chevron_right_rounded, color: Colors.white),
        ],
      ),
    );
  }
}

class _ProfileData {
  const _ProfileData({required this.user});

  final UserModel? user;
}
