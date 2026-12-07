import {defineConfig} from 'vite'
import react from '@vitejs/plugin-react'
import {resolve} from 'node:path'
import {basePath} from "./src/helpers";

// https://vite.dev/config/
export default defineConfig({
    base: basePath,
    // /api gaat naar de NZBstreamer-server
    server: {proxy: {'/api': 'http://127.0.0.1:8100'}},
    plugins: [react()],
    resolve: {
        alias: {
            "@": resolve(__dirname, "src"),
        },
    },
})
