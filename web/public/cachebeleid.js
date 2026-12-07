/* Gedeeld door de service worker en de Vitest-routeproef. */
(function (root) {
  root.pwaMagShellCache = function (adres, oorsprong) {
    var url = new URL(adres, oorsprong)
    if (url.origin !== oorsprong || url.pathname.startsWith('/api/')) return false
    return url.pathname === '/' || url.pathname === '/index.html' || url.pathname === '/manifest.webmanifest' ||
      url.pathname === '/cachebeleid.js' || url.pathname.startsWith('/assets/') || url.pathname.startsWith('/icons/')
  }
})(self)
