%% View Checkpoint Detail Class Diagram - Mermaid for Draw.io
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
  +_openCheckpoint(checkpoint) Future
}
class MapProvider {
  <<provider>>
  +selectCheckpoint(checkpoint) void
  +closeCheckpointDetails() void
}
class CheckpointModel {
  <<model>>
  +String id
  +String name
  +String description
  +double latitude
  +double longitude
  +String imageUrl
  +bool isOwnedByCurrentUser
}
class Image {
  <<Flutter widget>>
  +network(url) Widget
}
class MapController {
  <<Controller>>
  -IMapService mapService
  +GetCheckpoint(id) Future
  +GetCheckpointImage(id) Future
}
class IMapService {
  <<interface>>
  +GetCheckpointAsync(id, includeUnapproved) Future
  +GetCheckpointImageAsync(id, includeUnapproved, userId) Future
}
class MapService {
  <<Service>>
  -ICheckpointRepository checkpointRepository
  -IEvidenceFileStorage fileStorage
  +GetCheckpointAsync(id, includeUnapproved) Future
  +GetCheckpointImageAsync(id, includeUnapproved, userId) Future
}
class ICheckpointRepository {
  <<interface>>
  +GetDetailAsync(id, includeUnapproved) Future
}
class CheckpointRepository {
  <<Repository>>
  -SosDbContext dbContext
  +GetDetailAsync(id, includeUnapproved) Future
}
class SosDbContext {
  <<DbContext>>
  +DbSet Checkpoints
}
class Checkpoint {
  <<Entity>>
  +Guid CheckpointId
  +string ImageFileName
  +Guid ImageOwnerId
  +string Status
}
class CheckpointResponse {
  <<Response DTO>>
  +Guid CheckpointId
  +string ImageUrl
  +bool IsOwnedByCurrentUser
}
class CheckpointImageResponse {
  <<Response DTO>>
  +byte[] Bytes
  +string ContentType
}
class IEvidenceFileStorage {
  <<interface>>
  +DownloadAsync(ownerId, fileName) Future
}
class CloudinaryEvidenceStorage {
  <<remote>>
  +DownloadAsync(ownerId, fileName) Future
}

_MapScreenState --> MapProvider
MapProvider ..> CheckpointModel
_MapScreenState ..> Image
Image ..> MapController
MapController --> IMapService
IMapService <|.. MapService
MapService --> ICheckpointRepository
MapService --> IEvidenceFileStorage
ICheckpointRepository <|.. CheckpointRepository
CheckpointRepository --> SosDbContext
SosDbContext o-- Checkpoint
IEvidenceFileStorage <|.. CloudinaryEvidenceStorage
MapService ..> CheckpointResponse
MapService ..> CheckpointImageResponse
