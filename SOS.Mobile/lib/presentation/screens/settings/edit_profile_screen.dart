import 'dart:io';

import 'package:material_ui/material_ui.dart';
import 'package:flutter/services.dart';
import 'package:image_picker/image_picker.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../providers/profile_provider.dart';
import '../../../providers/session_provider.dart';
import '../../components/notification_bell.dart';
import '../../components/profile_address_fields.dart';

class EditProfileScreen extends StatefulWidget {
  const EditProfileScreen({super.key});

  @override
  State<EditProfileScreen> createState() => _EditProfileScreenState();
}

class _EditProfileScreenState extends State<EditProfileScreen> {
  final _formKey = GlobalKey<FormState>();
  final _fullNameController = TextEditingController();
  final _phoneNumberController = TextEditingController();
  bool _addressChanged = false;
  String? _selectedAddress;

  String? _selectedGender;
  DateTime? _selectedDob;
  File? _avatarFile;

  bool _isSaving = false;
  bool _isPickingImage = false;
  bool _validateRequired = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted) return;
      final user = context.read<SessionProvider>().currentUser;
      if (user != null) {
        _fullNameController.text = user.fullName;
        _phoneNumberController.text = user.phoneNumber ?? '';
        setState(() {
          _selectedGender = user.gender;
          if (user.dateOfBirth != null) {
            _selectedDob = DateTime.tryParse(user.dateOfBirth!);
          }
        });
      }
    });
  }

  @override
  void dispose() {
    _fullNameController.dispose();
    _phoneNumberController.dispose();
    super.dispose();
  }

  Future<void> _pickImage() async {
    if (_isSaving || _isPickingImage) return;
    setState(() => _isPickingImage = true);
    try {
      // Phone originals can exceed the API's 5 MB limit. Request an avatar-sized
      // image where supported; repository/backend validation remains authoritative.
      final pickedFile = await ImagePicker().pickImage(
        source: ImageSource.gallery,
        maxWidth: 1024,
        maxHeight: 1024,
        imageQuality: 85,
        requestFullMetadata: false,
      );
      if (!mounted || pickedFile == null) return;
      setState(() => _avatarFile = File(pickedFile.path));
    } on PlatformException {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text(
            'Could not select the photo. Check photo access and try again.',
          ),
        ),
      );
    } finally {
      if (mounted) setState(() => _isPickingImage = false);
    }
  }

  Future<void> _selectDate() async {
    final DateTime? picked = await showDatePicker(
      context: context,
      initialDate: _selectedDob ?? DateTime(2000),
      firstDate: DateTime(1900),
      lastDate: DateTime.now(),
    );
    if (picked != null && picked != _selectedDob) {
      setState(() {
        _selectedDob = picked;
      });
    }
  }

  Future<void> _save() async {
    if (_isSaving || _isPickingImage) return;
    setState(() => _validateRequired = true);
    if (!_formKey.currentState!.validate() || _selectedDob == null) return;

    setState(() => _isSaving = true);

    final data = {
      'fullName': _fullNameController.text.trim(),
      'phoneNumber': _phoneNumberController.text.trim(),
      'clearPhoneNumber': '${_phoneNumberController.text.trim().isEmpty}',
      if (_addressChanged)
        'clearAddress': '${_selectedAddress?.isEmpty == true}',
      'clearDateOfBirth': '${_selectedDob == null}',
      'gender': ?_selectedGender,
      if (_selectedDob != null)
        'dateOfBirth':
            "${_selectedDob!.year.toString().padLeft(4, '0')}-${_selectedDob!.month.toString().padLeft(2, '0')}-${_selectedDob!.day.toString().padLeft(2, '0')}",
      if (_addressChanged && _selectedAddress?.isNotEmpty == true)
        'address': _selectedAddress!,
    };

    try {
      await context.read<ProfileProvider>().updateProfile(
        data: data,
        avatarPath: _avatarFile?.path,
      );

      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Profile updated successfully')),
      );
      Navigator.pop(context, true);
    } on ProfileLocalSyncException catch (e) {
      if (!mounted) return;
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(SnackBar(content: Text(e.toString())));
    } catch (e) {
      if (!mounted) return;
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(SnackBar(content: Text('Failed to update profile: $e')));
    } finally {
      if (mounted) setState(() => _isSaving = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final user = context.watch<SessionProvider>().currentUser;

    return Scaffold(
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Edit Profile'),
        actions: const [NotificationBell()],
      ),
      body: user == null
          ? const Center(child: CircularProgressIndicator())
          : SingleChildScrollView(
              padding: const EdgeInsets.all(24),
              child: Form(
                key: _formKey,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Center(
                      child: GestureDetector(
                        onTap: _isSaving || _isPickingImage ? null : _pickImage,
                        child: Stack(
                          children: [
                            CircleAvatar(
                              radius: 50,
                              backgroundColor: Colors.grey.shade200,
                              backgroundImage: _avatarFile != null
                                  ? FileImage(_avatarFile!)
                                  : (user.avatarUrl != null
                                        ? NetworkImage(user.avatarUrl!)
                                              as ImageProvider
                                        : null),
                              child:
                                  (_avatarFile == null &&
                                      user.avatarUrl == null)
                                  ? const Icon(
                                      Icons.person,
                                      size: 50,
                                      color: Colors.grey,
                                    )
                                  : null,
                            ),
                            Positioned(
                              bottom: 0,
                              right: 0,
                              child: Container(
                                padding: const EdgeInsets.all(4),
                                decoration: const BoxDecoration(
                                  color: AppPalette.primaryDark,
                                  shape: BoxShape.circle,
                                ),
                                child: const Icon(
                                  Icons.camera_alt,
                                  color: Colors.white,
                                  size: 20,
                                ),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                    const SizedBox(height: 10),
                    const Center(
                      child: Text(
                        'JPG or PNG · Up to 5 MB',
                        style: TextStyle(fontSize: 12),
                      ),
                    ),
                    if (_isPickingImage)
                      const Center(
                        child: Padding(
                          padding: EdgeInsets.all(8),
                          child: CircularProgressIndicator(strokeWidth: 2),
                        ),
                      ),
                    const SizedBox(height: 22),
                    TextFormField(
                      controller: _fullNameController,
                      decoration: const InputDecoration(
                        labelText: 'Full Name',
                        prefixIcon: Icon(Icons.person_outline),
                      ),
                      validator: (value) =>
                          (value == null || value.trim().isEmpty)
                          ? 'Please enter your full name'
                          : null,
                    ),
                    const SizedBox(height: 16),
                    TextFormField(
                      controller: _phoneNumberController,
                      decoration: const InputDecoration(
                        labelText: 'Phone Number',
                        prefixIcon: Icon(Icons.phone_outlined),
                      ),
                      keyboardType: TextInputType.phone,
                      validator: (value) {
                        if (value == null || value.trim().isEmpty) {
                          return 'Please enter your phone number.';
                        }
                        return RegExp(
                              r'^\+?[0-9][0-9 ]{7,18}[0-9]$',
                            ).hasMatch(value.trim())
                            ? null
                            : 'Please enter a valid phone number.';
                      },
                    ),
                    const SizedBox(height: 16),
                    DropdownButtonFormField<String>(
                      validator: (value) =>
                          value == null ? 'Please select your gender.' : null,
                      initialValue: _selectedGender,
                      decoration: const InputDecoration(
                        labelText: 'Gender',
                        prefixIcon: Icon(Icons.transgender_outlined),
                      ),
                      items: const [
                        DropdownMenuItem(value: 'Male', child: Text('Male')),
                        DropdownMenuItem(
                          value: 'Female',
                          child: Text('Female'),
                        ),
                        DropdownMenuItem(value: 'Other', child: Text('Other')),
                      ],
                      onChanged: (value) =>
                          setState(() => _selectedGender = value),
                    ),
                    const SizedBox(height: 16),
                    InkWell(
                      onTap: _selectDate,
                      child: InputDecorator(
                        decoration: InputDecoration(
                          labelText: 'Date of Birth',
                          errorText: _validateRequired && _selectedDob == null
                              ? 'Please select your date of birth.'
                              : null,
                          prefixIcon: const Icon(Icons.calendar_today_outlined),
                          suffixIcon: _selectedDob == null
                              ? null
                              : IconButton(
                                  tooltip: 'Clear date of birth',
                                  onPressed: _isSaving
                                      ? null
                                      : () =>
                                            setState(() => _selectedDob = null),
                                  icon: const Icon(Icons.clear),
                                ),
                        ),
                        child: Text(
                          _selectedDob != null
                              ? "${_selectedDob!.year.toString().padLeft(4, '0')}-${_selectedDob!.month.toString().padLeft(2, '0')}-${_selectedDob!.day.toString().padLeft(2, '0')}"
                              : 'Select Date',
                        ),
                      ),
                    ),
                    const SizedBox(height: 16),
                    ProfileAddressFields(
                      initialAddress: user.address ?? '',
                      enabled: !_isSaving,
                      onChanged: (value) {
                        _addressChanged = true;
                        _selectedAddress = value;
                      },
                    ),
                    const SizedBox(height: 32),
                    SizedBox(
                      width: double.infinity,
                      height: 50,
                      child: FilledButton(
                        onPressed: _isSaving || _isPickingImage ? null : _save,
                        child: _isSaving
                            ? const SizedBox.square(
                                dimension: 24,
                                child: CircularProgressIndicator(
                                  color: Colors.white,
                                  strokeWidth: 2,
                                ),
                              )
                            : const Text('Save Changes'),
                      ),
                    ),
                  ],
                ),
              ),
            ),
    );
  }
}
