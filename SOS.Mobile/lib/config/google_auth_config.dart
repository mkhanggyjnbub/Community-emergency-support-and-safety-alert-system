abstract final class GoogleAuthConfig {
  // OAuth client IDs are public identifiers, never client secrets.
  static const serverClientId = String.fromEnvironment(
    'GOOGLE_SERVER_CLIENT_ID',
    defaultValue:
        '461970230588-ge9to4uqs3fjhve0dposoi5j004v1djh.apps.googleusercontent.com',
  );
  static const desktopClientId = String.fromEnvironment(
    'GOOGLE_DESKTOP_CLIENT_ID',
    defaultValue:
        '461970230588-t5448tfcgq1g3qdgh2ousgqilmalfrdo.apps.googleusercontent.com',
  );
  static const desktopClientSecret = String.fromEnvironment(
    'GOOGLE_DESKTOP_CLIENT_SECRET',
  );
  static const iosClientId = String.fromEnvironment('GOOGLE_IOS_CLIENT_ID');
}
