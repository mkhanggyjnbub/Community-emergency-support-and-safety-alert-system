%% Mermaid Class Diagram template for Draw.io
%% Cach dung:
%% 1. Sao chep file nay cho chuc nang moi.
%% 2. Giu nguyen khoi cau hinh init.
%% 3. Thay cac class va quan he mau ben duoi.
%% 4. Trong Draw.io: Sap xep -> Chen -> Mermaid.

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
    "fontSize": "16px"
  },
  "class": {
    "curve": "linear",
    "nodeSpacing": 35,
    "rankSpacing": 50,
    "diagramPadding": 10,
    "useMaxWidth": false,
    "htmlLabels": true,
    "hideEmptyMembersBox": true
  }
}}%%

classDiagram
direction TB

%% ================================================================
%% CLASS MAU - thay bang class cua chuc nang can ve
%% ================================================================

class FeatureController {
    <<Controller>>
    -IFeatureService featureService
    +create(request) Future
}

class IFeatureService {
    <<interface>>
    +createAsync(request) Future
}

class FeatureService {
    <<Service>>
    -IFeatureRepository featureRepository
    +createAsync(request) Future
}

class IFeatureRepository {
    <<interface>>
    +addAsync(entity) Future
    +getByIdAsync(id) Future
}

class FeatureRepository {
    <<Repository>>
    -AppDbContext dbContext
    +addAsync(entity) Future
    +getByIdAsync(id) Future
}

class CreateFeatureRequest {
    <<Request DTO>>
    +Guid clientRequestId
    +string value
}

class CreateFeatureResponse {
    <<Response DTO>>
    +Guid id
    +string status
}

class AppDbContext {
    <<DbContext>>
    +DbSet Features
    +saveChangesAsync() Future
}

class Feature {
    <<Entity>>
    +Guid id
    +string value
    +DateTimeOffset createdAt
}

class FeatureDetail {
    <<Entity>>
    +Guid id
    +Guid featureId
    +string description
}

%% ================================================================
%% QUAN HE MAU - khong ghi mo ta text tren duong noi
%% ================================================================

FeatureController --> IFeatureService
FeatureController ..> CreateFeatureRequest
FeatureController ..> CreateFeatureResponse

IFeatureService <|.. FeatureService
FeatureService --> IFeatureRepository
FeatureService ..> CreateFeatureRequest
FeatureService ..> CreateFeatureResponse

IFeatureRepository <|.. FeatureRepository
FeatureRepository --> AppDbContext
FeatureRepository ..> Feature

AppDbContext o-- Feature
AppDbContext o-- FeatureDetail
Feature "1" *-- "0..*" FeatureDetail

%% ================================================================
%% KY HIEU QUAN HE THUONG DUNG
%% ================================================================
%% A --> B    : Association
%% A ..> B    : Dependency
%% A <|-- B   : Inheritance
%% A <|.. B   : Implementation
%% A o-- B    : Aggregation - hinh thoi rong
%% A *-- B    : Composition - hinh thoi dac
%% A "1" --> "0..*" B : Association kem multiplicity
