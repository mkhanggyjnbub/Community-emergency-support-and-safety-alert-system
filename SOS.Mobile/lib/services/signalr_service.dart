import 'package:signalr_netcore/signalr_client.dart';

import '../config/api_config.dart';

typedef RealtimeHandler = void Function(List<Object?>? arguments);

class SignalRService {
  SignalRService({Future<String?> Function()? accessTokenProvider})
    : _accessTokenProvider = accessTokenProvider;

  final Future<String?> Function()? _accessTokenProvider;
  HubConnection? _connection;

  HubConnection get connection => _connection ??= HubConnectionBuilder()
      .withUrl(
        ApiConfig.signalRHubUrl,
        options: HttpConnectionOptions(
          accessTokenFactory: () async =>
              await _accessTokenProvider?.call() ?? '',
        ),
      )
      .withAutomaticReconnect()
      .build();

  void onSosStatus(RealtimeHandler handler) =>
      connection.on('SosUpdated', handler);

  void onRescueUpdate(RealtimeHandler handler) =>
      connection.on('RescueStatusChanged', handler);

  void onChatMessage(RealtimeHandler handler) =>
      connection.on('ChatMessageReceived', handler);

  void onNotification(RealtimeHandler handler) =>
      connection.on('NotificationReceived', handler);

  void onLiveLocation(RealtimeHandler handler) =>
      connection.on('LocationUpdated', handler);

  void onLocationStarted(RealtimeHandler handler) =>
      connection.on('LocationSharingStarted', handler);

  void onLocationStopped(RealtimeHandler handler) =>
      connection.on('LocationSharingStopped', handler);

  void onLocationAccessRevoked(RealtimeHandler handler) =>
      connection.on('LocationAccessRevoked', handler);

  void onCheckpointChanged(RealtimeHandler handler) =>
      connection.on('CheckpointChanged', handler);

  void onDangerousRouteChanged(RealtimeHandler handler) =>
      connection.on('DangerousRouteChanged', handler);

  void onDangerZoneChanged(RealtimeHandler handler) =>
      connection.on('DangerZoneChanged', handler);

  Future<void> connect() async {
    await connection.start();
  }

  Future<void> disconnect() async {
    await _connection?.stop();
  }
}
