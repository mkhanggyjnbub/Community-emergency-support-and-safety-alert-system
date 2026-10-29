%% View Location Class Diagram - Mermaid for Draw.io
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
  -MapboxMap map
  +_showLocation(location, focus) Future
}
class MapProvider {
  <<provider>>
  -MapRepository repository
  +selectLocation(suggestion) Future
  +clearSelection() void
}
class MapRepository {
  <<interface>>
  +getPlaceDetail(refId) Future
}
class RemoteMapRepository {
  <<repository>>
  -MapApi api
  +getPlaceDetail(refId) Future
}
class MapApi {
  <<remote>>
  -ApiClient client
  +getPlaceDetail(refId) Future
}
class LocationSuggestion {
  <<model>>
  +String refId
  +String display
}
class LocationDetail {
  <<model>>
  +String display
  +String name
  +String address
  +double latitude
  +double longitude
}
class MapController {
  <<Controller>>
  -IMapService mapService
  +GetPlaceDetail(refId) Future
}
class IMapService {
  <<interface>>
  +GetPlaceDetailAsync(refId) Future
}
class MapService {
  <<Service>>
  -IMapPlacesClient placesClient
  +GetPlaceDetailAsync(refId) Future
}
class IMapPlacesClient {
  <<interface>>
  +GetDetailAsync(placeId) Future
}
class HybridMapPlacesClient {
  <<Service>>
  -IMapPlacesProvider providers
  +GetDetailAsync(placeId) Future
}
class IMapPlacesProvider {
  <<interface>>
  +CanHandleReference(placeId) bool
  +GetDetailAsync(placeId) Future
}
class MapboxPlacesClient {
  <<remote>>
  +GetDetailAsync(placeId) Future
}
class NominatimPlacesClient {
  <<remote>>
  -IPlaceSearchCache cache
  +GetDetailAsync(placeId) Future
}
class MapPlaceDetailData {
  <<model>>
  +string Display
  +double Latitude
  +double Longitude
}
class MapPlaceDetailResponse {
  <<Response DTO>>
  +string Display
  +double Latitude
  +double Longitude
}
class MapboxMap {
  <<Flutter plugin>>
  +flyTo(options) Future
}

_MapScreenState --> MapProvider
_MapScreenState --> MapboxMap
MapProvider --> MapRepository
MapProvider ..> LocationSuggestion
MapProvider ..> LocationDetail
MapRepository <|.. RemoteMapRepository
RemoteMapRepository --> MapApi
MapApi ..> LocationDetail
MapApi ..> MapController
MapController --> IMapService
IMapService <|.. MapService
MapService --> IMapPlacesClient
IMapPlacesClient <|.. HybridMapPlacesClient
HybridMapPlacesClient --> IMapPlacesProvider
IMapPlacesProvider <|.. MapboxPlacesClient
IMapPlacesProvider <|.. NominatimPlacesClient
MapboxPlacesClient ..> MapPlaceDetailData
NominatimPlacesClient ..> MapPlaceDetailData
MapService ..> MapPlaceDetailResponse
