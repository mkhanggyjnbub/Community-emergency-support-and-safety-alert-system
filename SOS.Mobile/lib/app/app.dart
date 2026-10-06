import 'package:connectivity_plus/connectivity_plus.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../constants/storage_constants.dart';
import '../data/local/dao/sos_dao.dart';
import '../data/local/database.dart';
import '../data/remote/api_client.dart';
import '../data/remote/sos_api.dart';
import '../data/repositories/local_first_sos_repository.dart';
import '../providers/auth_provider.dart';
import '../providers/connectivity_provider.dart';
import '../providers/credibility_provider.dart';
import '../providers/location_provider.dart';
import '../providers/map_provider.dart';
import '../providers/notification_provider.dart';
import '../providers/rescue_provider.dart';
import '../providers/sos_provider.dart';
import '../providers/user_provider.dart';
import '../services/location_service.dart';
import '../services/storage_service.dart';
import 'routes.dart';
import 'theme.dart';

class SosApp extends StatelessWidget {
  const SosApp({super.key, this.enableConnectivitySync = true});

  final bool enableConnectivitySync;

  @override
  Widget build(BuildContext context) {
    final storageService = StorageService();
    final locationService = LocationService();
    final connectivity = Connectivity();
    final sosRepository = LocalFirstSosRepository(
      SosDao(LocalDatabase.shared),
      SosApi(
        ApiClient(
          accessTokenProvider: () =>
              storageService.readString(StorageConstants.accessTokenKey),
        ),
      ),
      storageService,
    );

    return MultiProvider(
      providers: [
        ChangeNotifierProvider(create: (_) => AuthProvider()),
        ChangeNotifierProvider(create: (_) => CredibilityProvider()),
        ChangeNotifierProvider(create: (_) => UserProvider()),
        ChangeNotifierProvider(
          create: (_) => SosProvider(
            sosRepository,
            storageService,
            locationService,
            enableConnectivitySync ? connectivity : null,
          ),
        ),
        ChangeNotifierProvider(create: (_) => RescueProvider()),
        ChangeNotifierProvider(create: (_) => MapProvider()),
        ChangeNotifierProvider(create: (_) => NotificationProvider()),
        ChangeNotifierProvider(
          create: (_) => LocationProvider(service: locationService),
        ),
        ChangeNotifierProvider(
          create: (_) => ConnectivityProvider(connectivity: connectivity),
        ),
      ],
      child: MaterialApp(
        title: 'Community SOS',
        debugShowCheckedModeBanner: false,
        theme: AppTheme.light,
        initialRoute: AppRoutes.home,
        routes: AppRoutes.routes,
      ),
    );
  }
}
