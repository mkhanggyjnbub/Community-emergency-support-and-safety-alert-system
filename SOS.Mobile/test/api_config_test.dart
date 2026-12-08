import 'package:community_emergency_sos/config/api_config.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "WAN requires explicit HTTPS API and hub endpoints": "[UT387-02] ApiConfig_ExplicitHTTPSAPIAndHubEndpoints_RequiresExplicitHTTPSAPIAndHubEndpoints",
  "USB and LAN HTTP configurations remain supported": "[UT387-01] ApiConfig_USBAndLANHTTPConfigurationsRemainSupported_USBAndLANHTTPConfigurationsRemainSupported"
};


void main() {
  testWidgets(
    reportCaseTitle('Android debug uses the forwarded local backend', reportTitles),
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
  test(reportCaseTitle('WAN requires explicit HTTPS API and hub endpoints', reportTitles), () {
    expect(
      () => ApiConfig.validateValues(
        'wan',
        'https://api.example.com/api',
        'https://api.example.com/hubs/safety-alerts',
      ),
      returnsNormally,
    );
    for (final api in [
      '',
      'http://api.example.com/api',
      'https://127.0.0.1/api',
      'https://api.example.com/wrong',
      'https://user:password@api.example.com/api',
      'https://api.example.com/api?x=1',
    ]) {
      expect(
        () => ApiConfig.validateValues(
          'wan',
          api,
          'https://api.example.com/hubs/safety-alerts',
        ),
        throwsStateError,
      );
    }
    expect(
      () => ApiConfig.validateValues('wan', 'https://api.example.com/api', ''),
      throwsStateError,
    );
    expect(
      () => ApiConfig.validateValues(
        'auto',
        'https://api.example.com/api',
        'http://api.example.com/hubs/safety-alerts',
      ),
      throwsStateError,
    );
  });
  test(reportCaseTitle('USB and LAN HTTP configurations remain supported', reportTitles), () {
    expect(
      () => ApiConfig.validateValues(
        'usb',
        'http://127.0.0.1:5080/api',
        'http://127.0.0.1:5080/hubs/safety-alerts',
      ),
      returnsNormally,
    );
    expect(
      () => ApiConfig.validateValues(
        'lan',
        'http://192.168.1.10:5080/api',
        'http://192.168.1.10:5080/hubs/safety-alerts',
      ),
      returnsNormally,
    );
    expect(() => ApiConfig.validateValues('auto', '', ''), returnsNormally);
    expect(() => ApiConfig.validateValues('invalid', '', ''), throwsStateError);
  });
}
