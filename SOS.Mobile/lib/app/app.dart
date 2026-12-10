import '../data/remote/report_api.dart';
import '../data/repositories/report_repository.dart';
import '../providers/support_assignment_provider.dart';
import '../data/repositories/support_assignment_repository.dart';
import '../data/remote/support_assignment_api.dart';
import '../data/remote/supporter_registration_api.dart';
import '../data/repositories/supporter_registration_repository.dart';
import '../providers/supporter_registration_provider.dart';

import 'dart:async';

import 'package:connectivity_plus/connectivity_plus.dart';
import 'package:flutter/foundation.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../data/local/dao/sos_dao.dart';
import '../data/local/dao/safety_circle_cache_dao.dart';
import '../data/repositories/cached_safety_circle_repository.dart';
import '../data/local/dao/sos_shortcut_dao.dart';
import '../data/local/dao/evidence_dao.dart';
import '../data/local/dao/contact_dao.dart';
import '../data/local/dao/danger_alert_state_dao.dart';
import '../data/local/database.dart';
import '../data/local/evidence_file_outbox.dart';
import '../data/local/evidence_access_cache.dart';
import '../data/remote/api_client.dart';
import '../data/remote/ekyc_api.dart';
import '../data/repositories/ekyc_repository.dart';
import '../providers/ekyc_provider.dart';
import '../data/remote/auth_api.dart';
import '../data/remote/evidence_api.dart';
import '../data/remote/evidence_access_api.dart';
import '../data/remote/credibility_api_service.dart';
import '../data/remote/comment_api.dart';
import '../data/remote/map_api.dart';
import '../data/remote/notification_api.dart';
import '../data/remote/penalty_api.dart';
import '../data/remote/supporter_performance_api.dart';
import '../data/remote/profile_api.dart';
import '../data/remote/rescue_api.dart';
import '../data/remote/sos_api.dart';
import '../data/remote/safety_circle_api.dart';
import '../data/remote/violation_behavior_api.dart';
import '../data/repositories/cached_contact_repository.dart';
import '../data/repositories/auth_repository.dart';
import '../data/repositories/connectivity_repository.dart';
import '../data/repositories/comment_repository.dart';
import '../data/repositories/credibility_repository.dart';
import '../data/repositories/local_first_sos_repository.dart';
import '../data/repositories/sos_countdown_timer_repository.dart';
import '../data/repositories/sos_shortcut_repository.dart';
import '../data/repositories/local_first_evidence_repository.dart';
import '../data/repositories/evidence_access_repository.dart';
import '../data/repositories/map_repository.dart';
import '../data/repositories/notification_repository.dart';
import '../data/repositories/penalty_repository.dart';
import '../data/repositories/supporter_performance_repository.dart';
// import '../data/repositories/safety_circle_repository.dart';
import '../data/repositories/remote_auth_repository.dart';
import '../data/repositories/session_repository.dart';
import '../data/repositories/profile_repository.dart';
import '../data/repositories/rescue_repository.dart';
import '../data/repositories/violation_behavior_repository.dart';
import '../models/notification_model.dart';
import '../providers/auth_provider.dart';
import '../providers/credibility_provider.dart';
import '../providers/evidence_provider.dart';
import '../providers/evidence_access_provider.dart';
import '../providers/map_provider.dart';
import '../providers/notification_provider.dart';
import '../providers/penalty_provider.dart';
import '../providers/supporter_performance_provider.dart';
import '../providers/contact_provider.dart';
import '../providers/comment_provider.dart';
import '../providers/connectivity_provider.dart';
import '../providers/profile_provider.dart';
import '../providers/rescue_provider.dart';
import '../providers/session_provider.dart';
import '../providers/sos_provider.dart';
import '../providers/safety_circle_provider.dart';
import '../providers/user_provider.dart';
import '../providers/violation_behavior_provider.dart';
import '../presentation/components/evidence_access_otp_dialog.dart';
import '../presentation/components/managed_notification_popup.dart';
import '../presentation/components/sos_completion_confirmation_popup.dart';
import '../presentation/screens/auth/auth_gate.dart';
import '../services/location_service.dart';
import '../services/live_location_sharing_service.dart';
import '../services/signalr_service.dart';
import '../services/emergency_communication_service.dart';
import '../services/emergency_contact_dispatcher.dart';
import '../services/firebase_service.dart';
import '../services/notification_service.dart';
import '../services/secure_storage_service.dart';
import '../services/sos_evidence_recorder.dart';
import '../services/sos_alert_sound_service.dart';
import '../services/storage_service.dart';
import '../services/sync_service.dart';
import '../services/iot_ble_gateway.dart';
import '../services/iot_sos_coordinator.dart';
import '../presentation/components/sos_close_dialog.dart';
import 'routes.dart';
import 'theme.dart';

class SosApp extends StatefulWidget {
  const SosApp({
    super.key,
    this.enableConnectivitySync = true,
    this.requireAuthentication = true,
  });

  final bool enableConnectivitySync;
  final bool requireAuthentication;

  @override
  State<SosApp> createState() => _SosAppState();
}

class _SosAppState extends State<SosApp> with WidgetsBindingObserver {
  Timer? _deviceLoginApprovalTimer;
  bool _checkingDeviceLoginApproval = false;
  String? _lastDeviceLoginPrompt;
  late final StorageService _storageService;
  late final SecureStorageService _secureStorageService;
  late final LocationService _locationService;
  late final Connectivity _connectivity;
  late final ConnectivityProvider _connectivityProvider;
  late final ApiClient _apiClient;
  late final SessionProvider _sessionProvider;
  late final AuthProvider _authProvider;
  late final LocalFirstSosRepository _sosRepository;
  late final LocalFirstEvidenceRepository _evidenceRepository;
  late final EvidenceProvider _evidenceProvider;
  late final EvidenceAccessProvider _evidenceAccessProvider;
  late final RemoteMapRepository _mapRepository;
  late final MapProvider _mapProvider;
  late final CommentProvider _commentProvider;
  late final RemoteProfileRepository _profileRepository;
  late final RescueProvider _rescueProvider;
  late final SosProvider _sosProvider;
  late final IotSosCoordinator _iotSosCoordinator;
  late final CachedContactRepository _contactRepository;
  late final CachedSafetyCircleRepository _safetyCircleRepository;
  int? _boundSessionVersion;
  late final LiveLocationSharingService _liveSharing;
  late final SafetyCircleProvider _safetyCircleProvider;
  late final NotificationProvider _notificationProvider;
  late final NotificationApi _notificationApi;
  late final NotificationService _deviceNotificationService;
  late final SignalRService _notificationRealtime;
  late final SignalRService _mapRealtime;
  late final SosAlertSoundService _sosAlertSound;
  String? _boundSessionUserId;
  String? _liveSharingUserId;
  late final EmergencyCommunicationGateway _emergencyCommunication;
  late final EmergencyContactDispatcher _emergencyContactDispatcher;
  final GlobalKey<NavigatorState> _navigatorKey = GlobalKey<NavigatorState>();
  final Set<String> _shownManagedNotificationIds = <String>{};

  @override
  void initState() {
    super.initState();
    _storageService = StorageService();
    _secureStorageService = SecureStorageService();
    _locationService = LocationService();
    _connectivity = Connectivity();
    _connectivityProvider = ConnectivityProvider(
      DeviceConnectivityRepository(connectivity: _connectivity),
    );
    if (widget.enableConnectivitySync) {
      unawaited(_connectivityProvider.initialize());
    }
    _apiClient = ApiClient(
      accessTokenProvider: _secureStorageService.readAccessToken,
      sessionVersionProvider: () => _sessionProvider.sessionVersion,
    );
    _sessionProvider = SessionProvider(
      LocalSessionRepository(
        storageService: _storageService,
        secureStorageService: _secureStorageService,
      ),
    );
    _safetyCircleRepository = CachedSafetyCircleRepository(
      SafetyCircleApi(_apiClient),
      SafetyCircleCacheDao(LocalDatabase.shared),
      currentOwner: () => _sessionProvider.hasAuthenticatedSession
          ? _sessionProvider.currentUser?.id
          : null,
    );
    _liveSharing = LiveLocationSharingService(
      _safetyCircleRepository,
      _locationService,
    );
    _safetyCircleProvider = SafetyCircleProvider(
      _safetyCircleRepository,
      _liveSharing,
    );
    _notificationRealtime = SignalRService(
      accessTokenProvider: _secureStorageService.readAccessToken,
    );
    _notificationRealtime.onRescueUpdate((arguments) {
      if (!mounted || arguments == null || arguments.isEmpty) return;
      final value = arguments.first;
      if (value is! Map) return;
      final change = Map<String, dynamic>.from(value);
      final sosRequestId = change['sosRequestId']?.toString();
      if (sosRequestId == null || sosRequestId.isEmpty) return;
      _sosProvider.receiveRescueStatusChanged(sosRequestId);
    });
    _notificationApi = NotificationApi(_apiClient);
    _sosAlertSound = SosAlertSoundService();
    _deviceNotificationService = NotificationService(
      FirebaseService(),
      _notificationApi,
    );
    _sessionProvider.beforeSignOut = _deviceNotificationService.signOut;
    void handleIncomingNotification(
      NotificationModel notification, {
      required bool fromSync,
    }) {
      final currentRole = _sessionProvider.currentUser?.userType;
      final appIsForeground =
          WidgetsBinding.instance.lifecycleState == AppLifecycleState.resumed;
      final systemBanner =
          !fromSync &&
          appIsForeground &&
          _hasPushPresentation(notification.type) &&
          _deviceNotificationService.showForegroundNotification(notification);
      final suppressDuplicateAlert =
          systemBanner ||
          (!fromSync && !appIsForeground) ||
          (fromSync &&
              !const {
                'evidence_access_requested',
                'sos_completion_confirmation',
              }.contains(notification.type));
      if (notification.type == 'support_assignment' &&
          currentRole == 'Supporter') {
        unawaited(_rescueProvider.load());
      }
      if (notification.type.startsWith('safety_circle_')) {
        unawaited(_safetyCircleProvider.refreshFromRealtime());
      }
      if (notification.type == 'sos_alert') {
        unawaited(_rescueProvider.load());
        if (!suppressDuplicateAlert &&
            _sessionProvider.currentUser?.userType == 'Supporter') {
          unawaited(_sosAlertSound.play(notification.id));
        }
      }
      if (notification.type == 'rescue_accepted') {
        _sosProvider.receiveSupporterAccepted(
          notificationId: notification.id,
          sosRequestId: notification.targetId,
          supporterName: notification.senderName,
        );
      }
      if (SosAlertSoundService.isSosEndedNotification(notification.type) &&
          currentRole == 'Supporter' &&
          !suppressDuplicateAlert) {
        unawaited(
          _sosAlertSound.play(
            notification.id,
            assetPath: SosAlertSoundService.safeAssetPath,
          ),
        );
      }
      if (notification.type == 'sos_completion_confirmation' &&
          isSupportedSosRequesterRole(currentRole) &&
          !suppressDuplicateAlert) {
        _showSosCompletionConfirmation(notification);
      }
      if (notification.type == 'sos_support_continued' &&
          currentRole == 'Supporter') {
        unawaited(_rescueProvider.load());
        if (!suppressDuplicateAlert) {
          unawaited(
            _sosAlertSound.play(
              notification.id,
              assetPath: SosAlertSoundService.supportContinuedAssetPath,
            ),
          );
        }
      }
      if (const {
            'sos_completion_confirmed',
            'sos_completion_auto_closed',
          }.contains(notification.type) &&
          isSupportedSosRequesterRole(currentRole) &&
          notification.targetId != null) {
        unawaited(_sosProvider.receiveCompletionClosed(notification.targetId!));
      }
      if (notification.type == 'evidence_access_requested') {
        if (!suppressDuplicateAlert) {
          _showEvidenceAccessRequestPopup(notification);
        }
      } else if (shouldShowManagedNotificationPopup(notification)) {
        if (!suppressDuplicateAlert) {
          _showManagedNotificationPopup(notification);
        }
      }
    }

    _notificationProvider = NotificationProvider(
      RemoteNotificationRepository(_notificationApi),
      realtime: _notificationRealtime,
      onRealtimeNotification: (notification) =>
          handleIncomingNotification(notification, fromSync: false),
      onSyncedNotification: (notification) =>
          handleIncomingNotification(notification, fromSync: true),
    );
    _authProvider = AuthProvider(
      repository: RemoteAuthRepository(
        AuthApi(_apiClient),
        deviceInfoProvider: _secureStorageService.loginDeviceInfo,
      ),
      sessionProvider: _sessionProvider,
    );
    _apiClient.refreshSession = () => _sessionProvider.attemptRefresh(
      _authProvider.repository,
      throwOnTransientError: true,
    );
    _apiClient.onUnauthorized = () => _sessionProvider.signOut();
    _sosRepository = LocalFirstSosRepository(
      SosDao(LocalDatabase.shared),
      SosApi(_apiClient),
      _storageService,
    );
    _evidenceRepository = LocalFirstEvidenceRepository(
      EvidenceDao(LocalDatabase.shared),
      EvidenceApi(_apiClient),
      const EvidenceFileOutbox(),
      const EvidenceAccessCache(),
    );
    _evidenceProvider = EvidenceProvider(
      _evidenceRepository,
      _connectivityProvider,
      syncService: SyncService(
        connectivityChanges: widget.enableConnectivitySync
            ? _connectivityProvider.statusChanges
            : null,
      ),
    );
    _evidenceAccessProvider = EvidenceAccessProvider(
      RemoteEvidenceAccessRepository(EvidenceAccessApi(_apiClient)),
    );
    _mapRepository = RemoteMapRepository(MapApi(_apiClient));
    _mapRealtime = SignalRService(
      accessTokenProvider: _secureStorageService.readAccessToken,
    );
    _commentProvider = CommentProvider(
      RemoteCommentRepository(CommentApi(_apiClient)),
      realtime: _mapRealtime,
      canUseRealtime: () => const {
        'Customer',
        'Supporter',
        'MapModerator',
      }.contains(_sessionProvider.currentUser?.userType),
    );
    _mapProvider = MapProvider(
      _mapRepository,
      dangerousRouteRepository: _mapRepository,
      safetyCircles: _safetyCircleRepository,
      sosRepository: _sosRepository,
      realtime: _mapRealtime,
      dangerAlertStateRepository: DangerAlertStateDao(LocalDatabase.shared),
    );
    _profileRepository = RemoteProfileRepository(ProfileApi(_apiClient));
    _rescueProvider = RescueProvider(
      RemoteRescueRepository(RescueApi(_apiClient)),
      realtime: _notificationRealtime,
    );
    _contactRepository = CachedContactRepository(
      ContactDao(LocalDatabase.shared),
    );
    _emergencyCommunication = const AndroidEmergencyCommunicationService();
    _emergencyContactDispatcher = DeviceEmergencyContactDispatcher(
      _contactRepository,
      _emergencyCommunication,
    );
    _sosProvider = SosProvider(
      _sosRepository,
      _locationService,
      SyncService(
        connectivityChanges: widget.enableConnectivitySync
            ? _connectivityProvider.statusChanges
            : null,
      ),
      LocalSosEvidenceRecorder(_evidenceRepository),
      _emergencyContactDispatcher,
      widget.requireAuthentication
          ? LocalSosShortcutRepository(SosShortcutDao(LocalDatabase.shared))
          : null,
      _apiClient.setBackgroundPaused,
      const LocalSosCountdownTimerRepository(),
    );
    _iotSosCoordinator = IotSosCoordinator(
      gateway: AndroidIotBleGateway(),
      sos: _sosProvider,
      confirmStop: () async {
        final context = _navigatorKey.currentContext;
        if (!mounted || context == null) return null;
        return showSosCloseReasonDialog(context);
      },
    );
    _iotSosCoordinator.start();
    _iotSosCoordinator.bindSession(null, null);
    _iotSosCoordinator.setForeground(
      WidgetsBinding.instance.lifecycleState == AppLifecycleState.resumed,
    );
    _sessionProvider.addListener(_syncLiveSharingSession);
    WidgetsBinding.instance.addObserver(this);
    if (!kIsWeb &&
        (defaultTargetPlatform == TargetPlatform.android ||
            defaultTargetPlatform == TargetPlatform.iOS)) {
      _deviceLoginApprovalTimer = Timer.periodic(const Duration(seconds: 12), (
        _,
      ) {
        unawaited(_checkDeviceLoginApproval());
      });
    }
  }

  void _syncLiveSharingSession() {
    final iotUser = _sessionProvider.hasAuthenticatedSession
        ? _sessionProvider.currentUser
        : null;
    final iotAllowed =
        iotUser != null && isSupportedSosRequesterRole(iotUser.userType);
    _iotSosCoordinator.bindSession(
      iotAllowed ? '${iotUser.id}:${_sessionProvider.sessionVersion}' : null,
      iotAllowed ? iotUser.id : null,
    );
    final boundUserId = _sessionProvider.hasAuthenticatedSession
        ? _sessionProvider.currentUser?.id
        : null;
    final remoteUserId = _sessionProvider.canUseRemoteServices
        ? _sessionProvider.currentUser?.id
        : null;

    if (boundUserId != _boundSessionUserId ||
        _boundSessionVersion != _sessionProvider.sessionVersion) {
      final previousOwner = _boundSessionUserId;
      _boundSessionVersion = _sessionProvider.sessionVersion;
      _shownManagedNotificationIds.clear();
      _sosAlertSound.clearSession();
      _apiClient.cancelBackgroundReads();
      _apiClient.setBackgroundPaused(false);
      _boundSessionUserId = boundUserId;
      if (previousOwner != null) {
        unawaited(
          _safetyCircleRepository.clearOwner(previousOwner).catchError((
            Object _,
          ) {
            // Owner partitioning still prevents access if local cleanup fails.
            debugPrint(
              'Unable to clear the previous Safety Circle display cache.',
            );
          }),
        );
      }
      _mapProvider.clearViewport();
      unawaited(_mapProvider.resetForAccount(userId: boundUserId));
      _commentProvider.reset();
      unawaited(_mapProvider.setCircleLocationsEnabled(false));
      _mapProvider.clearActiveSos();
      _notificationProvider.clearSession();
      _rescueProvider.clearSession();
      _safetyCircleProvider.clearSession();
      _evidenceProvider.bindSession(boundUserId);
      _evidenceAccessProvider.clear();
    }

    _syncSupporterPresence();
    if (remoteUserId == _liveSharingUserId) return;
    _liveSharingUserId = remoteUserId;
    if (remoteUserId == null) {
      unawaited(_deviceNotificationService.stop());
      unawaited(_mapProvider.stopRealtime());
      unawaited(_liveSharing.clearSession());
    } else {
      unawaited(_mapProvider.startRealtime().catchError((_) {}));
      unawaited(_mapProvider.refreshActiveSos());
      unawaited(_liveSharing.restore(remoteUserId));
      unawaited(_notificationProvider.load());
      if (_sessionProvider.currentUser?.userType == 'Supporter') {
        _rescueProvider.startRealtime();
        unawaited(_rescueProvider.load());
      }
      unawaited(_notificationProvider.startRealtime());
      if (const {
        'Customer',
        'Supporter',
      }.contains(_sessionProvider.currentUser?.userType)) {
        unawaited(
          _deviceNotificationService.start(
            (notification) {
              if (notification.type == 'device_login_approval') {
                unawaited(_checkDeviceLoginApproval());
              } else {
                _notificationProvider.receiveExternalNotification(notification);
              }
            },
            onTap: (notification) =>
                unawaited(_openPushNotification(notification)),
          ),
        );
      }
    }
  }

  static bool _hasPushPresentation(String type) => const {
    'normal',
    'emergency',
    'sos_alert',
    'additional_rescue_support',
    'evidence_access_requested',
    'rescue_accepted',
    'support_assignment',
    'rescue_cancelled',
    'additional_rescue_accepted',
    'sos_safe',
    'sos_cancelled',
    'sos_support_continued',
    'sos_completion_confirmation',
    'sos_completion_confirmed',
    'sos_completion_auto_closed',
  }.contains(type);

  Future<void> _openPushNotification(NotificationModel notification) async {
    await WidgetsBinding.instance.endOfFrame;
    if (!mounted || !_sessionProvider.canUseRemoteServices) return;
    if (notification.type == 'device_login_approval') {
      await _checkDeviceLoginApproval();
      return;
    }
    final navigator = _navigatorKey.currentState;
    if (navigator == null) return;
    NotificationDetail? detail;
    try {
      // The server decides whether this user can still see the notification.
      detail = await _notificationProvider.open(notification.id);
    } catch (_) {
      // A console test message or a removed notification has no detail record.
    }
    if (!mounted) return;
    var destination = AppRoutes.notifications;
    if (detail != null && !detail.isExpired) {
      if (detail.type == 'evidence_access_requested') {
        destination = AppRoutes.evidenceAccess;
      } else if (detail.targetType == 'sos_request' &&
          detail.targetId != null &&
          _sessionProvider.currentUser?.userType == 'Supporter') {
        if (detail.type == 'support_assignment') {
          final assignments = navigator.context
              .read<SupportAssignmentProvider>();
          await assignments.load();
          if (assignments.requests.any(
            (item) =>
                item.sosId == detail!.targetId &&
                item.status.toLowerCase() == 'pending',
          )) {
            destination = AppRoutes.rescue;
          }
        } else {
          await _rescueProvider.load();
          if (_rescueProvider.requests.any(
            (item) =>
                item.sosRequestId == detail!.targetId &&
                const {
                  'pending',
                  'active',
                }.contains(item.sosStatus.toLowerCase()),
          )) {
            destination = AppRoutes.rescue;
          }
        }
      } else if (detail.targetType == 'sos_request' &&
          isSupportedSosRequesterRole(_sessionProvider.currentUser?.userType)) {
        destination = AppRoutes.sosTracking;
      }
    }
    if (mounted) navigator.pushNamed(destination);
  }

  void _syncSupporterPresence() {
    final isOnlineSupporter =
        _sessionProvider.canUseRemoteServices &&
        _sessionProvider.currentUser?.userType == 'Supporter' &&
        WidgetsBinding.instance.lifecycleState == AppLifecycleState.resumed;
    if (isOnlineSupporter) {
      unawaited(
        _notificationRealtime.startSupporterPresence().catchError((_) {}),
      );
    } else {
      unawaited(_notificationRealtime.stopSupporterPresence());
    }
  }

  Future<void> _checkDeviceLoginApproval() async {
    final auth = _authProvider.repository;
    if (_checkingDeviceLoginApproval ||
        !mounted ||
        !_sessionProvider.canUseRemoteServices ||
        WidgetsBinding.instance.lifecycleState != AppLifecycleState.resumed ||
        auth is! DeviceLoginRepository) {
      return;
    }
    final devices = auth as DeviceLoginRepository;
    final version = _sessionProvider.sessionVersion;
    _checkingDeviceLoginApproval = true;
    try {
      final pending = await devices.pendingDeviceLogin();
      final context = _navigatorKey.currentContext;
      if (!mounted ||
          context == null ||
          !context.mounted ||
          _sessionProvider.sessionVersion != version ||
          pending == null ||
          pending.id == _lastDeviceLoginPrompt) {
        return;
      }
      _lastDeviceLoginPrompt = pending.id;
      final approved = await showDialog<bool>(
        context: context,
        barrierDismissible: false,
        builder: (dialogContext) => AlertDialog(
          title: const Text('Xác nhận đăng nhập'),
          content: Text(
            'Thiết bị ${pending.deviceName} đang yêu cầu đăng nhập. Đó có phải là bạn không? '
            'Nếu xác nhận, thiết bị này sẽ đăng xuất khi thiết bị mới đăng nhập.',
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(dialogContext, false),
              child: const Text('Không phải tôi'),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(dialogContext, true),
              child: const Text('Có, là tôi'),
            ),
          ],
        ),
      );
      if (approved != null &&
          mounted &&
          _sessionProvider.sessionVersion == version) {
        await devices.decideDeviceLogin(pending.id, approved);
      }
    } catch (_) {
      // Retry a transient connection or decision failure on the next check.
      _lastDeviceLoginPrompt = null;
    } finally {
      _checkingDeviceLoginApproval = false;
    }
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    _iotSosCoordinator.setForeground(state == AppLifecycleState.resumed);
    if (state == AppLifecycleState.resumed) {
      if (_deviceLoginApprovalTimer != null) {
        unawaited(_checkDeviceLoginApproval());
      }
      _syncSupporterPresence();
      if (_sessionProvider.canUseRemoteServices) {
        unawaited(_notificationProvider.load());
        unawaited(_deviceNotificationService.refreshRegistration());
      }
    } else {
      unawaited(_notificationRealtime.stopSupporterPresence());
    }
  }

  void _showManagedNotificationPopup(NotificationModel notification) {
    if (!_shownManagedNotificationIds.add(notification.id)) return;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final context = _navigatorKey.currentContext;
      if (!mounted || context == null) {
        _shownManagedNotificationIds.remove(notification.id);
        return;
      }
      unawaited(
        showManagedNotificationPopup(
          context,
          notification,
          onAcknowledge: () async {
            await _notificationProvider.open(notification.id);
          },
        ),
      );
    });
  }

  void _showEvidenceAccessRequestPopup(NotificationModel notification) {
    if (!_shownManagedNotificationIds.add(notification.id)) return;
    WidgetsBinding.instance.addPostFrameCallback((_) async {
      final context = _navigatorKey.currentContext;
      if (!mounted || context == null) return;
      final loaded = await _evidenceAccessProvider.load();
      if (!mounted || !context.mounted || !loaded) return;
      final matching = _evidenceAccessProvider.requests.where(
        (request) =>
            request.id == notification.targetId && request.status == 'pending',
      );
      if (matching.isEmpty) return;
      final request = matching.first;
      final decision = await showDialog<bool>(
        context: context,
        barrierDismissible: false,
        builder: (dialog) => AlertDialog(
          icon: const Icon(Icons.admin_panel_settings_outlined, size: 48),
          title: const Text('Review Evidence Access'),
          content: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text('Administrator: ${request.adminName}'),
              const SizedBox(height: 8),
              Text('Reason: ${request.reason}'),
              const SizedBox(height: 8),
              Text('Scope: ${request.evidenceIds.length} Evidence item(s)'),
              Text('Permissions: ${request.permissions.join(' + ')}'),
              const Text('Access duration after OTP approval: 15 minutes.'),
            ],
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(dialog, false),
              child: const Text('Reject'),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(dialog, true),
              child: const Text('Approve'),
            ),
          ],
        ),
      );
      if (!mounted || !context.mounted || decision == null) return;
      if (!decision) {
        if (await _evidenceAccessProvider.rejectReview(request.id)) {
          await _notificationProvider.open(notification.id);
        }
        return;
      }
      final issuedOtp = await _evidenceAccessProvider.issueReviewOtp(
        request.id,
      );
      if (issuedOtp == null || !context.mounted) {
        return;
      }
      final otp = await showEvidenceAccessOtpDialog(
        context,
        reason: request.reason,
        issuedOtp: issuedOtp,
      );
      if (otp != null && context.mounted) {
        if (await _evidenceAccessProvider.approveReview(request.id, otp)) {
          await _notificationProvider.open(notification.id);
        }
      }
    });
  }

  void _showSosCompletionConfirmation(NotificationModel notification) {
    if (!_shownManagedNotificationIds.add(notification.id)) return;
    final sosRequestId = notification.targetId;
    if (sosRequestId == null || sosRequestId.isEmpty) {
      _shownManagedNotificationIds.remove(notification.id);
      return;
    }
    WidgetsBinding.instance.addPostFrameCallback((_) async {
      final context = _navigatorKey.currentContext;
      if (!mounted || context == null) {
        _shownManagedNotificationIds.remove(notification.id);
        return;
      }
      try {
        final confirmation = await _sosProvider.loadCompletionConfirmation(
          sosRequestId,
        );
        if (!mounted ||
            !context.mounted ||
            confirmation == null ||
            !confirmation.isPending) {
          return;
        }
        await showSosCompletionConfirmationPopup(
          context,
          confirmation,
          onConfirmed: () async {
            await _sosProvider.confirmCompletion(sosRequestId);
            await _notificationProvider.open(notification.id);
          },
          onNeedsMoreSupport: (reason, description, imagePath) async {
            await _sosProvider.continueSupport(
              sosRequestId,
              reason: reason,
              description: description,
              imagePath: imagePath,
            );
            await _notificationProvider.open(notification.id);
          },
        );
      } catch (error) {
        debugPrint('Unable to open SOS completion confirmation: $error');
        _shownManagedNotificationIds.remove(notification.id);
      }
    });
  }

  @override
  void dispose() {
    _deviceLoginApprovalTimer?.cancel();
    WidgetsBinding.instance.removeObserver(this);
    unawaited(_notificationRealtime.stopSupporterPresence());
    _sessionProvider.removeListener(_syncLiveSharingSession);
    _safetyCircleProvider.dispose();
    _notificationProvider.dispose();
    _rescueProvider.dispose();
    _iotSosCoordinator.dispose();
    _sosProvider.dispose();
    unawaited(_deviceNotificationService.stop());
    unawaited(_sosAlertSound.dispose());
    _evidenceProvider.dispose();
    _evidenceAccessProvider.dispose();
    _commentProvider.dispose();
    _mapProvider.dispose();
    _liveSharing.dispose();
    _apiClient.close();
    _authProvider.dispose();
    _sessionProvider.dispose();
    _connectivityProvider.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return MultiProvider(
      providers: [
        ChangeNotifierProvider.value(value: _connectivityProvider),
        ChangeNotifierProvider.value(value: _sessionProvider),
        ChangeNotifierProvider.value(value: _authProvider),
        ChangeNotifierProvider(
          create: (context) => EkycProvider(
            RemoteEkycRepository(EkycApi(_apiClient)),
            context.read<SessionProvider>(),
          ),
        ),
        ChangeNotifierProvider.value(value: _liveSharing),
        ChangeNotifierProvider.value(value: _safetyCircleProvider),
        ChangeNotifierProvider.value(value: _notificationProvider),
        ChangeNotifierProvider.value(value: _rescueProvider),
        ChangeNotifierProvider(
          create: (_) => CredibilityProvider(
            RemoteCredibilityRepository(CredibilityApiService(_apiClient)),
            realtime: _notificationRealtime,
          ),
        ),
        ChangeNotifierProvider(
          create: (_) => SupporterPerformanceProvider(
            RemoteSupporterPerformanceRepository(
              SupporterPerformanceApi(_apiClient),
            ),
            realtime: _notificationRealtime,
          ),
        ),
        ChangeNotifierProvider(create: (_) => UserProvider()),
        Provider<ReportRepository>(
          create: (_) => ReportRepository(ReportApi(_apiClient)),
        ),
        Provider<ViolationBehaviorRepository>(
          create: (_) => RemoteViolationBehaviorRepository(
            ViolationBehaviorApi(_apiClient),
          ),
        ),
        ChangeNotifierProvider(
          create: (_) => ViolationBehaviorProvider(
            RemoteViolationBehaviorRepository(ViolationBehaviorApi(_apiClient)),
            realtime: _notificationRealtime,
          ),
        ),
        ChangeNotifierProvider(
          create: (_) => PenaltyProvider(
            RemotePenaltyRepository(PenaltyApi(_apiClient)),
            realtime: _notificationRealtime,
          ),
        ),
        ChangeNotifierProvider(
          create: (context) => ContactProvider(
            _contactRepository,
            context.read<SessionProvider>(),
          ),
        ),
        ChangeNotifierProvider.value(value: _evidenceProvider),
        ChangeNotifierProvider.value(value: _evidenceAccessProvider),
        ChangeNotifierProvider.value(value: _mapProvider),
        ChangeNotifierProvider.value(value: _commentProvider),
        ChangeNotifierProvider.value(value: _sosProvider),
        ChangeNotifierProvider(
          create: (context) => SupportAssignmentProvider(
            RemoteSupportAssignmentRepository(SupportAssignmentApi(_apiClient)),
            context.read<SessionProvider>(),
            realtime: _notificationRealtime,
          ),
        ),
        ChangeNotifierProvider(
          create: (context) => SupporterRegistrationProvider(
            RemoteSupporterRegistrationRepository(
              SupporterRegistrationApi(_apiClient),
            ),
            context.read<SessionProvider>(),
            realtime: _notificationRealtime,
          ),
        ),
        ChangeNotifierProxyProvider<SessionProvider, ProfileProvider>(
          create: (context) => ProfileProvider(
            _profileRepository,
            context.read<SessionProvider>(),
            locationService: _locationService,
            realtime: _notificationRealtime,
          ),
          update: (_, session, previous) =>
              previous ??
              ProfileProvider(
                _profileRepository,
                session,
                locationService: _locationService,
                realtime: _notificationRealtime,
              ),
        ),
      ],
      child: MaterialApp(
        navigatorKey: _navigatorKey,
        title: 'Community SOS',
        debugShowCheckedModeBanner: false,
        theme: AppTheme.light,
        home: AuthGate(requireAuthentication: widget.requireAuthentication),
        routes: AppRoutes.routes,
      ),
    );
  }
}
