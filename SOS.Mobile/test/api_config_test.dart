import 'package:community_emergency_sos/config/api_config.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets(
    'Android debug uses the forwarded local backend',
    (tester) async {
      const apiOverride = String.fromEnvironment('API_BASE_URL');
      const hubOverride = String.fromEnvironment('SIGNALR_HUB_URL');
      const lanHost = String.fromEnvironment('LAN_HOST');
      final host = lanHost.isEmpty ? '127.0.0.1' : lanHost;
      expect(
        ApiConfig.baseUrl,
        apiOverride.isEmpty ? 'http://$host:5080/api' : apiOverride,
      );
      expect(
        ApiConfig.signalRHubUrl,
        hubOverride.isEmpty
            ? 'http://$host:5080/hubs/safety-alerts'
            : hubOverride,
      );
    },
    variant: TargetPlatformVariant.only(TargetPlatform.android),
  );
}
