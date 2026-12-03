import { defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";

const realApi = process.env.EXORELEASE_API;
const realToken = process.env.EXORELEASE_TOKEN;

export default defineConfig({
  base: "/",
  plugins: [react()],
  build: {
    outDir: "../ExoRelease/wwwroot",
    emptyOutDir: true,
  },
  server: {
    proxy: realApi
      ? { "/api": { target: realApi, changeOrigin: true, headers: realToken ? { "X-Exo-Token": realToken } : {} } }
      : undefined,
  },
  test: {
    environment: "node",
    include: ["src/**/*.test.{ts,tsx}"],
  },
});
