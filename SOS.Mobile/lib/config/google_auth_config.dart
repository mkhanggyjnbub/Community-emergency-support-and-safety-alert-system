abstract final class GoogleAuthConfig {
  // OAuth client IDs are public identifiers, never client secrets.
  static const serverClientId = String.fromEnvironment(
    'GOOGLE_SERVER_CLIENT_ID',
    defaultValue:
        '298779364598-g8f61n45qqd3aej4p9j79c6lqd9tvsmh.apps.googleusercontent.com',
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
