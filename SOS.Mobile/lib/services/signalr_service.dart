import 'package:signalr_netcore/signalr_client.dart';

import '../config/api_config.dart';

typedef RealtimeHandler = void Function(List<Object?>? arguments);

class SignalRService {
  SignalRService({Future<String?> Function()? accessTokenProvider})
    : _accessTokenProvider = accessTokenProvider;

  final Future<String?> Function()? _accessTokenProvider;
  HubConnection? _connection;
  Future<void>? _connectFuture;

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

  void onCommentCreated(RealtimeHandler handler) =>
      connection.on('CommentCreated', handler);

  void onCommentDeleted(RealtimeHandler handler) =>
      connection.on('CommentDeleted', handler);

  void onReconnected(void Function() handler) =>
      connection.onreconnected(({connectionId}) => handler());

  void onReconnecting(void Function() handler) =>
      connection.onreconnecting(({error}) => handler());

  void onClosed(void Function() handler) =>
      connection.onclose(({error}) => handler());

  Future<void> connect() async {
    if (connection.state == HubConnectionState.Connected ||
        connection.state == HubConnectionState.Reconnecting) {
      return;
    }
    final pendingConnection = _connectFuture;
    if (pendingConnection != null) {
      await pendingConnection;
      return;
    }
    final startFuture = connection.start();
    if (startFuture == null) return;
    _connectFuture = startFuture;
    try {
      await startFuture;
    } finally {
      if (identical(_connectFuture, startFuture)) _connectFuture = null;
    }
  }

  Future<void> joinCommentGroup(String targetType, String targetId) async {
    await connect();
    await connection.invoke(
      'JoinCommentGroup',
      args: <Object>[targetType, targetId],
    );
  }

  Future<void> leaveCommentGroup(String targetType, String targetId) async {
    if (connection.state != HubConnectionState.Connected) return;
    await connection.invoke(
      'LeaveCommentGroup',
      args: <Object>[targetType, targetId],
    );
  }

  Future<void> disconnect() async {
    await _connection?.stop();
  }
}
