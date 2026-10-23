import 'package:flutter/material.dart';

import '../../../app/routes.dart';
import '../../../models/user_model.dart';
import '../../../services/storage_service.dart';
import '../../components/main_bottom_navigation.dart';

class ProfileScreen extends StatefulWidget {
  const ProfileScreen({super.key});

  @override
  State<ProfileScreen> createState() => _ProfileScreenState();
}

class _ProfileScreenState extends State<ProfileScreen> {
  final _storageService = StorageService();
  late Future<_ProfileData> _profileData;

  @override
  void initState() {
    super.initState();
    _profileData = _loadProfile();
  }

  Future<_ProfileData> _loadProfile() async {
    return _ProfileData(user: await _storageService.readCurrentUser());
  }

  Future<void> _openSosSettings() async {
    await Navigator.pushNamed(context, AppRoutes.sosSettings);
    if (!mounted) return;
    setState(() => _profileData = _loadProfile());
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: const Color(0xFFF6F9F8),
      appBar: AppBar(
        title: const Text('Profile'),
        backgroundColor: const Color(0xFFF6F9F8),
        surfaceTintColor: Colors.transparent,
      ),
      body: FutureBuilder<_ProfileData>(
        future: _profileData,
        builder: (context, snapshot) {
          if (!snapshot.hasData) {
            return const Center(child: CircularProgressIndicator());
          }
          final data = snapshot.data!;
          return ListView(
            padding: const EdgeInsets.fromLTRB(20, 8, 20, 24),
            children: [
              _ProfileHeader(user: data.user),
              const SizedBox(height: 24),
              const Text(
                'CÀI ĐẶT KHẨN CẤP',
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
                      color: Color(0xFF0FAD7E),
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
                          : 'Tôi đang gặp nguy hiểm',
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
                                        'Điểm uy tín',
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
                                        'Điểm hỗ trợ',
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
                          color: Color(0xFF0FAD7E),
                        ),
                      ),
                      title: Row(
                        children: [
                          const Text(
                            'Điểm tin cậy',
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
                              ? 'Ưu tiên kết nối cứu trợ nhanh nhất'
                              : (data.user!.credibilityScore >= 50
                                  ? 'Mức ưu tiên tiếp nhận tiêu chuẩn'
                                  : 'Cần xác minh trước khi điều phối'),
                        ),
                      ),
                      trailing: const Icon(Icons.chevron_right_rounded),
                    ),
                  ),
                ],
              ],
            ],
          );
        },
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
    final name = user?.fullName ?? 'Người dùng SOS';
    final initial = name.trim().isEmpty ? 'S' : name.trim()[0].toUpperCase();
    return Column(
      children: [
        CircleAvatar(
          radius: 42,
          backgroundColor: const Color(0xFF0FAD7E),
          child: Text(
            initial,
            style: const TextStyle(
              color: Colors.white,
              fontSize: 32,
              fontWeight: FontWeight.w800,
            ),
          ),
        ),
        const SizedBox(height: 12),
        Text(
          name,
          style: Theme.of(
            context,
          ).textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w800),
        ),
        if (user?.phoneNumber case final phone?) ...[
          const SizedBox(height: 4),
          Text(phone, style: const TextStyle(color: Color(0xFF64748B))),
        ],
      ],
    );
  }
}

class _ProfileData {
  const _ProfileData({required this.user});

  final UserModel? user;
}
