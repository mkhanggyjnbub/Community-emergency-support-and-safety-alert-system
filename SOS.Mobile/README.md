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

The default API host is `10.0.2.2` on an Android emulator and `localhost` on
an iOS simulator. Override it for a physical device or another environment
with `--dart-define=API_BASE_URL=...` and
`--dart-define=SIGNALR_HUB_URL=...`.

## View Map

The Map screen uses the official Mapbox Flutter SDK for the base map. Mapbox
configuration, location search and location detail follow the application
layers instead of calling HTTP from the screen:

```text
MapScreen -> MapProvider -> MapRepository -> MapApi -> SOS.API
```

The public Mapbox token is obtained from `GET /api/map/configuration`; it is not
stored in Mobile source code. Location search and detail also go through the
Backend, so the Backend's Nominatim Redis cache policy applies to Mobile.

For a physical phone, replace `192.168.1.10` with the development computer's
LAN address:

```sh
flutter run --dart-define=API_BASE_URL=http://192.168.1.10:5080/api --dart-define=SIGNALR_HUB_URL=http://192.168.1.10:5080/hubs/safety-alerts
```

## Commands

```sh
flutter pub get
flutter analyze
flutter test
flutter run
```
