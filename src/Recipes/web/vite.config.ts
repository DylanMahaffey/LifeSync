import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

export default defineConfig({
  plugins: [react()],
  build: { outDir: "../wwwroot", emptyOutDir: true },
  test: {
    environment: "jsdom", // A simulated browser, so tests can check what a page shows.
    globals: true, // Lets Testing Library clear the page after each test.
  },
});
