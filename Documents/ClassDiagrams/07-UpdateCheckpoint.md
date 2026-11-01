%% Update Checkpoint Class Diagram - Mermaid for Draw.io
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
  +_showEditCheckpointSheet(provider, checkpoint) Future
}
class UpdateCheckpointSheet {
  <<boundary>>
  +build(context) Widget
}
class MapProvider {
  <<provider>>
  -MapRepository repository
  +requestCheckpointUpdate(checkpoint, name, description, latitude, longitude, riskLevel) Future
}
class MapRepository {
  <<interface>>
  +requestCheckpointUpdate(id, input) Future
}
class RemoteMapRepository {
  <<repository>>
  +requestCheckpointUpdate(id, input) Future
}
class MapApi {
  <<remote>>
  +requestCheckpointUpdate(id, input) Future
}
class UpdateCheckpointInput {
  <<model>>
  +String name
  +String description
  +double latitude
  +double longitude
  +String riskLevel
}
class MapController {
  <<Controller>>
  -IMapService mapService
  +UpdateCheckpoint(id, form) Future
}
class UpdateCheckpointForm {
  <<Request Form>>
  +string CheckpointName
  +double Latitude
  +double Longitude
  +string RiskLevel
  +string Status
  +IFormFile Image
}
class UpdateCheckpointRequest {
  <<Request DTO>>
  +string CheckpointName
  +double Latitude
  +double Longitude
  +string RiskLevel
  +string Status
}
class CreateCheckpointChangeRequest {
  <<Request DTO>>
  +string RequestType
  +string CheckpointName
  +double Latitude
  +double Longitude
  +string RiskLevel
}
class IMapService {
  <<interface>>
  +UpdateCheckpointAsync(id, staffId, request, image) Future
  +CreateCheckpointChangeRequestAsync(id, userId, request, image) Future
}
class MapService {
  <<Service>>
  -ICheckpointRepository checkpointRepository
  +UpdateCheckpointAsync(id, staffId, request, image) Future
  +CreateCheckpointChangeRequestAsync(id, userId, request, image) Future
}
class ICheckpointRepository {
  <<interface>>
  +UpdateAsync(checkpoint) Future
  +GetPendingChangeRequestAsync(id) Future
  +CreateChangeRequestAsync(request) Future
}
class CheckpointRepository {
  <<Repository>>
  -SosDbContext dbContext
  +UpdateAsync(checkpoint) Future
  +GetPendingChangeRequestAsync(id) Future
  +CreateChangeRequestAsync(request) Future
}
class UpdateCheckpointData {
  <<model>>
  +Guid CheckpointId
  +string Status
  +Guid ReviewedByStaffId
}
class CheckpointUpdateResult {
  <<result>>
  +CheckpointData Checkpoint
  +bool WasPublic
}
class CheckpointChangeRequestData {
  <<model>>
  +Guid ChangeRequestId
  +Guid CheckpointId
  +string RequestType
  +string Status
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
}

_MapScreenState --> UpdateCheckpointSheet
_MapScreenState --> MapProvider
MapProvider --> MapRepository
MapProvider ..> UpdateCheckpointInput
MapRepository <|.. RemoteMapRepository
RemoteMapRepository --> MapApi
MapApi ..> MapController
MapController ..> UpdateCheckpointForm
MapController ..> UpdateCheckpointRequest
MapController ..> CreateCheckpointChangeRequest
MapController --> IMapService
IMapService <|.. MapService
MapService --> ICheckpointRepository
ICheckpointRepository <|.. CheckpointRepository
CheckpointRepository --> SosDbContext
CheckpointRepository ..> UpdateCheckpointData
CheckpointRepository ..> CheckpointUpdateResult
CheckpointRepository ..> CheckpointChangeRequestData
SosDbContext o-- Report
