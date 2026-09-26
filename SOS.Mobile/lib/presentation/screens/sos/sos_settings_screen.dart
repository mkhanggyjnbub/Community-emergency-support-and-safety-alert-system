import 'package:flutter/material.dart';

import '../../../constants/storage_constants.dart';
import '../../../services/storage_service.dart';

class SosSettingsScreen extends StatefulWidget {
  const SosSettingsScreen({super.key});

  @override
  State<SosSettingsScreen> createState() => _SosSettingsScreenState();
}

class _SosSettingsScreenState extends State<SosSettingsScreen> {
  final _formKey = GlobalKey<FormState>();
  final _messageController = TextEditingController();
  final _storageService = StorageService();
  bool _loading = true;
  bool _saving = false;

  @override
  void initState() {
    super.initState();
    _loadMessage();
  }

  Future<void> _loadMessage() async {
    final user = await _storageService.readCurrentUser();
    if (!mounted) return;
    final contentTemplate = user?.contentTemplate.trim();
    _messageController.text = contentTemplate == null || contentTemplate.isEmpty
        ? StorageConstants.defaultSosMessage
        : contentTemplate;
    setState(() => _loading = false);
  }

  Future<void> _save() async {
    if (!_formKey.currentState!.validate() || _saving) return;
    setState(() => _saving = true);
    await _storageService.updateCurrentUserSosMessage(_messageController.text);
    if (!mounted) return;
    ScaffoldMessenger.of(
      context,
    ).showSnackBar(const SnackBar(content: Text('Đã lưu nội dung SOS')));
    Navigator.of(context).pop(true);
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
