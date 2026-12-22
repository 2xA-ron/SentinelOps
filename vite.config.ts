// @lovable.dev/vite-tanstack-config already includes the TanStack Start, React, Tailwind,
// tsconfig-paths and Nitro plugins, VITE_* env injection and the "@" path alias — do NOT
// add them manually or the app will break with duplicate plugins.
import { defineConfig } from "@lovable.dev/vite-tanstack-config";

export default defineConfig({
  tanstackStart: {
    // Use src/server.ts (SSR error wrapper + optional /api proxy) as the server entry.
    server: { entry: "server" },
  },
});
