# Community Emergency SOS Mobile

Single Flutter mobile client for the Community Emergency Support and Safety Alert System.

## Architecture

The application uses responsibility-based folders rather than Clean Architecture:

1. Screens observe Provider state.
2. Providers coordinate repository contracts.
3. Repositories choose REST or SQLite data sources.
4. The sync service will flush queued offline changes to `SOS.API` when connectivity returns.

Device integrations are represented by dedicated services for GPS, Firebase Cloud Messaging, local notifications, storage, permissions, synchronization, and SignalR.

## Configuration

Backend URLs are placeholders in `lib/config/api_config.dart`. Firebase platform configuration, production API addresses, permissions, database schema creation, and feature logic must be supplied in later implementation stages.

## Commands

```sh
flutter pub get
flutter analyze
flutter test
flutter run
```
