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
    test: {
        environment: 'jsdom', setupFiles: './src/test/setup.ts', restoreMocks: true,
        coverage: {
            provider: 'v8',
            // Dekking telt alleen onze eigen, gebruikte code; de SmartAdmin-sjabloonpagina's die nergens
            // aan geroute zijn (zie src/routes/index.tsx) tellen niet mee totdat ze zijn opgeruimd.
            include: ['src/**/*.{ts,tsx}'],
            exclude: [
                'src/views/dashboards/**', 'src/views/landing/**', 'src/views/tables/**', 'src/views/tanstack-tables/**',
                'src/views/user-profile/**', 'src/views/error/**', 'src/views/other-pages/blank-page/**',
                'src/views/auth/forgot-password/**', 'src/views/auth/lockscreen/**', 'src/views/auth/two-factor/**',
                'src/**/*.test.{ts,tsx}', 'src/main.tsx', 'src/vite-env.d.ts',
            ],
        },
    },
    resolve: {
        alias: {
            "@": resolve(__dirname, "src"),
        },
    },
})
