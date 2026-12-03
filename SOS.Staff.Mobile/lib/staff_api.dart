import 'dart:async';
import 'dart:convert';

import 'package:http/http.dart' as http;

class StaffSession {
  const StaffSession({
    required this.id,
    required this.name,
    required this.role,
    required this.accessToken,
    required this.refreshToken,
  });

  factory StaffSession.fromJson(Map<String, dynamic> json) {
    if (json['loginType'] != 'STAFF') {
      throw const StaffApiError('Sign in with a staff account.');
    }
    return StaffSession(
      id: json['userId'] as String,
      name: json['fullName'] as String,
      role: json['role'] as String,
      accessToken: json['token'] as String,
      refreshToken: json['refreshToken'] as String,
    );
  }

  final String id;
  final String name;
  final String role;
  final String accessToken;
  final String refreshToken;

  Map<String, String> toJson() => {
    'loginType': 'STAFF',
    'userId': id,
    'fullName': name,
    'role': role,
    'token': accessToken,
    'refreshToken': refreshToken,
  };
}

class StaffNotification {
  StaffNotification.fromJson(Map<String, dynamic> json)
    : id = json['notificationId'] as String,
      title = json['title'] as String,
      body = (json['content'] ?? json['summary'] ?? '').toString(),
      sender = (json['senderName'] ?? 'Community SOS').toString(),
      receivedAt = DateTime.parse(
        (json['receivedAt'] ?? json['createdAt']) as String,
      ).toLocal(),
      isRead = json['isRead'] == true;

  final String id;
  final String title;
  final String body;
  final String sender;
  final DateTime receivedAt;
  final bool isRead;
}

class StaffApiError implements Exception {
  const StaffApiError(this.message, [this.status]);

  final String message;
  final int? status;
}

class StaffApi {
  StaffApi({http.Client? client, String baseUrl = _configuredBaseUrl})
    : _client = client ?? http.Client(),
      _baseUrl = Uri.parse(baseUrl.replaceFirst(RegExp(r'/+$'), ''));

  static const _configuredBaseUrl = String.fromEnvironment(
    'API_BASE_URL',
    defaultValue: 'https://sos-api-4v5z.onrender.com/api',
  );

  final Uri _baseUrl;
  final http.Client _client;

  String get hubUrl => _baseUrl.replace(path: '/hubs/safety-alerts').toString();

  Future<StaffSession> login({
    required String email,
    required String password,
    required String platform,
    required String deviceIdentifier,
  }) => _login(
    'auth/login',
    platform: platform,
    deviceIdentifier: deviceIdentifier,
    credentials: {'username': email, 'password': password},
  );

  Future<StaffSession> loginWithGoogle({
    required String idToken,
    required String platform,
    required String deviceIdentifier,
    String existingPassword = '',
  }) => _login(
    'auth/google',
    platform: platform,
    deviceIdentifier: deviceIdentifier,
    credentials: {
      'idToken': idToken,
      if (existingPassword.isNotEmpty) 'existingPassword': existingPassword,
    },
  );

  Future<StaffSession> _login(
    String path, {
    required String platform,
    required String deviceIdentifier,
    required Map<String, String> credentials,
  }) async => StaffSession.fromJson(
    _data(
      await _send(
        'POST',
        path,
        body: {
          ...credentials,
          'deviceIdentifier': deviceIdentifier,
          'deviceName': 'Community SOS Staff',
          'platform': platform,
          'loginType': 'STAFF',
        },
      ),
    ),
  );

  Future<StaffSession> refresh(StaffSession session) async {
    final updated = StaffSession.fromJson(
      _data(
        await _send(
          'POST',
          'auth/refresh',
          body: {'refreshToken': session.refreshToken},
        ),
      ),
    );
    if (updated.id != session.id) {
      throw const StaffApiError('Sign in again to continue.', 401);
    }
    return updated;
  }

  Future<void> logout(StaffSession session) async {
    await _send('POST', 'auth/logout', session: session);
  }

  Future<void> validateSession(StaffSession session) async {
    final data = _data(await _send('GET', 'auth/session', session: session));
    if (data['loginType'] != 'STAFF' || data['userId'] != session.id) {
      throw const StaffApiError('Your staff session has expired.', 401);
    }
  }

  Future<List<StaffNotification>> listNotifications(
    StaffSession session,
  ) async {
    final items = await _send('GET', 'notifications', session: session) as List;
    return [
      for (final item in items)
        StaffNotification.fromJson(item as Map<String, dynamic>),
    ];
  }

  Future<StaffNotification> getNotification(
    StaffSession session,
    String id,
  ) async => StaffNotification.fromJson(
    await _send(
      'GET',
      'notifications/${Uri.encodeComponent(id)}',
      session: session,
    ) as Map<String, dynamic>,
  );

  Future<void> registerPushToken(StaffSession session, String token) async {
    await _send(
      'PUT',
      'notifications/push-token',
      session: session,
      body: {'token': token},
    );
  }

  Map<String, dynamic> _data(Object? json) =>
      (json as Map<String, dynamic>)['data'] as Map<String, dynamic>;

  Future<Object?> _send(
    String method,
    String path, {
    StaffSession? session,
    Map<String, String>? body,
  }) async {
    final request =
        http.Request(method, _baseUrl.replace(path: '${_baseUrl.path}/$path'))
          ..followRedirects = false
          ..headers['Accept'] = 'application/json';
    if (session != null) {
      request.headers['Authorization'] = 'Bearer ${session.accessToken}';
    }
    if (body != null) {
      request.headers['Content-Type'] = 'application/json';
      request.body = jsonEncode(body);
    }

    try {
      final response = await _client
          .send(request)
          .then(http.Response.fromStream)
          .timeout(const Duration(seconds: 20));
      if (response.statusCode < 200 || response.statusCode >= 300) {
        throw StaffApiError(switch (response.statusCode) {
          401 when path == 'auth/login' =>
            'Check your staff email and password.',
          401 when path == 'auth/google' =>
            'Use a Google account associated with your Staff account.',
          401 => 'Your staff session has expired.',
          403 => 'This account cannot access the staff app.',
          404 => 'This item is no longer available.',
          409 when path == 'auth/google' => 'Use the linked Google account, or enter your existing Staff password to link it.',
          429 => 'Too many requests. Try again in a moment.',
          _ => 'The server could not complete the request.',
        }, response.statusCode);
      }
      return response.bodyBytes.isEmpty
          ? null
          : jsonDecode(utf8.decode(response.bodyBytes));
    } on TimeoutException {
      throw const StaffApiError('The server took too long to respond.');
    } on http.ClientException {
      throw const StaffApiError('Could not connect to Community SOS.');
    }
  }

  void close() => _client.close();
}
