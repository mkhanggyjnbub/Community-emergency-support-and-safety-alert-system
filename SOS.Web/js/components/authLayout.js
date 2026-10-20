import { mountLayout } from "./layout.js";

// Authentication screens use the public header/footer without requiring a session.
mountLayout().catch((error) => {
  console.error("Could not load authentication navigation.", error);
});
