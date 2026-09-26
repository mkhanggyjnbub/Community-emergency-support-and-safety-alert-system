abstract final class StorageConstants {
  static const databaseName = 'community_sos.db';
  static const databaseVersion = 4;
  static const accessTokenKey = 'access_token';
  static const currentUserIdKey = 'current_user_id';
  static const currentUserFullNameKey = 'current_user_full_name';
  static const currentUserEmailKey = 'current_user_email';
  static const currentUserPhoneKey = 'current_user_phone';
  static const currentUserSosContentTemplateKey =
      'current_user_sos_content_template';
  static const currentUserSosCountdownSecondsKey =
      'current_user_sos_countdown_seconds';
  static const currentUserSosAutoRecordEvidenceKey =
      'current_user_sos_auto_record_evidence';
  static const currentUserSosNotifyContactsKey =
      'current_user_sos_notify_contacts';
  static const currentUserSosShareLiveLocationKey =
      'current_user_sos_share_live_location';
  static const currentUserSosSettingsUpdatedAtKey =
      'current_user_sos_settings_updated_at';

  // Legacy key used to migrate SOS content into the local user profile.
  static const sosMessageKey = 'sos_message';
  static const defaultSosMessage = 'Tôi đang gặp nguy hiểm';
}
