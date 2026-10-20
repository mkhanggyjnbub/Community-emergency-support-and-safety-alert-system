# Mapbox location search setup

View Map uses Mapbox GL JS for the base map. Search combines Mapbox Geocoding
API v6 for addresses with OpenStreetMap Nominatim for Vietnamese businesses,
schools, hospitals, shops and other points of interest. The page starts without
application markers and adds one marker only after the user selects a result.

Create a Mapbox public access token that starts with `pk.`. Keep it outside
source control. From the repository root, configure ASP.NET Core user secrets:

```powershell
dotnet user-secrets set "Mapbox:AccessToken" "YOUR_MAPBOX_PUBLIC_TOKEN" --project Backend/SOS.API/SOS.API.csproj
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379,abortConnect=false" --project Backend/SOS.API/SOS.API.csproj
```

If the current terminal directory is `Backend`, use `--project
.\SOS.API\SOS.API.csproj` instead. Redis must be running at the configured
address before starting the API.

For deployed environments, use the equivalent environment variables:

```text
Mapbox__AccessToken
Mapbox__SdkVersion
Mapbox__StyleUrl
Mapbox__RequestTimeoutSeconds
Nominatim__Enabled
Nominatim__BaseUrl
Nominatim__UserAgent
Nominatim__CacheMinutes
Nominatim__RequestTimeoutSeconds
ConnectionStrings__Redis
Redis__InstanceName
Redis__ConnectTimeoutMilliseconds
Redis__OperationTimeoutMilliseconds
```

Use only a public token (`pk.`) in this setting. Never put a secret (`sk.`)
Mapbox token in it because the application sends this value to Mapbox GL JS in
the browser. For local development, make sure any token URL restrictions allow
the local application URL.

Mapbox temporary Geocoding results are not cached. Nominatim results are cached
in Redis for `Nominatim:CacheMinutes`; cache keys are hashed so the searched
text is not exposed in Redis keys. `ConnectionStrings:Redis` is required when
the API starts. If Redis becomes unavailable while the API is running, cache
reads are treated as misses and cache writes are skipped; location search still
continues through the configured map providers and a warning is logged.

The client limits Nominatim requests to one per second and sends an identifying
User-Agent, as required by the public service usage policy. For a high-traffic
production deployment, configure `Nominatim:BaseUrl` to a managed or
self-hosted Nominatim service.
