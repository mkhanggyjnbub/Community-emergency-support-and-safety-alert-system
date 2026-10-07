import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../constants/storage_constants.dart';
import '../../../providers/session_provider.dart';
import '../../../providers/sos_provider.dart';
import '../../components/notification_bell.dart';

class SosSettingsScreen extends StatefulWidget {
  const SosSettingsScreen({super.key});

  @override
  State<SosSettingsScreen> createState() => _SosSettingsScreenState();
}

class _SosSettingsScreenState extends State<SosSettingsScreen> {
  final _formKey = GlobalKey<FormState>();
  final _messageController = TextEditingController();
  bool _loading = true;
  bool _saving = false;
  bool _autoRecordEvidence = false;
  bool _notifyContacts = false;
  bool _useContactSettings = true;
  bool _shareLiveLocation = true;
  bool _checkingMicrophonePermission = false;

  @override
  void initState() {
    super.initState();
    _loadMessage();
  }

  Future<void> _loadMessage() async {
    final user = context.read<SessionProvider>().currentUser;
    if (!mounted) return;
    final contentTemplate = user?.contentTemplate.trim();
    _messageController.text = contentTemplate == null || contentTemplate.isEmpty
        ? StorageConstants.defaultSosMessage
        : contentTemplate;
    _autoRecordEvidence = user?.autoRecordEvidence ?? false;
    _notifyContacts = user?.notifyContacts ?? false;
    _useContactSettings = user?.useContactSettings ?? true;
    _shareLiveLocation = user?.shareLiveLocation ?? true;
    setState(() => _loading = false);
  }

  Future<void> _changeAutoRecord(bool enabled) async {
    if (!enabled) {
      setState(() => _autoRecordEvidence = false);
      return;
    }
    if (_checkingMicrophonePermission) return;
    final shouldRequest = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        icon: const Icon(Icons.mic_none_rounded),
        title: const Text('Cho phép ghi âm SOS?'),
        content: const Text(
          'Microphone chỉ được sử dụng từ lúc SOS kích hoạt đến khi bạn bấm Dừng SOS. Bản ghi được lưu vào Evidence trên thiết bị trước rồi mới đồng bộ.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialogContext, false),
            child: const Text('Để sau'),
          ),
          FilledButton.icon(
            onPressed: () => Navigator.pop(dialogContext, true),
            icon: const Icon(Icons.mic_rounded),
            label: const Text('Tiếp tục'),
          ),
        ],
      ),
    );
    if (shouldRequest != true || !mounted) return;
    setState(() => _checkingMicrophonePermission = true);
    try {
      final granted = await context
          .read<SosProvider>()
          .requestRecordingPermission();
      if (!mounted) return;
      if (granted) {
        setState(() => _autoRecordEvidence = true);
        return;
      }
      await showDialog<void>(
        context: context,
        builder: (dialogContext) => AlertDialog(
          icon: const Icon(Icons.mic_off_outlined),
          title: const Text('Cần quyền microphone'),
          content: const Text(
            'Ứng dụng chỉ ghi âm sau khi SOS được kích hoạt và sẽ dừng khi bạn bấm Dừng SOS. Hãy cấp quyền microphone để bật tính năng này.',
          ),
          actions: [
            FilledButton(
              onPressed: () => Navigator.pop(dialogContext),
              child: const Text('Đã hiểu'),
            ),
          ],
        ),
      );
    } catch (_) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Không thể kiểm tra quyền microphone.')),
      );
    } finally {
      if (mounted) setState(() => _checkingMicrophonePermission = false);
    }
  }

  Future<void> _save() async {
    if (!_formKey.currentState!.validate() || _saving) return;
    setState(() => _saving = true);
    try {
      await context.read<SessionProvider>().updateSosSettings(
        message: _messageController.text,
        autoRecordEvidence: _autoRecordEvidence,
        notifyContacts: _notifyContacts,
        useContactSettings: _useContactSettings,
        shareLiveLocation: _shareLiveLocation,
      );
      if (!mounted) return;
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(const SnackBar(content: Text('Đã lưu nội dung SOS')));
      Navigator.of(context).pop(true);
    } catch (_) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Không thể lưu cài đặt SOS.')),
      );
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  void _restoreDefault() {
    _messageController.text = StorageConstants.defaultSosMessage;
    _messageController.selection = TextSelection.collapsed(
      offset: _messageController.text.length,
    );
  }

  @override
  void dispose() {
    _messageController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: const Color(0xFFF6F9F8),
      appBar: AppBar(
        backgroundColor: const Color(0xFFF6F9F8),
        surfaceTintColor: Colors.transparent,
        leading: IconButton(
          tooltip: 'Đóng',
          onPressed: Navigator.of(context).pop,
          icon: const Icon(Icons.close_rounded),
        ),
        title: const Text('Cài đặt SOS'),
        actions: const [NotificationBell()],
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : SafeArea(
              child: Form(
                key: _formKey,
                child: ListView(
                  padding: const EdgeInsets.fromLTRB(20, 8, 20, 24),
                  children: [
                    const _SettingsHeader(),
                    const SizedBox(height: 24),
                    const Text(
                      'NỘI DUNG YÊU CẦU KHẨN CẤP',
                      style: TextStyle(
                        color: Color(0xFF475569),
                        fontSize: 12,
                        fontWeight: FontWeight.w800,
                        letterSpacing: 1.1,
                      ),
                    ),
                    const SizedBox(height: 10),
                    TextFormField(
                      controller: _messageController,
                      minLines: 4,
                      maxLines: 7,
                      maxLength: 2000,
                      textCapitalization: TextCapitalization.sentences,
                      decoration: InputDecoration(
                        hintText: StorageConstants.defaultSosMessage,
                        alignLabelWithHint: true,
                        prefixIcon: const Padding(
                          padding: EdgeInsets.only(bottom: 76),
                          child: Icon(
                            Icons.emergency_share_outlined,
                            color: Color(0xFF0FAD7E),
                          ),
                        ),
                        filled: true,
                        fillColor: Colors.white,
                        border: OutlineInputBorder(
                          borderRadius: BorderRadius.circular(18),
                          borderSide: const BorderSide(
                            color: Color(0xFFDCE7E3),
                          ),
                        ),
                        enabledBorder: OutlineInputBorder(
                          borderRadius: BorderRadius.circular(18),
                          borderSide: const BorderSide(
                            color: Color(0xFFDCE7E3),
                          ),
                        ),
                        focusedBorder: OutlineInputBorder(
                          borderRadius: BorderRadius.circular(18),
                          borderSide: const BorderSide(
                            color: Color(0xFF10B981),
                            width: 2,
                          ),
                        ),
                      ),
                      validator: (value) =>
                          value == null || value.trim().isEmpty
                          ? 'Vui lòng nhập nội dung SOS'
                          : null,
                    ),
                    TextButton.icon(
                      onPressed: _restoreDefault,
                      icon: const Icon(Icons.restart_alt_rounded),
                      label: const Text('Khôi phục nội dung mặc định'),
                    ),
                    const SizedBox(height: 12),
                    const _MessageUsageCard(),
                    const SizedBox(height: 24),
                    _AutoRecordCard(
                      enabled: _autoRecordEvidence,
                      checkingPermission: _checkingMicrophonePermission,
                      onChanged: _saving ? null : _changeAutoRecord,
                    ),
                    const SizedBox(height: 12),
                    _SosToggleCard(
                      key: const Key('sos-notify-supporters-switch'),
                      enabled: _notifyContacts,
                      enabledIcon: Icons.campaign_rounded,
                      disabledIcon: Icons.notifications_off_outlined,
                      title: 'Thông báo cho Supporter',
                      subtitle:
                          'Khi bật, yêu cầu SOS được gửi tới Supporter để họ có thể tiếp nhận và hỗ trợ.',
                      onChanged: _saving
                          ? null
                          : (value) => setState(() => _notifyContacts = value),
                    ),
                    const SizedBox(height: 12),
                    _SosToggleCard(
                      key: const Key('sos-use-contact-settings-switch'),
                      enabled: _useContactSettings,
                      enabledIcon: Icons.contacts_rounded,
                      disabledIcon: Icons.contact_phone_outlined,
                      title: 'Sử dụng Contact Setting',
                      subtitle:
                          'Khi bật, SOS sẽ gửi SMS và gọi điện theo các kênh đã cấu hình cho từng liên hệ khẩn cấp.',
                      onChanged: _saving
                          ? null
                          : (value) =>
                                setState(() => _useContactSettings = value),
                    ),
                    const SizedBox(height: 12),
                    _ShareLiveLocationCard(
                      enabled: _shareLiveLocation,
                      onChanged: _saving
                          ? null
                          : (value) =>
                                setState(() => _shareLiveLocation = value),
                    ),
                    const SizedBox(height: 24),
                    FilledButton.icon(
                      onPressed: _saving ? null : _save,
                      icon: _saving
                          ? const SizedBox.square(
                              dimension: 18,
                              child: CircularProgressIndicator(
                                strokeWidth: 2,
                                color: Colors.white,
                              ),
                            )
                          : const Icon(Icons.save_outlined),
                      label: Text(_saving ? 'Đang lưu...' : 'Lưu cài đặt SOS'),
                      style: FilledButton.styleFrom(
                        backgroundColor: const Color(0xFF0FAD7E),
                        minimumSize: const Size.fromHeight(54),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(16),
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ),
    );
  }
}

class _SosToggleCard extends StatelessWidget {
  const _SosToggleCard({
    super.key,
    required this.enabled,
    required this.enabledIcon,
    required this.disabledIcon,
    required this.title,
    required this.subtitle,
    required this.onChanged,
  });

  final bool enabled;
  final IconData enabledIcon;
  final IconData disabledIcon;
  final String title;
  final String subtitle;
  final ValueChanged<bool>? onChanged;

  @override
  Widget build(BuildContext context) {
    return Material(
      color: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: BorderSide(
          color: enabled ? const Color(0xFF8BD8C0) : const Color(0xFFDCE7E3),
        ),
      ),
      clipBehavior: Clip.antiAlias,
      child: SwitchListTile.adaptive(
        contentPadding: const EdgeInsets.fromLTRB(16, 8, 10, 8),
        value: enabled,
        onChanged: onChanged,
        secondary: Container(
          width: 44,
          height: 44,
          decoration: BoxDecoration(
            color: enabled ? const Color(0xFFD9FAED) : const Color(0xFFF1F5F4),
            shape: BoxShape.circle,
          ),
          child: Icon(
            enabled ? enabledIcon : disabledIcon,
            color: enabled ? const Color(0xFF0FAD7E) : const Color(0xFF64748B),
          ),
        ),
        title: Text(title, style: const TextStyle(fontWeight: FontWeight.w800)),
        subtitle: Padding(
          padding: const EdgeInsets.only(top: 5),
          child: Text(subtitle, style: const TextStyle(height: 1.4)),
        ),
      ),
    );
  }
}

class _SettingsHeader extends StatelessWidget {
  const _SettingsHeader();

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
          decoration: BoxDecoration(
            color: const Color(0xFFD9FAED),
            borderRadius: BorderRadius.circular(20),
          ),
          child: const Text(
            '●  SOS CONFIG',
            style: TextStyle(
              color: Color(0xFF07865F),
              fontSize: 11,
              fontWeight: FontWeight.w800,
              letterSpacing: 1,
            ),
          ),
        ),
        const SizedBox(height: 12),
        Text(
          'SOS Request Settings',
          style: Theme.of(context).textTheme.headlineSmall?.copyWith(
            color: const Color(0xFF172033),
            fontWeight: FontWeight.w800,
          ),
        ),
        const SizedBox(height: 6),
        const Text(
          'Cấu hình nội dung được lưu kèm yêu cầu SOS của bạn.',
          style: TextStyle(color: Color(0xFF64748B), height: 1.4),
        ),
      ],
    );
  }
}

class _MessageUsageCard extends StatelessWidget {
  const _MessageUsageCard();

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: const Color(0xFFEFFAF6),
        borderRadius: BorderRadius.circular(18),
        border: Border.all(color: const Color(0xFFB9E8D8)),
      ),
      child: const Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(Icons.info_outline_rounded, color: Color(0xFF0FAD7E)),
          SizedBox(width: 12),
          Expanded(
            child: Text(
              'Khi bạn nhấn SOS và hết 3 giây đếm ngược, nội dung này sẽ được chụp lại và gửi cùng vị trí, thời gian và hồ sơ người dùng.',
              style: TextStyle(
                color: Color(0xFF3D5A50),
                fontSize: 13,
                height: 1.45,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _AutoRecordCard extends StatelessWidget {
  const _AutoRecordCard({
    required this.enabled,
    required this.checkingPermission,
    required this.onChanged,
  });

  final bool enabled;
  final bool checkingPermission;
  final ValueChanged<bool>? onChanged;

  @override
  Widget build(BuildContext context) {
    return Material(
      color: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: BorderSide(
          color: enabled ? const Color(0xFF8BD8C0) : const Color(0xFFDCE7E3),
        ),
      ),
      clipBehavior: Clip.antiAlias,
      child: SwitchListTile.adaptive(
        contentPadding: const EdgeInsets.fromLTRB(16, 8, 10, 8),
        value: enabled,
        onChanged: checkingPermission ? null : onChanged,
        secondary: Container(
          width: 44,
          height: 44,
          decoration: BoxDecoration(
            color: enabled ? const Color(0xFFD9FAED) : const Color(0xFFF1F5F4),
            shape: BoxShape.circle,
          ),
          child: checkingPermission
              ? const Padding(
                  padding: EdgeInsets.all(12),
                  child: CircularProgressIndicator(strokeWidth: 2),
                )
              : Icon(
                  enabled ? Icons.mic_rounded : Icons.mic_off_outlined,
                  color: enabled
                      ? const Color(0xFF0FAD7E)
                      : const Color(0xFF64748B),
                ),
        ),
        title: const Text(
          'Ghi âm khi SOS hoạt động',
          style: TextStyle(fontWeight: FontWeight.w800),
        ),
        subtitle: const Padding(
          padding: EdgeInsets.only(top: 5),
          child: Text(
            'Mặc định tắt. Khi bật, âm thanh được ghi từ lúc SOS kích hoạt đến khi bạn dừng SOS, sau đó lưu vào Evidence.',
            style: TextStyle(height: 1.4),
          ),
        ),
      ),
    );
  }
}

class _ShareLiveLocationCard extends StatelessWidget {
  const _ShareLiveLocationCard({
    required this.enabled,
    required this.onChanged,
  });

  final bool enabled;
  final ValueChanged<bool>? onChanged;

  @override
  Widget build(BuildContext context) {
    return Material(
      color: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: BorderSide(
          color: enabled ? const Color(0xFF8BD8C0) : const Color(0xFFDCE7E3),
        ),
      ),
      clipBehavior: Clip.antiAlias,
      child: SwitchListTile.adaptive(
        key: const Key('sos-share-live-location-switch'),
        contentPadding: const EdgeInsets.fromLTRB(16, 8, 10, 8),
        value: enabled,
        onChanged: onChanged,
        secondary: Container(
          width: 44,
          height: 44,
          decoration: BoxDecoration(
            color: enabled ? const Color(0xFFD9FAED) : const Color(0xFFF1F5F4),
            shape: BoxShape.circle,
          ),
          child: Icon(
            enabled ? Icons.location_on_rounded : Icons.location_off_outlined,
            color: enabled ? const Color(0xFF0FAD7E) : const Color(0xFF64748B),
          ),
        ),
        title: const Text(
          'Chia sẻ vị trí khi SOS hoạt động',
          style: TextStyle(fontWeight: FontWeight.w800),
        ),
        subtitle: const Padding(
          padding: EdgeInsets.only(top: 5),
          child: Text(
            'Khi bật, vị trí trực tiếp của nút SOS chính sẽ được hiển thị trên bản đồ cho đến khi bạn dừng SOS.',
            style: TextStyle(height: 1.4),
          ),
        ),
      ),
    );
  }
}
