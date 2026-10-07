# SOS.Web

Static client-side web application skeleton for the Community Emergency Support and Safety Alert System.

## Architecture

The browser loads an HTML page, which delegates user interactions to JavaScript services. Services call API modules, and API modules use the shared REST client to communicate with `SOS.API`. Realtime events are received through the SignalR client module.

## Run locally

From the repository root, start the API with its existing local credentials and launch profile:

```sh
dotnet run --project Backend/SOS.API --launch-profile http
```

Serve the web directory over HTTP:

```sh
python -m http.server 3000 --directory SOS.Web
```

Open `http://localhost:3000`. REST and SignalR use `http://localhost:5080` by default. Do not open pages with `file://`.

For phone or tunnel development, copy `config/runtimeConfig.example.js` to `config/runtimeConfig.local.js` and set `apiBaseUrl` to the API tunnel origin. The local file is ignored by Git. Add the Web tunnel origin to the backend's `Cors:AllowedOrigins` with an environment variable such as `Cors__AllowedOrigins__2`; keep the two committed localhost origins. Do not commit tunnel addresses.

## Boundaries

- Frontend only; no backend or database logic.
- One web project with static HTML, CSS, and ES6 modules.
- Pages and integration modules are placeholders for later feature implementation.
