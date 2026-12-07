/// <reference types="vitest/config" />
import { createHash } from 'node:crypto'
import { readFileSync, writeFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

function versionServiceWorker() {
  return {
    name: 'version-service-worker',
    apply: 'build' as const,
    enforce: 'post' as const,
    closeBundle() {
      const map = resolve(process.cwd(), 'dist')
      const html = readFileSync(resolve(map, 'index.html'))
      const hash = createHash('sha256').update(html).digest('hex').slice(0, 12)
      const worker = readFileSync(resolve(process.cwd(), 'public/sw.js'), 'utf8')
      writeFileSync(resolve(map, 'sw.js'), worker.replace('__BUILD_VERSION__', hash))
    },
  }
}

// Ontwikkelen: `npm run dev` stuurt /api door naar de server op 8100.
export default defineConfig({
  plugins: [react(), versionServiceWorker()],
  server: { proxy: { '/api': 'http://127.0.0.1:8100' } },
  build: { outDir: 'dist', sourcemap: false },
  test: { environment: 'jsdom', setupFiles: ['./src/test/setup.ts'], css: false },
})
