/// <reference types="node" />
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { runInNewContext } from 'node:vm'
import { describe, expect, it } from 'vitest'

describe('PWA shell', () => {
  it('heeft naam, standalone-weergave en pictogrammen op 192 en 512 px', () => {
    const manifest = JSON.parse(readFileSync(resolve(process.cwd(), 'public/manifest.webmanifest'), 'utf8'))
    expect(manifest.name).toBe('NZBstreamer')
    expect(manifest.short_name).toBe('NZBstreamer')
    expect(manifest.display).toBe('standalone')
    expect(manifest.theme_color).toBe('#212529')
    expect(manifest.icons.map((icon: { sizes: string }) => icon.sizes)).toEqual(['192x192', '512x512'])
  })

  it('zet API-aanvragen nooit in de shell-cache', () => {
    const bron = readFileSync(resolve(process.cwd(), 'public/cachebeleid.js'), 'utf8')
    const zelf: { pwaMagShellCache?: (adres: string, oorsprong: string) => boolean } = {}
    runInNewContext(bron, { self: zelf, URL })
    const route = zelf.pwaMagShellCache!
    expect(route('/api/health', 'https://nzb.example')).toBe(false)
    expect(route('/api/stream/id', 'https://nzb.example')).toBe(false)
    expect(route('https://ander.example/assets/app.js', 'https://nzb.example')).toBe(false)
    expect(route('/assets/app.js', 'https://nzb.example')).toBe(true)
    expect(route('/', 'https://nzb.example')).toBe(true)
  })
})
