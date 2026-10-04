import 'dart:async';

import 'package:connectivity_plus/connectivity_plus.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../data/local/dao/sos_dao.dart';
import '../data/local/dao/evidence_dao.dart';
import '../data/local/dao/contact_dao.dart';
import '../data/local/database.dart';
import '../data/local/evidence_file_outbox.dart';
import '../data/local/evidence_access_cache.dart';
import '../data/remote/api_client.dart';
import '../data/remote/auth_api.dart';
import '../data/remote/evidence_api.dart';
import '../data/remote/contact_api.dart';
import '../data/remote/map_api.dart';
import '../data/remote/profile_api.dart';
import '../data/remote/sos_api.dart';
import '../data/repositories/cached_contact_repository.dart';
import '../data/repositories/connectivity_repository.dart';
import '../data/repositories/local_first_sos_repository.dart';
import '../data/repositories/local_first_evidence_repository.dart';
import '../data/repositories/map_repository.dart';
import '../data/repositories/remote_auth_repository.dart';
import '../data/repositories/session_repository.dart';
import '../data/repositories/profile_repository.dart';
import '../providers/auth_provider.dart';
import '../providers/evidence_provider.dart';
import '../providers/map_provider.dart';
import '../providers/contact_provider.dart';
import '../providers/connectivity_provider.dart';
import '../providers/profile_provider.dart';
import '../providers/session_provider.dart';
import '../providers/sos_provider.dart';
import '../presentation/screens/auth/auth_gate.dart';
import '../services/location_service.dart';
import '../services/emergency_communication_service.dart';
import '../services/emergency_contact_dispatcher.dart';
import '../services/secure_storage_service.dart';
import '../services/sos_evidence_recorder.dart';
import '../services/storage_service.dart';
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

class _SosAppState extends State<SosApp> {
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
  late final RemoteMapRepository _mapRepository;
  late final RemoteProfileRepository _profileRepository;
  late final CachedContactRepository _contactRepository;
  late final EmergencyCommunicationGateway _emergencyCommunication;
  late final EmergencyContactDispatcher _emergencyContactDispatcher;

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
    );
    _sessionProvider = SessionProvider(
      LocalSessionRepository(
        storageService: _storageService,
        secureStorageService: _secureStorageService,
      ),
    );
    _authProvider = AuthProvider(
      repository: RemoteAuthRepository(AuthApi(_apiClient)),
      sessionProvider: _sessionProvider,
    );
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
    _mapRepository = RemoteMapRepository(MapApi(_apiClient));
    _profileRepository = RemoteProfileRepository(ProfileApi(_apiClient));
    _contactRepository = CachedContactRepository(
      ContactDao(LocalDatabase.shared),
      ContactApi(_apiClient),
    );
    _emergencyCommunication = const AndroidEmergencyCommunicationService();
    _emergencyContactDispatcher = DeviceEmergencyContactDispatcher(
      _contactRepository,
      _emergencyCommunication,
    );
  }

  @override
  void dispose() {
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
          create: (context) => ContactProvider(
            _contactRepository,
            context.read<SessionProvider>(),
            _emergencyCommunication,
          ),
        ),
        ChangeNotifierProvider(
          create: (_) =>
              EvidenceProvider(_evidenceRepository, _connectivityProvider),
        ),
        ChangeNotifierProvider(create: (_) => MapProvider(_mapRepository)),
        ChangeNotifierProvider(
          create: (_) => SosProvider(
            _sosRepository,
            _locationService,
            widget.enableConnectivitySync ? _connectivity : null,
            LocalSosEvidenceRecorder(_evidenceRepository),
            _emergencyContactDispatcher,
          ),
        ),
        ChangeNotifierProxyProvider<SessionProvider, ProfileProvider>(
          create: (context) => ProfileProvider(
            _profileRepository,
            context.read<SessionProvider>(),
          ),
          update: (_, session, previous) =>
              previous ?? ProfileProvider(_profileRepository, session),
        ),
      ],
      child: MaterialApp(
        title: 'Community SOS',
        debugShowCheckedModeBanner: false,
        theme: AppTheme.light,
        home: AuthGate(requireAuthentication: widget.requireAuthentication),
        routes: AppRoutes.routes,
      ),
    );
  }
}
