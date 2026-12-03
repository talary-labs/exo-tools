import { defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";

const realApi = process.env.EXOINVESTIGATE_API;
const realToken = process.env.EXOINVESTIGATE_TOKEN;

export default defineConfig({
  base: "/",
  plugins: [react()],
  build: {
    outDir: "../ExoInvestigate/wwwroot",
    emptyOutDir: true,
    // ECharts makes one large file; the page is served from this machine, so size matters little.
    chunkSizeWarningLimit: 1500,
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
