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

User and Staff Google Login use the project's shared public Web OAuth client ID
from `config/apiConfig.js`, including on fresh checkouts without a local config.
An omitted or blank local `googleClientId` uses that shared default; set a nonempty
value only when using another Google Cloud project. Client IDs are public
configuration; do not put a client secret in Web source.

Serve Web over HTTP and ensure its exact origin (scheme, hostname and port) is in
the Web OAuth client's Authorized JavaScript origins in Google Cloud. Google sign-in
also requires access to `https://accounts.google.com/gsi/client`. For example,
`http://localhost:3000` and `http://127.0.0.1:3000` are different origins.

The current public Web client ID is
`298779364598-g8f61n45qqd3aej4p9j79c6lqd9tvsmh.apps.googleusercontent.com`.
Register `https://community-emergency-support-and-safety.onrender.com` for production,
plus `http://localhost` and `http://localhost:3000` for local development. Register
any other local host/port actually used separately. The Google button uses a
JavaScript callback; this flow needs no Authorized redirect URI. Backend audience
and Render environment instructions are in [GOOGLE_SIGN_IN.md](../Backend/GOOGLE_SIGN_IN.md).

## Deploy on Render

Web uses native ES modules, so setting a host environment variable alone does not
make it available in the browser. `npm run build` copies the static application
to `dist/` and embeds `VITE_API_BASE_URL` in the shared API configuration. It does
not publish `config/runtimeConfig.local.js`. REST and SignalR use the same origin.
Without this variable, the local default remains `http://localhost:5080`.

Production builds explicitly disable the optional local-config import, so the
browser never requests `config/runtimeConfig.local.js` from Render. This also
applies when previewing `dist/` on localhost. Serving the source directory directly
still loads the ignored local override as before, including on a LAN/tunnel URL.
Changing between these modes requires serving the appropriate directory, not
adding an empty local config file to the production deployment.

Configure the Render Frontend Static Site:

| Setting | Value |
| --- | --- |
| Root Directory | `SOS.Web` |
| Build Command | `npm ci && npm run build` |
| Publish Directory | `dist` |
| Environment Variable | `VITE_API_BASE_URL=https://sos-api-4v5z.onrender.com` |

On the Render Backend service, set `Cors__AllowedOrigins__0` to the **Frontend**
origin, for example `https://YOUR_FRONTEND.onrender.com` (no trailing slash or
path). Add more origins with `Cors__AllowedOrigins__1`, `Cors__AllowedOrigins__2`,
etc. The `AllowFrontend` policy reads `Cors:AllowedOrigins` in every environment
and runs before authentication and authorization. Production allows no
cross-origin requests until origins are configured; Development keeps the
localhost origins in `appsettings.Development.json`.

Rebuild/redeploy the Frontend after changing its environment variable and
restart/redeploy the Backend after changing its CORS configuration.

### Console script attribution

The reported `gads-scrapper.js` and `onboarding.js` files are not present or
referenced in this project's source, dependencies declared in `package.json`,
or the static build. Their filenames alone do not identify the owner. Open the
Console source link and inspect the full script URL: `chrome-extension://...`
identifies a Chromium extension, whereas a URL on the frontend origin needs
to be traced through Network's Initiator.
Compare in a fresh browser profile with no extensions if the owner is unclear.
An external onboarding script's rejected Promise must be fixed in its owner;
do not add a global `unhandledrejection` filter or suppress Console messages
in SOS.Web. The production local-config 404 is an application build issue
addressed by disabling that development-only import above.

## Shared layout

Header, footer and the profile sidebar live in `components/layout/`, with their behavior in `js/components/`. Edit these shared templates once to update all pages.

For authenticated pages, include the shared stylesheets and `js/app.js`, then provide only the page content:

```html
<div class="app-shell">
  <main class="page-content">...</main>
</div>
<script type="module" src="../../js/app.js"></script>
```

`app.js` calls `mountLayout(shell, session)` to insert and initialize the header and footer. Only `pages/profile/profile.html` uses `<div class="app-shell" data-layout="profile">` to add the reusable account sidebar. Other pages use the full content width and navigate through the shared header.

Public pages with a custom frame can place `<header data-component="navbar"></header>` and `<footer data-component="footer"></footer>`, then import `mountLayout` from `js/components/layout.js` and call `await mountLayout(document, session)`. The homepage uses this approach. Pass `null` or omit the session for visitors.

## Boundaries

- Frontend only; no backend or database logic.
- One web project with static HTML, CSS, and ES6 modules.
- Pages and integration modules are placeholders for later feature implementation.
