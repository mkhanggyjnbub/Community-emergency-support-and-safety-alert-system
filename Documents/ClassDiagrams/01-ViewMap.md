%% View Map Class Diagram - Mermaid for Draw.io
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
  +_initializeMap(map) Future
  +build(context) Widget
}
class MapProvider {
  <<provider>>
  -MapRepository repository
  +initialize() Future
}
class MapRepository {
  <<interface>>
  +getConfiguration() Future
}
class RemoteMapRepository {
  <<repository>>
  -MapApi api
  +getConfiguration() Future
}
class MapApi {
  <<remote>>
  -ApiClient client
  +getConfiguration() Future
}
class ApiClient {
  <<HTTP client>>
  +get(path) Future
}
class MapConfiguration {
  <<model>>
  +String provider
  +String apiKey
  +String styleUrl
  +bool isConfigured
}
class MapController {
  <<Controller>>
  -IMapService mapService
  +GetConfiguration() ActionResult
}
class IMapService {
  <<interface>>
  +GetProviderConfiguration() MapProviderConfigurationResponse
}
class MapService {
  <<Service>>
  -IMapProviderConfiguration providerConfiguration
  +GetProviderConfiguration() MapProviderConfigurationResponse
}
class IMapProviderConfiguration {
  <<interface>>
  +GetConfiguration() MapProviderConfigurationData
}
class MapboxProviderConfiguration {
  <<Service>>
  +GetConfiguration() MapProviderConfigurationData
}
class MapProviderConfigurationData {
  <<model>>
  +string Provider
  +string ApiKey
  +string SdkVersion
  +string StyleUrl
}
class MapProviderConfigurationResponse {
  <<Response DTO>>
  +string Provider
  +string ApiKey
  +string SdkVersion
  +string StyleUrl
  +bool IsConfigured
}
class MapboxMap {
  <<Flutter plugin>>
  +flyTo(options) Future
}

_MapScreenState --> MapProvider
_MapScreenState --> MapboxMap
MapProvider --> MapRepository
MapRepository <|.. RemoteMapRepository
RemoteMapRepository --> MapApi
MapApi --> ApiClient
MapApi ..> MapConfiguration
MapApi ..> MapController
MapController --> IMapService
IMapService <|.. MapService
MapService --> IMapProviderConfiguration
IMapProviderConfiguration <|.. MapboxProviderConfiguration
MapboxProviderConfiguration ..> MapProviderConfigurationData
MapService ..> MapProviderConfigurationResponse
