import {defineConfig} from 'vitest/config'
import react from '@vitejs/plugin-react'
import {resolve} from 'node:path'
import {basePath} from "./src/helpers";

// https://vite.dev/config/
export default defineConfig({
    base: basePath,
    // /api gaat naar de NZBstreamer-server
    server: {// changeOrigin uit: de server vergelijkt Origin met Host (controle bij aanmelden).
    proxy: { '/api': { target: 'http://127.0.0.1:8100', changeOrigin: false } }},
    plugins: [react()],
    test: { environment: 'jsdom', setupFiles: './src/test/setup.ts', restoreMocks: true },
    resolve: {
        alias: {
            "@": resolve(__dirname, "src"),
        },
    },
})
