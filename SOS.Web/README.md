# SOS.Web

Static client-side web application for the Community Emergency Support and Safety Alert System.

## Architecture

The browser loads an HTML page, which delegates user interactions to JavaScript services. Services call API modules, and API modules use the shared REST client to communicate with `SOS.API`. Realtime events are received through the SignalR client module.

## Run locally

Serve this directory with any static HTTP server. ES modules and HTML component loading do not work reliably when pages are opened directly with the `file://` protocol.

Configure the backend addresses in `config/apiConfig.js`. Authentication, User management,
Staff management, and Safety Circle pages call the corresponding `SOS.API` endpoints.

The shared sign-in page supports both account families:

- `USER`: Customer and Supporter accounts.
- `STAFF`: Dispatcher, MapModerator, and Administrator accounts.

Only Administrator staff accounts can access User management and Staff management.

## Boundaries

- Frontend only; no backend or database logic.
- One web project with static HTML, CSS, and ES6 modules.
- Pages and integration modules are placeholders for later feature implementation.
