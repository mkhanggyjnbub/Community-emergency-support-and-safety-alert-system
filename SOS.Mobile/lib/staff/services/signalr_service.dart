import 'package:signalr_netcore/signalr_client.dart';

class SignalRService {
  SignalRService(this._url);

  final String _url;
  HubConnection? _connection;

  Future<void> connect({
    required Future<String> Function() accessToken,
    required void Function(String?) onNotification,
    required void Function() onReconnected,
  }) async {
    if (_connection != null) return;
    final connection = HubConnectionBuilder()
        .withUrl(
          _url,
          options: HttpConnectionOptions(accessTokenFactory: accessToken),
        )
        .withAutomaticReconnect()
        .build();
    _connection = connection;
    connection.on('NotificationReceived', (arguments) {
      final payload = arguments?.firstOrNull;
      onNotification(switch (payload) {
        {'notificationId': final String id} => id,
        _ => null,
      });
    });
    connection.onreconnected(({connectionId}) => onReconnected());
    connection.onclose(({error}) {
      if (identical(_connection, connection)) _connection = null;
    });
    try {
      await connection.start();
    } catch (_) {
      if (identical(_connection, connection)) _connection = null;
    }
  }

  Future<void> stop() async {
    final connection = _connection;
    _connection = null;
    await connection?.stop();
  }
}
