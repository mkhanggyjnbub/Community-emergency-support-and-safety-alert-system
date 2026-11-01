%% View Checkpoints Class Diagram - Mermaid for Draw.io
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
  -MapProvider provider
  +_renderCheckpoints(checkpoints) Future
  +_openCheckpoint(checkpoint) Future
}
class MapProvider {
  <<provider>>
  -MapRepository repository
  +refreshCheckpoints() Future
  +selectCheckpoint(checkpoint) void
}
class MapRepository {
  <<interface>>
  +getCheckpoints() Future
}
class RemoteMapRepository {
  <<repository>>
  -MapApi api
  +getCheckpoints() Future
}
class MapApi {
  <<remote>>
  +getCheckpoints() Future
}
class CheckpointModel {
  <<model>>
  +String id
  +String name
  +double latitude
  +double longitude
  +String riskLevel
  +String status
}
class MapController {
  <<Controller>>
  -IMapService mapService
  +GetCheckpoints() Future
}
class IMapService {
  <<interface>>
  +GetCheckpointsAsync(includeUnapproved) Future
}
class MapService {
  <<Service>>
  -ICheckpointRepository checkpointRepository
  +GetCheckpointsAsync(includeUnapproved) Future
}
class ICheckpointRepository {
  <<interface>>
  +GetVisibleAsync(includeUnapproved) Future
}
class CheckpointRepository {
  <<Repository>>
  -SosDbContext dbContext
  +GetVisibleAsync(includeUnapproved) Future
}
class SosDbContext {
  <<DbContext>>
  +DbSet Checkpoints
}
class Checkpoint {
  <<Entity>>
  +Guid CheckpointId
  +string CheckpointName
  +Point Location
  +string RiskLevel
  +string Status
}
class CheckpointData {
  <<model>>
  +Guid CheckpointId
  +double Latitude
  +double Longitude
  +string Status
}
class CheckpointResponse {
  <<Response DTO>>
  +Guid CheckpointId
  +string CheckpointName
  +double Latitude
  +double Longitude
  +string Status
}
class ICheckpointRealtimePublisher {
  <<interface>>
  +PublishChangedAsync(checkpoint, wasPublic) Future
}
class CheckpointRealtimePublisher {
  <<Service>>
  +PublishChangedAsync(checkpoint, wasPublic) Future
}

_MapScreenState --> MapProvider
MapProvider --> MapRepository
MapRepository <|.. RemoteMapRepository
RemoteMapRepository --> MapApi
MapApi ..> CheckpointModel
MapApi ..> MapController
MapController --> IMapService
IMapService <|.. MapService
MapService --> ICheckpointRepository
ICheckpointRepository <|.. CheckpointRepository
CheckpointRepository --> SosDbContext
SosDbContext o-- Checkpoint
CheckpointRepository ..> CheckpointData
MapService ..> CheckpointResponse
ICheckpointRealtimePublisher <|.. CheckpointRealtimePublisher
CheckpointRealtimePublisher ..> CheckpointResponse
