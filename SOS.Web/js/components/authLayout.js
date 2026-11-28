import { mountLayout } from "./layout.js?v=20261116.2";
import { clearAuthSession } from "../api/apiClient.js";

// A login screen is an explicit guest entry point. Clear any stale browser
// credentials before its public navigation can lead back into the application.
if (document.body.classList.contains("login-page")) clearAuthSession();

// Authentication screens use the public header/footer without requiring a session.
mountLayout().catch((error) => {
  console.error("Could not load authentication navigation.", error);
});
