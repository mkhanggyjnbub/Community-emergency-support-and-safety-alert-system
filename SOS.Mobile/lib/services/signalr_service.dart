import 'package:signalr_netcore/signalr_client.dart';

import '../config/api_config.dart';

typedef RealtimeHandler = void Function(List<Object?>? arguments);

class SignalRService {
  HubConnection? _connection;

  HubConnection get connection => _connection ??= HubConnectionBuilder()
      .withUrl(ApiConfig.signalRHubUrl)
      .withAutomaticReconnect()
      .build();

  void onSosStatus(RealtimeHandler handler) =>
      connection.on('SosUpdated', handler);

  void onRescueUpdate(RealtimeHandler handler) =>
      connection.on('RescueStatusChanged', handler);

  void onChatMessage(RealtimeHandler handler) =>
      connection.on('ChatMessageReceived', handler);

  void onLiveLocation(RealtimeHandler handler) =>
      connection.on('LiveLocationUpdated', handler);

  Future<void> connect() async {
    await connection.start();
  }

  Future<void> disconnect() async {
    await _connection?.stop();
  }
}
