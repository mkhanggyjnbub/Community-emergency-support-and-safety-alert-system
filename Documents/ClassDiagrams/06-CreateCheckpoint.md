%% Create Checkpoint Class Diagram - Mermaid for Draw.io
%%{init: {
  "theme": "base",
  "darkMode": false,
  "themeVariables": {
    "background": "#ffffff",
    "mainBkg": "#ffffff",
    "primaryColor": "#ffffff",
    "primaryTextColor": "#000000",
    "primaryBorderColor": "#000000",
    "secondaryColor": "#ffffff",
    "secondaryTextColor": "#000000",
    "secondaryBorderColor": "#000000",
    "tertiaryColor": "#ffffff",
    "tertiaryTextColor": "#000000",
    "tertiaryBorderColor": "#000000",
    "textColor": "#000000",
    "classText": "#000000",
    "lineColor": "#000000",
    "edgeLabelBackground": "#ffffff",
    "fontSize": "14px",
    "fontFamily": "Arial"
  },
  "class": {
    "curve": "linear",
    "nodeSpacing": 70,
    "rankSpacing": 90,
    "diagramPadding": 10,
    "useMaxWidth": false,
    "htmlLabels": false,
    "hideEmptyMembersBox": true
  },
  "themeCSS": ".classGroup rect{fill:#ffffff!important;stroke:#000000!important;stroke-width:1px!important}.classGroup line{stroke:#000000!important}.classGroup text{fill:#000000!important}.edgePath path{stroke:#000000!important}.relation{stroke:#000000!important}.marker{fill:#000000!important;stroke:#000000!important}"
}}%%

classDiagram
direction LR

classDef default fill:#ffffff,stroke:#000000,stroke-width:1px,color:#000000

class _MapScreenState {
  <<boundary>>
  +_startCheckpointLocationSelection(provider) Future
  +_selectCheckpointLocation(provider, latitude, longitude) Future
  +_showCreateCheckpointSheet(provider, latitude, longitude, distance) Future
}
class CreateCheckpointSheet {
  <<boundary>>
  +build(context) Widget
}
class MapProvider {
  <<provider>>
  -MapRepository repository
  +createCheckpoint(name, description, latitude, longitude, riskLevel, photo) Future
}
class MapRepository {
  <<interface>>
  +createCheckpoint(input) Future
}
class RemoteMapRepository {
  <<repository>>
  +createCheckpoint(input) Future
}
class MapApi {
  <<remote>>
  +createCheckpoint(input) Future
}
class CreateCheckpointInput {
  <<model>>
  +String clientRequestId
  +String name
  +double latitude
  +double longitude
  +double currentLatitude
  +double currentLongitude
  +String riskLevel
  +String imagePath
}
class MapController {
  <<Controller>>
  -IMapService mapService
  +CreateCheckpoint(form) Future
}
class CreateCheckpointForm {
  <<Request Form>>
  +Guid ClientRequestId
  +string CheckpointName
  +double Latitude
  +double Longitude
  +IFormFile Image
}
class CreateCheckpointRequest {
  <<Request DTO>>
  +Guid ClientRequestId
  +string CheckpointName
  +double Latitude
  +double Longitude
  +double CurrentLatitude
  +double CurrentLongitude
  +string RiskLevel
}
class IMapService {
  <<interface>>
  +CreateCheckpointAsync(userId, request, image, metadata) Future
}
class MapService {
  <<Service>>
  -ICheckpointRepository checkpointRepository
  -IEvidenceFileStorage fileStorage
  -ICheckpointRealtimePublisher realtimePublisher
  +CreateCheckpointAsync(userId, request, image, metadata) Future
}
class ICheckpointRepository {
  <<interface>>
  +GetByClientRequestIdAsync(clientRequestId) Future
  +CreateAsync(checkpoint) Future
}
class CheckpointRepository {
  <<Repository>>
  -SosDbContext dbContext
  +GetByClientRequestIdAsync(clientRequestId) Future
  +CreateAsync(checkpoint) Future
}
class CreateCheckpointData {
  <<model>>
  +Guid CheckpointId
  +Guid ClientRequestId
  +string Status
  +Guid CreatedByAppUserId
}
class Checkpoint {
  <<Entity>>
  +Guid CheckpointId
  +Guid ClientRequestId
  +string CheckpointName
  +Point Location
  +string Status
}
class SosDbContext {
  <<DbContext>>
  +DbSet Checkpoints
  +SaveChangesAsync() Future
}
class IEvidenceFileStorage {
  <<interface>>
  +UploadAsync(ownerId, fileName, stream, contentType) Future
}
class ICheckpointRealtimePublisher {
  <<interface>>
  +PublishChangedAsync(checkpoint, wasPublic) Future
}
class CheckpointResponse {
  <<Response DTO>>
  +Guid CheckpointId
  +string Status
}

_MapScreenState --> CreateCheckpointSheet
_MapScreenState --> MapProvider
MapProvider --> MapRepository
MapProvider ..> CreateCheckpointInput
MapRepository <|.. RemoteMapRepository
RemoteMapRepository --> MapApi
MapApi ..> MapController
MapController ..> CreateCheckpointForm
MapController ..> CreateCheckpointRequest
MapController --> IMapService
IMapService <|.. MapService
MapService --> ICheckpointRepository
MapService --> IEvidenceFileStorage
MapService --> ICheckpointRealtimePublisher
ICheckpointRepository <|.. CheckpointRepository
CheckpointRepository --> SosDbContext
CheckpointRepository ..> CreateCheckpointData
SosDbContext o-- Checkpoint
MapService ..> CheckpointResponse
