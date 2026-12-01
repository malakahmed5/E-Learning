/// <reference types="vitest" />
import { cpSync, createReadStream, existsSync, statSync } from "node:fs";
import { join, normalize, resolve } from "node:path";
import { defineConfig, type Plugin } from "vite";
import react from "@vitejs/plugin-react";

// pdf.js (PDF exams) needs its font and character-map files for PDFs that do not carry their own fonts
// (Arabic PDFs often need the character maps). They are served from the package at /pdfjs/ while developing
// and copied next to the built website.
function pdfjsAssets(): Plugin {
  const source = resolve(__dirname, "node_modules/pdfjs-dist");
  const folders = ["cmaps", "standard_fonts"];
  return {
    name: "pdfjs-assets",
    configureServer(server) {
      server.middlewares.use("/pdfjs", (request, response, next) => {
        const path = normalize(decodeURIComponent((request.url ?? "").split("?")[0])).replace(/^[\\/]+/, "");
        const folder = path.split(/[\\/]/)[0];
        const file = join(source, path);
        if (!folders.includes(folder) || !file.startsWith(source) || !existsSync(file) || !statSync(file).isFile()) {
          next();
          return;
        }
        response.setHeader("Content-Type", "application/octet-stream");
        createReadStream(file).pipe(response);
      });
    },
    writeBundle(options) {
      const out = options.dir ?? resolve(__dirname, "dist");
      for (const folder of folders) cpSync(join(source, folder), join(out, "pdfjs", folder), { recursive: true });
    },
  };
}

// During development the website runs on port 5173 and the API on port 5241.
// The proxy sends every "/api" call to the API, so the browser sees one address
// and no cross-site (CORS) setup is needed while developing.
export default defineConfig({
  plugins: [react(), pdfjsAssets()],
  server: {
    port: 5173,
    proxy: {
      "/api": {
        target: process.env.API_URL ?? "http://localhost:5241",
        changeOrigin: true,
      },
    },
  },
  test: {
    // Unit tests live next to the code. The browser tests in "e2e" are run by Playwright, not here.
    include: ["src/**/*.test.ts"],
  },
});
