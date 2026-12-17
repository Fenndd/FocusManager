import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// The Tauri dev webview must not accidentally load another application if the port is occupied.
export default defineConfig({
  plugins: [react()],
  clearScreen: false,
  server: { host: "127.0.0.1", port: 1420, strictPort: true },
});
