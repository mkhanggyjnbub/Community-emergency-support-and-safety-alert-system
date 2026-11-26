import 'dart:async';

import 'package:signalr_netcore/signalr_client.dart';

import '../config/api_config.dart';

typedef RealtimeHandler = void Function(List<Object?>? arguments);
typedef RealtimeSubscription = void Function();

class SignalRService {
  SignalRService({Future<String?> Function()? accessTokenProvider})
    : _accessTokenProvider = accessTokenProvider;

  final Future<String?> Function()? _accessTokenProvider;
  HubConnection? _connection;
  Future<void>? _connectFuture;
  final Map<String, Set<RealtimeHandler>> _domainHandlers = {};
  final Set<String> _boundDomainEvents = {};
  final Set<void Function()> _domainReconnectHandlers = {};
  bool _domainReconnectBound = false;
  bool _presenceReconnectBound = false;
  bool _presenceActive = false;
  Timer? _presenceTimer;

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

  RealtimeSubscription onCredibilityChanged(RealtimeHandler handler) =>
      _subscribeDomainEvent('CredibilityChanged', handler);

  RealtimeSubscription onSupporterRegistrationChanged(
    RealtimeHandler handler,
  ) => _subscribeDomainEvent('SupporterRegistrationChanged', handler);

  RealtimeSubscription onSupportPointsChanged(RealtimeHandler handler) =>
      _subscribeDomainEvent('SupportPointsChanged', handler);

  RealtimeSubscription onSupporterLifecycleChanged(RealtimeHandler handler) =>
      _subscribeDomainEvent('SupporterLifecycleChanged', handler);

  RealtimeSubscription onSupporterPerformanceChanged(RealtimeHandler handler) =>
      _subscribeDomainEvent('SupporterPerformanceChanged', handler);

  RealtimeSubscription onRestoreRequestChanged(RealtimeHandler handler) =>
      _subscribeDomainEvent('RestoreRequestChanged', handler);

  RealtimeSubscription onViolationCatalogChanged(RealtimeHandler handler) =>
      _subscribeDomainEvent('ViolationCatalogChanged', handler);

  RealtimeSubscription onPenaltyCatalogChanged(RealtimeHandler handler) =>
      _subscribeDomainEvent('PenaltyCatalogChanged', handler);

  RealtimeSubscription subscribeNotifications(RealtimeHandler handler) =>
      _subscribeDomainEvent('NotificationReceived', handler);

  RealtimeSubscription subscribeRescueUpdates(RealtimeHandler handler) =>
      _subscribeDomainEvent('RescueStatusChanged', handler);

  RealtimeSubscription onDomainReconnected(void Function() handler) {
    _domainReconnectHandlers.add(handler);
    if (!_domainReconnectBound) {
      _domainReconnectBound = true;
      connection.onreconnected(({connectionId}) {
        final listeners = List<void Function()>.of(_domainReconnectHandlers);
        for (final listener in listeners) {
          listener();
        }
      });
    }
    return () => _domainReconnectHandlers.remove(handler);
  }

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

  Future<void> startSupporterPresence({
    Duration heartbeatInterval = const Duration(seconds: 30),
  }) async {
    _presenceActive = true;
    if (!_presenceReconnectBound) {
      _presenceReconnectBound = true;
      connection.onreconnected(({connectionId}) {
        if (_presenceActive) unawaited(_sendSupporterHeartbeat());
      });
    }
    await connect();
    await _sendSupporterHeartbeat();
    _presenceTimer?.cancel();
    _presenceTimer = Timer.periodic(
      heartbeatInterval,
      (_) => unawaited(_sendSupporterHeartbeat()),
    );
  }

  Future<void> stopSupporterPresence({bool markInactive = true}) async {
    final wasActive = _presenceActive;
    _presenceActive = false;
    _presenceTimer?.cancel();
    _presenceTimer = null;
    if (!markInactive ||
        !wasActive ||
        connection.state != HubConnectionState.Connected) {
      return;
    }
    try {
      await connection.invoke('SupporterInactive');
    } catch (_) {
      // The 90-second server lease remains the authoritative fallback.
    }
  }

  Future<void> _sendSupporterHeartbeat() async {
    if (!_presenceActive || connection.state != HubConnectionState.Connected) {
      return;
    }
    try {
      await connection.invoke('SupporterHeartbeat');
    } catch (_) {
      // Reconnect and the server-side TTL will reconcile reachability.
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
    await stopSupporterPresence();
    await _connection?.stop();
  }

  RealtimeSubscription _subscribeDomainEvent(
    String eventName,
    RealtimeHandler handler,
  ) {
    final handlers = _domainHandlers.putIfAbsent(
      eventName,
      () => <RealtimeHandler>{},
    );
    handlers.add(handler);
    if (_boundDomainEvents.add(eventName)) {
      connection.on(eventName, (arguments) {
        final listeners = List<RealtimeHandler>.of(
          _domainHandlers[eventName] ?? const <RealtimeHandler>{},
        );
        for (final listener in listeners) {
          listener(arguments);
        }
      });
    }
    return () => _domainHandlers[eventName]?.remove(handler);
  }
}
