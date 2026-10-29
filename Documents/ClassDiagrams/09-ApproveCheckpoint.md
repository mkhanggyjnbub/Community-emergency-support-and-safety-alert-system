%% Approve Checkpoint Class Diagram - Mermaid for Draw.io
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

class checkpointModerationPage {
  <<module>>
  +review(item, status, card) Future
}
class mapService {
  <<service>>
  +saveCheckpoint(id, request) Promise
}
class mapApi {
  <<module>>
  +updateCheckpoint(id, request) Promise
}
class apiClient {
  <<HTTP client>>
  +put(path, body) Promise
}
class MapController {
  <<Controller>>
  -IMapService mapService
  +UpdateCheckpoint(id, form) Future
}
class UpdateCheckpointForm {
  <<Request Form>>
  +string CheckpointName
  +string Description
  +double Latitude
  +double Longitude
  +string RiskLevel
  +string Status
}
class UpdateCheckpointRequest {
  <<Request DTO>>
  +string CheckpointName
  +string Description
  +double Latitude
  +double Longitude
  +string RiskLevel
  +string Status
}
class IMapService {
  <<interface>>
  +UpdateCheckpointAsync(id, reviewerStaffId, request, image) Future
}
class MapService {
  <<Service>>
  -ICheckpointRepository checkpointRepository
  -ICheckpointRealtimePublisher realtimePublisher
  +UpdateCheckpointAsync(id, reviewerStaffId, request, image) Future
}
class ICheckpointRepository {
  <<interface>>
  +UpdateAsync(checkpoint) Future
}
class CheckpointRepository {
  <<Repository>>
  -SosDbContext dbContext
  +UpdateAsync(checkpoint) Future
}
class UpdateCheckpointData {
  <<model>>
  +Guid CheckpointId
  +string Status
  +Guid ReviewedByStaffId
  +DateTime UpdatedAt
}
class CheckpointUpdateResult {
  <<result>>
  +CheckpointData Checkpoint
  +bool WasPublic
}
class Checkpoint {
  <<Entity>>
  +Guid CheckpointId
  +string Status
  +Guid ReviewedByStaffId
  +DateTime UpdatedAt
}
class SosDbContext {
  <<DbContext>>
  +DbSet Checkpoints
  +SaveChangesAsync() Future
}
class ICheckpointRealtimePublisher {
  <<interface>>
  +PublishChangedAsync(checkpoint, wasPublic) Future
}
class CheckpointRealtimePublisher {
  <<Service>>
  +PublishChangedAsync(checkpoint, wasPublic) Future
}
class CheckpointResponse {
  <<Response DTO>>
  +Guid CheckpointId
  +string Status
}

checkpointModerationPage --> mapService
mapService --> mapApi
mapApi --> apiClient
apiClient --> MapController
MapController ..> UpdateCheckpointForm
MapController ..> UpdateCheckpointRequest
MapController --> IMapService
IMapService <|.. MapService
MapService --> ICheckpointRepository
MapService --> ICheckpointRealtimePublisher
ICheckpointRepository <|.. CheckpointRepository
CheckpointRepository --> SosDbContext
CheckpointRepository ..> UpdateCheckpointData
CheckpointRepository ..> CheckpointUpdateResult
SosDbContext o-- Checkpoint
ICheckpointRealtimePublisher <|.. CheckpointRealtimePublisher
CheckpointRealtimePublisher ..> CheckpointResponse
