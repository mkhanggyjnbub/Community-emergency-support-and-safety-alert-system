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
