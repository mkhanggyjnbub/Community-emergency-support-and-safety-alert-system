# FE-11 — Danger Zone Management

## Actors and authorization

| Feature | Customer / Supporter | Map Moderator |
| --- | --- | --- |
| FE-11.1 View Danger Zones | Approved zones only | All statuses |
| FE-11.2 Create Danger Zone | No | Yes |
| FE-11.3 View Danger Zone Details | Approved zones only | All statuses |
| FE-11.4 Update Danger Zone | No | Yes |
| FE-11.5 Delete Danger Zone | No | Yes |

Customer and Supporter use the normal map in read-only mode. Map Moderator creates an adjustable circular zone, positions it by clicking the map or dragging its center marker, changes its radius, and then enters the zone information. The Web client converts the circle to a Polygon before sending it so the existing database geometry remains unchanged. Authorization is enforced by the API as well as by the client UI.

## Publication workflow

A manually created zone defaults to `pending`. It is visible to Map Moderator immediately but is not returned by public endpoints. Setting the status to `approved` publishes the zone to Customer and Supporter maps. `rejected` and `archived` zones remain available in management views only. FE-11.5 permanently deletes the selected zone; `archived` remains an explicit status selected through Update rather than the behavior of Delete.

## Data contract

Each zone contains a stable UUID, name, optional description, risk level, status, update timestamps, and a WGS84 (`EPSG:4326`) Polygon boundary. A valid boundary has at least three distinct points, is closed by the backend when necessary, uses finite latitude/longitude values, and encloses a non-zero area. The feature intentionally uses the existing database schema and does not add a separate danger-type column.

Map Moderator may attach an optional JPG, PNG, or WebP image of up to 10 MB during Create or Update. The image is stored in Cloudinary under a deterministic key derived from the zone UUID, so no database column is required. Updating with a new image replaces the current image; deleting the zone deletes its image.

## API behavior

- `GET /api/map/danger-zones` and `GET /api/map/danger-zones/{id}` return approved zones only.
- `GET /api/map/danger-zones/moderation` returns all zones and requires `MapModerator`.
- `POST /api/map/danger-zones/moderation`, `PUT /api/map/danger-zones/{id}`, and `DELETE /api/map/danger-zones/{id}` require `MapModerator`.
- Web and Mobile render the same Polygon contract. Drawing and editing controls are enabled only in the Web map-management interface.
