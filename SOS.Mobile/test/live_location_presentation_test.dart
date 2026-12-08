import 'package:community_emergency_sos/models/safety_circle_model.dart';
import 'package:community_emergency_sos/utils/live_location_presentation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "live status requires both freshness and realtime connectivity": "[UT519-02] LiveLocationFormatting_BothFreshnessAndRealtimeConnectivity_RequiresBothFreshnessAndRealtimeConnectivity",
  "formats last update as friendly relative time": "[UT519-01] LiveLocationFormatting_AsFriendlyRelativeTime_UpdateAsFriendlyRelativeTime"
};


void main() {
  final now = DateTime.utc(2026, 11, 4, 12);
  final location = CircleLiveLocation(
    circleId: 'circle',
    userId: 'member',
    name: 'Member',
    latitude: 10.77,
    longitude: 106.70,
    capturedAt: now.subtract(const Duration(seconds: 15)),
    freshUntil: now.add(const Duration(seconds: 15)),
  );

  test(reportCaseTitle('live status requires both freshness and realtime connectivity', reportTitles), () {
    expect(isLiveLocation(location, now: now), isTrue);
    expect(
      isLiveLocation(location, now: now, realtimeConnected: false),
      isFalse,
    );
    expect(
      isLiveLocation(location, now: now.add(const Duration(seconds: 16))),
      isFalse,
    );
  });

  test(reportCaseTitle('formats last update as friendly relative time', reportTitles), () {
    expect(
      formatLiveLocationAge(location.capturedAt, now: now),
      '15 seconds ago',
    );
    expect(
      formatLiveLocationAge(now.subtract(const Duration(minutes: 2)), now: now),
      '2 minutes ago',
    );
    expect(
      formatLiveLocationAge(now.subtract(const Duration(hours: 1)), now: now),
      '1 hour ago',
    );
  });
}
