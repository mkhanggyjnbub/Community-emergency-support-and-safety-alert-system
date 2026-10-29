%% Delete Checkpoint Class Diagram - Mermaid for Draw.io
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
  +_confirmCheckpointDeletion(provider, checkpoint) Future
}
class MapProvider {
  <<provider>>
  -MapRepository repository
  +requestCheckpointDelete(checkpoint) Future
}
class MapRepository {
  <<interface>>
  +requestCheckpointDelete(id) Future
}
class RemoteMapRepository {
  <<repository>>
  +requestCheckpointDelete(id) Future
}
class MapApi {
  <<remote>>
  +requestCheckpointDelete(id) Future
}
class CheckpointModel {
  <<model>>
  +String id
  +bool isOwnedByCurrentUser
  +String pendingChangeStatus
}
class MapController {
  <<Controller>>
  -IMapService mapService
  +DeleteCheckpoint(id) Future
}
class CreateCheckpointChangeRequest {
  <<Request DTO>>
  +string RequestType
}
class IMapService {
  <<interface>>
  +DeleteCheckpointAsync(id) Future
  +CreateCheckpointChangeRequestAsync(id, userId, request, image) Future
}
class MapService {
  <<Service>>
  -ICheckpointRepository checkpointRepository
  -IEvidenceFileStorage fileStorage
  -ICheckpointRealtimePublisher realtimePublisher
  +DeleteCheckpointAsync(id) Future
  +CreateCheckpointChangeRequestAsync(id, userId, request, image) Future
}
class ICheckpointRepository {
  <<interface>>
  +DeleteAsync(id) Future
  +GetDetailAsync(id, includeUnapproved) Future
  +GetPendingChangeRequestAsync(id) Future
  +CreateChangeRequestAsync(request) Future
}
class CheckpointRepository {
  <<Repository>>
  -SosDbContext dbContext
  +DeleteAsync(id) Future
  +GetDetailAsync(id, includeUnapproved) Future
  +GetPendingChangeRequestAsync(id) Future
  +CreateChangeRequestAsync(request) Future
}
class CheckpointDeleteResult {
  <<result>>
  +bool WasPublic
  +string ImageFileName
  +Guid ImageOwnerId
}
class CheckpointChangeRequestData {
  <<model>>
  +Guid ChangeRequestId
  +Guid CheckpointId
  +string RequestType
  +string Status
}
class Checkpoint {
  <<Entity>>
  +Guid CheckpointId
  +string ImageFileName
  +Guid ImageOwnerId
}
class Report {
  <<Entity>>
  +Guid ReportId
  +Guid CheckpointId
  +string Reason
  +string Status
}
class SosDbContext {
  <<DbContext>>
  +DbSet Checkpoints
  +DbSet Reports
  +SaveChangesAsync() Future
}
class IEvidenceFileStorage {
  <<interface>>
  +DeleteAsync(ownerId, fileName) Future
}
class ICheckpointRealtimePublisher {
  <<interface>>
  +PublishDeletedAsync(id, wasPublic) Future
  +PublishChangedAsync(checkpoint, wasPublic) Future
}

_MapScreenState --> MapProvider
MapProvider --> MapRepository
MapProvider ..> CheckpointModel
MapRepository <|.. RemoteMapRepository
RemoteMapRepository --> MapApi
MapApi ..> MapController
MapController ..> CreateCheckpointChangeRequest
MapController --> IMapService
IMapService <|.. MapService
MapService --> ICheckpointRepository
MapService --> IEvidenceFileStorage
MapService --> ICheckpointRealtimePublisher
ICheckpointRepository <|.. CheckpointRepository
CheckpointRepository --> SosDbContext
CheckpointRepository ..> CheckpointDeleteResult
CheckpointRepository ..> CheckpointChangeRequestData
SosDbContext o-- Checkpoint
SosDbContext o-- Report
