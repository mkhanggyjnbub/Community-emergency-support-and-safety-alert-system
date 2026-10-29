%% Search Location Class Diagram - Mermaid for Draw.io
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
  +_search(value) void
  +_onSearchChanged(value) void
}
class MapProvider {
  <<provider>>
  -MapRepository repository
  +search(query) Future
}
class MapRepository {
  <<interface>>
  +searchPlaces(query) Future
}
class RemoteMapRepository {
  <<repository>>
  -MapApi api
  +searchPlaces(query) Future
}
class MapApi {
  <<remote>>
  -ApiClient client
  +searchPlaces(query) Future
}
class LocationSuggestion {
  <<model>>
  +String refId
  +String name
  +String address
  +String display
}
class MapController {
  <<Controller>>
  -IMapService mapService
  +SearchPlaces(query) Future
}
class IMapService {
  <<interface>>
  +SearchPlacesAsync(query) Future
}
class MapService {
  <<Service>>
  -IMapPlacesClient placesClient
  +SearchPlacesAsync(query) Future
}
class IMapPlacesClient {
  <<interface>>
  +SearchAsync(query) Future
}
class HybridMapPlacesClient {
  <<Service>>
  -IMapPlacesProvider providers
  +SearchAsync(query) Future
}
class IMapPlacesProvider {
  <<interface>>
  +string Name
  +bool IsEnabled
  +SearchAsync(query) Future
}
class MapboxPlacesClient {
  <<remote>>
  -HttpClient httpClient
  +SearchAsync(query) Future
}
class NominatimPlacesClient {
  <<remote>>
  -HttpClient httpClient
  -IPlaceSearchCache cache
  +SearchAsync(query) Future
}
class IPlaceSearchCache {
  <<interface>>
  +GetAsync(key) Future
  +SetAsync(key, value, duration) Future
}
class RedisPlaceSearchCache {
  <<Repository>>
  +GetAsync(key) Future
  +SetAsync(key, value, duration) Future
}
class MapPlaceSuggestionData {
  <<model>>
  +string RefId
  +string Name
  +string Address
  +string Display
}
class MapPlaceSuggestionResponse {
  <<Response DTO>>
  +string RefId
  +string Name
  +string Address
  +string Display
}

_MapScreenState --> MapProvider
MapProvider --> MapRepository
MapRepository <|.. RemoteMapRepository
RemoteMapRepository --> MapApi
MapApi ..> LocationSuggestion
MapApi ..> MapController
MapController --> IMapService
IMapService <|.. MapService
MapService --> IMapPlacesClient
IMapPlacesClient <|.. HybridMapPlacesClient
HybridMapPlacesClient --> IMapPlacesProvider
IMapPlacesProvider <|.. MapboxPlacesClient
IMapPlacesProvider <|.. NominatimPlacesClient
NominatimPlacesClient --> IPlaceSearchCache
IPlaceSearchCache <|.. RedisPlaceSearchCache
MapboxPlacesClient ..> MapPlaceSuggestionData
NominatimPlacesClient ..> MapPlaceSuggestionData
MapService ..> MapPlaceSuggestionResponse
