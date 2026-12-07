importScripts('/cachebeleid.js')

var CACHE_PREFIX = 'nzbstreamer-shell-'
var CACHE_NAME = CACHE_PREFIX + '__BUILD_VERSION__'

self.addEventListener('install', function (event) {
  event.waitUntil((async function () {
    var antwoord = await fetch('/', { cache: 'reload' })
    var html = await antwoord.clone().text()
    var bestanden = Array.from(html.matchAll(/(?:src|href)="([^"]+\.(?:js|css))"/g), function (match) { return match[1] })
    var cache = await caches.open(CACHE_NAME)
    await cache.put('/', antwoord)
    await cache.addAll(['/manifest.webmanifest', '/cachebeleid.js', '/icons/icon-192.svg', '/icons/icon-512.svg', '/icons/sprite.svg'].concat(bestanden))
  })())
})

self.addEventListener('activate', function (event) {
  event.waitUntil((async function () {
    var sleutels = await caches.keys()
    await Promise.all(sleutels.filter(function (sleutel) { return sleutel.startsWith(CACHE_PREFIX) && sleutel !== CACHE_NAME }).map(function (sleutel) { return caches.delete(sleutel) }))
    await self.clients.claim()
  })())
})

self.addEventListener('message', function (event) {
  if (event.data && event.data.type === 'SKIP_WAITING') self.skipWaiting()
})

self.addEventListener('fetch', function (event) {
  if (event.request.method !== 'GET' || !self.pwaMagShellCache(event.request.url, self.location.origin)) return
  event.respondWith((async function () {
    var cache = await caches.open(CACHE_NAME)
    var gevonden = await cache.match(event.request, { ignoreSearch: true })
    if (gevonden) return gevonden
    if (event.request.mode === 'navigate') return (await cache.match('/')) || fetch(event.request)
    return fetch(event.request)
  })())
})
