abstract final class AppUserCacheTable {
  static const name = 'app_user_cache';
  static const userId = 'user_id';
  static const fullName = 'full_name';
  static const email = 'email';
  static const phoneNumber = 'phone_number';
  static const isEkycVerified = 'is_ekyc_verified';
  static const avatarUrl = 'avatar_url';
  static const userType = 'user_type';
  static const credibilityScore = 'credibility_score';
  static const connectionCode = 'connection_code';
  static const createdAt = 'created_at';
  static const supporterStatus = 'supporter_status';
  static const isAvailableForSupport = 'is_available_for_support';
  static const contentTemplate = 'content_template';
  static const countdownSeconds = 'countdown_seconds';
  static const autoRecordEvidence = 'auto_record_evidence';
  static const notifyContacts = 'notify_contacts';
  static const notifySafetyCircle = 'notify_safety_circle';
  static const useContactSettings = 'use_contact_settings';
  static const sosSettingsUpdatedAt = 'sos_settings_updated_at';
  static const updatedAt = 'updated_at';
  static const cacheFetchedAt = 'cache_fetched_at';
}

abstract final class ContactCacheTable {
  static const name = 'contact_cache';
  static const contactId = 'contact_id';
  static const ownerUserId = 'owner_user_id';
  static const linkedUserId = 'linked_user_id';
  static const contactName = 'contact_name';
  static const phoneNumber = 'phone_number';
  static const email = 'email';
  static const notifyOnSos = 'notify_on_sos';
  static const smsEnabled = 'sms_enabled';
  static const callEnabled = 'call_enabled';
  static const shareLocation = 'share_location';
  static const priorityOrder = 'priority_order';
  static const updatedAt = 'updated_at';
  static const cacheFetchedAt = 'cache_fetched_at';
}

abstract final class ContactCacheStateTable {
  static const name = 'contact_cache_state';
  static const ownerUserId = 'owner_user_id';
  static const fetchedAt = 'fetched_at';
  static const smsContent = 'sms_content';
  static const settingsUpdatedAt = 'settings_updated_at';
  static const pendingSync = 'pending_sync';
}

abstract final class SafetyCircleCacheTable {
  static const name = 'safety_circle_cache';
  static const circleId = 'circle_id';
  static const ownerUserId = 'owner_user_id';
  static const circleName = 'circle_name';
  static const createdAt = 'created_at';
  static const updatedAt = 'updated_at';
  static const cacheFetchedAt = 'cache_fetched_at';
}

abstract final class SafetyCircleMemberCacheTable {
  static const name = 'safety_circle_member_cache';
  static const circleMemberId = 'circle_member_id';
  static const circleId = 'circle_id';
  static const memberUserId = 'member_user_id';
  static const evocativeName = 'evocative_name';
  static const status = 'status';
  static const locationSharingConsent = 'location_sharing_consent';
  static const invitedAt = 'invited_at';
  static const joinedAt = 'joined_at';
  static const updatedAt = 'updated_at';
  static const cacheFetchedAt = 'cache_fetched_at';
}

abstract final class SosShortcutCacheTable {
  static const name = 'sos_shortcut_cache';
  static const shortcutId = 'shortcut_id';
  static const ownerUserId = 'owner_user_id';
  static const shortcutName = 'shortcut_name';
  static const shortcutType = 'shortcut_type';
  static const slotIndex = 'slot_index';
  static const sosMessageTemplate = 'sos_message_template';
  static const countdownSeconds = 'countdown_seconds';
  static const autoRecordEvidence = 'auto_record_evidence';
  static const notifyContacts = 'notify_contacts';
  static const notifySafetyCircle = 'notify_safety_circle';
  static const useContactSettings = 'use_contact_settings';
  static const isEnabled = 'is_enabled';
  static const updatedAt = 'updated_at';
  static const cacheFetchedAt = 'cache_fetched_at';
}

abstract final class CheckpointCacheTable {
  static const name = 'checkpoint_cache';
  static const checkpointId = 'checkpoint_id';
  static const nameColumn = 'name';
  static const description = 'description';
  static const latitude = 'latitude';
  static const longitude = 'longitude';
  static const riskLevel = 'risk_level';
  static const status = 'status';
  static const updatedAt = 'updated_at';
  static const cacheFetchedAt = 'cache_fetched_at';
  static const expiresAt = 'expires_at';
}

abstract final class DangerZoneCacheTable {
  static const name = 'danger_zone_cache';
  static const zoneId = 'zone_id';
  static const zoneName = 'zone_name';
  static const description = 'description';
  static const geometryGeoJson = 'geometry_geojson';
  static const riskLevel = 'risk_level';
  static const status = 'status';
  static const updatedAt = 'updated_at';
  static const cacheFetchedAt = 'cache_fetched_at';
  static const expiresAt = 'expires_at';
}

abstract final class RouteCacheTable {
  static const name = 'route_cache';
  static const routeId = 'route_id';
  static const routeName = 'route_name';
  static const description = 'description';
  static const routeGeometryGeoJson = 'route_geometry_geojson';
  static const riskLevel = 'risk_level';
  static const status = 'status';
  static const updatedAt = 'updated_at';
  static const cacheFetchedAt = 'cache_fetched_at';
  static const expiresAt = 'expires_at';
}

abstract final class NotificationCacheTable {
  static const name = 'notification_cache';
  static const recipientId = 'recipient_id';
  static const notificationId = 'notification_id';
  static const userId = 'user_id';
  static const title = 'title';
  static const content = 'content';
  static const notificationType = 'notification_type';
  static const isRead = 'is_read';
  static const createdAt = 'created_at';
  static const updatedAt = 'updated_at';
  static const expiresAt = 'expires_at';
  static const cacheFetchedAt = 'cache_fetched_at';
}

abstract final class DangerAlertStateTable {
  static const name = 'danger_alert_state';
  static const ownerUserId = 'owner_user_id';
  static const targetType = 'target_type';
  static const targetId = 'target_id';
  static const riskLevel = 'risk_level';
  static const acknowledgedAt = 'acknowledged_at';
}

abstract final class LocalLocationQueueTable {
  static const name = 'local_location_queue';
  static const locationId = 'location_id';
  static const localSosId = 'local_sos_id';
  static const sequenceNo = 'sequence_no';
  static const latitude = 'latitude';
  static const longitude = 'longitude';
  static const accuracyMeters = 'accuracy_meters';
  static const capturedAt = 'captured_at';
  static const syncStatus = 'sync_status';
  static const attemptCount = 'attempt_count';
  static const lastAttemptAt = 'last_attempt_at';
  static const serverAcknowledgedAt = 'server_acknowledged_at';
  static const lastErrorCode = 'last_error_code';
}

abstract final class LocalEvidenceTable {
  static const name = 'local_evidence';
  static const localEvidenceId = 'local_evidence_id';
  static const serverEvidenceId = 'server_evidence_id';
  static const evidenceGroupId = 'evidence_group_id';
  static const ownerUserId = 'owner_user_id';
  static const localSosId = 'local_sos_id';
  static const sosRequestId = 'sos_request_id';
  static const operation = 'operation';
  static const evidenceTitle = 'evidence_title';
  static const description = 'description';
  static const localFilePath = 'local_file_path';
  static const fileUrl = 'file_url';
  static const mediaType = 'media_type';
  static const fileSizeBytes = 'file_size_bytes';
  static const capturedAt = 'captured_at';
  static const versionNumber = 'version_number';
  static const versionStatus = 'version_status';
  static const sourceType = 'source_type';
  static const syncStatus = 'sync_status';
  static const lastError = 'last_error';
  static const createdAt = 'created_at';
}

abstract final class LocalEvidenceAttachmentTable {
  static const name = 'local_evidence_attachment';
  static const localAttachmentId = 'local_attachment_id';
  static const localEvidenceId = 'local_evidence_id';
  static const mediaType = 'media_type';
  static const localFilePath = 'local_file_path';
  static const fileUrl = 'file_url';
  static const fileSizeBytes = 'file_size_bytes';
  static const capturedAt = 'captured_at';
  static const sortOrder = 'sort_order';
  static const createdAt = 'created_at';
}

abstract final class LocalSosRequestTable {
  static const name = 'local_sos_request';

  static const localSosId = 'local_sos_id';
  static const ownerUserId = 'owner_user_id';
  static const serverSosId = 'server_sos_id';
  static const shortcutId = 'shortcut_id';
  static const sosMessage = 'sos_message';
  static const settingsSnapshotJson = 'settings_snapshot_json';
  static const latitude = 'latitude';
  static const longitude = 'longitude';
  static const accuracyMeters = 'accuracy_meters';
  static const locationCapturedAt = 'location_captured_at';
  static const dangerLevel = 'danger_level';
  static const createdAt = 'created_at';
  static const lifecycleState = 'lifecycle_state';
}

abstract final class SyncQueueTable {
  static const name = 'sync_queue';

  static const syncId = 'sync_id';
  static const entityType = 'entity_type';
  static const entityId = 'entity_id';
  static const operation = 'operation';
  static const payloadJson = 'payload_json';
  static const status = 'status';
  static const attemptCount = 'attempt_count';
  static const nextAttemptAt = 'next_attempt_at';
  static const lastAttemptAt = 'last_attempt_at';
  static const completedAt = 'completed_at';
  static const lastErrorCode = 'last_error_code';
  static const lastErrorMessage = 'last_error_message';
  static const createdAt = 'created_at';
}

abstract final class LocalTableNames {
  static const all = <String>[
    AppUserCacheTable.name,
    ContactCacheTable.name,
    ContactCacheStateTable.name,
    SafetyCircleCacheTable.name,
    'safety_circle_snapshot_cache',
    SafetyCircleMemberCacheTable.name,
    SosShortcutCacheTable.name,
    CheckpointCacheTable.name,
    DangerZoneCacheTable.name,
    RouteCacheTable.name,
    NotificationCacheTable.name,
    DangerAlertStateTable.name,
    LocalSosRequestTable.name,
    LocalLocationQueueTable.name,
    LocalEvidenceTable.name,
    LocalEvidenceAttachmentTable.name,
    SyncQueueTable.name,
  ];
}
