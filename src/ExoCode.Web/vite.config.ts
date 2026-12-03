import { defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";
import { mockApi } from "./mock/mockApi";

const realApi = process.env.EXOCODE_API;
const realToken = process.env.EXOCODE_TOKEN;

export default defineConfig({
  base: "/",
  plugins: [react(), ...(realApi ? [] : [mockApi()])],
  build: {
    outDir: "../ExoCode/wwwroot",
    emptyOutDir: true,
    chunkSizeWarningLimit: 1500,
  },
  server: {
    proxy: realApi
      ? {
          "/api": {
            target: realApi,
            changeOrigin: true,
            headers: realToken ? { "X-ExoCode-Token": realToken } : {},
          },
        }
      : undefined,
  },
  test: {
    environment: "node",
    include: ["src/**/*.test.{ts,tsx}", "mock/**/*.test.ts"],
  },
});
