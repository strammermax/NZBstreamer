import { spawn, spawnSync } from 'node:child_process'
import { createServer } from 'node:net'
import { existsSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { basename, join, resolve, sep } from 'node:path'

const argument = process.argv[2]
if (!argument) throw new Error('Gebruik: node deploy/browser-smoke.mjs <uitgepakte-map>')
const map = resolve(argument)
const serverPath = ['nzbstreamer-server.exe', 'nzbstreamer.exe', 'nzbstreamer'].map(name => join(map, name)).find(existsSync)
if (!serverPath) throw new Error(`Serverprogramma ontbreekt in ${map}`)

const chromePath = process.env.CHROME_PATH ?? [
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
].find(existsSync)
if (!chromePath) throw new Error('Chrome/Edge ontbreekt; stel CHROME_PATH in.')

async function vrijePoort() {
  const listener = createServer()
  await new Promise((resolve, reject) => listener.once('error', reject).listen(0, '127.0.0.1', resolve))
  const port = listener.address().port
  await new Promise(resolve => listener.close(resolve))
  return port
}
async function wachtTot(werk, omschrijving, tijd = 30_000) {
  const tot = Date.now() + tijd
  let laatste
  while (Date.now() < tot) {
    try { const waarde = await werk(); if (waarde) return waarde } catch (error) { laatste = error }
    await new Promise(resolve => setTimeout(resolve, 200))
  }
  throw new Error(`${omschrijving} werd niet gereed.${laatste ? ` ${laatste.message}` : ''}`)
}
function stop(child) {
  if (!child || child.exitCode !== null) return Promise.resolve()
  return new Promise(resolve => {
    child.once('exit', resolve)
    if (process.platform === 'win32') spawnSync('taskkill', ['/PID', String(child.pid), '/T', '/F'], { stdio: 'ignore', windowsHide: true })
    else child.kill('SIGTERM')
    setTimeout(resolve, 5_000).unref()
  })
}
function ruimTijdelijkeMap(pad, voorvoegsel) {
  const doel = resolve(pad)
  const wortel = resolve(tmpdir()) + sep
  if (!doel.startsWith(wortel) || !basename(doel).startsWith(voorvoegsel)) return
  try {
    rmSync(doel, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 })
  } catch (error) {
    console.warn(`Tijdelijke rooktestmap kon niet worden verwijderd: ${doel} (${error.code ?? error.message})`)
  }
}

const appPort = await vrijePoort()
const debugPort = await vrijePoort()
const dataMap = mkdtempSync(join(tmpdir(), 'nzbstreamer-browser-smoke-'))
writeFileSync(join(dataMap, 'installatie-wizard-open'), '')
const server = spawn(serverPath, ['--urls', `http://127.0.0.1:${appPort}`, '--Data', dataMap], { cwd: map, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'] })
let serverLog = ''
server.stdout.on('data', data => { serverLog += data.toString() })
server.stderr.on('data', data => { serverLog += data.toString() })
const browserDataMap = mkdtempSync(join(tmpdir(), 'nzbstreamer-chrome-smoke-'))
const browser = spawn(chromePath, [
  '--headless=new', '--no-first-run', '--no-default-browser-check', '--disable-gpu',
  `--remote-debugging-port=${debugPort}`, `--user-data-dir=${browserDataMap}`,
  'about:blank',
], { windowsHide: true, stdio: 'ignore' })

let socket
try {
  try { await wachtTot(async () => (await fetch(`http://127.0.0.1:${appPort}/api/health`)).ok, 'Servergezondheid') }
  catch (error) { throw new Error(`${error.message}\n${serverLog.replace(/(Eenmalige installatiecode:\s*)\S+/gi, '$1[verwijderd]')}`) }
  const target = await wachtTot(async () => {
    const response = await fetch(`http://127.0.0.1:${debugPort}/json/new?about:blank`, { method: 'PUT' })
    return response.ok ? response.json() : null
  }, 'Chrome DevTools')
  socket = new WebSocket(target.webSocketDebuggerUrl)
  await new Promise((resolve, reject) => { socket.addEventListener('open', resolve, { once: true }); socket.addEventListener('error', reject, { once: true }) })
  let id = 0
  const pending = new Map()
  socket.addEventListener('message', event => {
    const message = JSON.parse(event.data)
    if (message.id && pending.has(message.id)) { pending.get(message.id)(message); pending.delete(message.id) }
  })
  const call = (method, params = {}) => new Promise(resolve => {
    const current = ++id
    pending.set(current, resolve)
    socket.send(JSON.stringify({ id: current, method, params }))
  })
  const evaluate = async expression => {
    const reply = await new Promise(resolve => {
      const current = ++id
      pending.set(current, resolve)
      socket.send(JSON.stringify({ id: current, method: 'Runtime.evaluate', params: { expression, returnByValue: true } }))
    })
    return reply.result?.result?.value
  }
  await call('Page.enable')
  await call('Runtime.enable')
  await call('Page.addScriptToEvaluateOnNewDocument', { source: `(() => {
    const origineel = window.fetch.bind(window)
    const id = 'browser-smoke@test'
    const spot = { messageId: id, titel: 'Browser smoke proef', beschrijving: 'Lokale proefspot', tag: 'smoke', poster: 'Smoke', website: null, categorie: 0, subCats: ['a9'], grootte: 1200000, bestandsnaam: 'Browser.smoke.2026.mp4', nzb: ['smoke'], afbeelding: [], afbeeldingUrl: null, afbeeldingBreedte: null, afbeeldingHoogte: null, geverifieerd: true, spotterId: 'smoke', datum: '2026-12-08T12:00:00Z' }
    const nzb = { id: 'browser-smoke-nzb', bestanden: [{ naam: 'Browser.smoke.2026.mp4', grootte: 1200000, segmenten: 1, ontbrekend: 0 }], video: 'Browser.smoke.2026.mp4', wachtwoord: false }
    const json = (data, status = 200) => new Response(JSON.stringify(data), { status, headers: { 'Content-Type': 'application/json' } })
    window.fetch = async (input, init = {}) => {
      const url = new URL(typeof input === 'string' ? input : input.url, location.href)
      const method = (init.method || (typeof input === 'string' ? 'GET' : input.method) || 'GET').toUpperCase()
      const path = decodeURIComponent(url.pathname)
      const delen = path.split('/').filter(Boolean)
      if (path === '/api/spots' && method === 'GET') return json({ totaal: 1, spots: [{ messageId: id, titel: spot.titel, tag: spot.tag, poster: spot.poster, categorie: 0, subCats: spot.subCats, grootte: spot.grootte, datum: spot.datum, spotterId: spot.spotterId, reacties: 0, versies: 1 }] })
      if (path === '/api/spots/info' && method === 'POST') return json([{ messageId: id, info: null }])
      if (delen[1] === 'spots' && delen[2] === id) {
        if (delen.length === 3 && method === 'GET') return json(spot)
        if (delen[3] === 'extra') return json({ regie: [], cast: [], verwant: [] })
        if (delen[3] === 'reacties') return json([])
        if (delen[3] === 'nzb' && method === 'POST') return json(nzb)
      }
      if (path === '/api/plugins' || path === '/api/plugin/acties') return json([])
      if (path.startsWith('/api/stream/') && path.endsWith('/ondertitels')) return json([])
      if (delen[1] === 'nzb' && delen[2] === nzb.id && method === 'GET') return json(nzb)
      if (delen[1] === 'download' && delen[2] === nzb.id && method === 'GET') return json({ fase: 'klaar', procent: 100, melding: null, wachtwoordNodig: false, video: nzb.video, grootte: nzb.bestanden[0].grootte, gedaan: nzb.bestanden[0].grootte, totaal: nzb.bestanden[0].grootte })
      return origineel(input, init)
    }
  })()` })
  const url = `http://127.0.0.1:${appPort}/#/`
  const nav = ++id
  const navigated = new Promise(resolve => { pending.set(nav, resolve); socket.send(JSON.stringify({ id: nav, method: 'Page.navigate', params: { url } })) })
  await navigated
  await wachtTot(() => evaluate("document.readyState === 'complete'"), 'Pagina laden')
  await wachtTot(() => evaluate("document.body.innerText.includes('NZBstreamer instellen')"), 'Eerste-keer-wizard')
  const klik = async tekst => evaluate(`(() => { const knop = [...document.querySelectorAll('button')].find(x => x.textContent.trim() === ${JSON.stringify(tekst)} && !x.disabled); if (!knop) return false; knop.click(); return true })()`)
  for (let stap = 0; stap < 6; stap++) {
    const knopTekst = stap === 0 ? 'Nieuw instellen' : 'Verder'
    await wachtTot(() => evaluate(`Boolean([...document.querySelectorAll('button')].find(x => x.textContent.trim() === ${JSON.stringify(knopTekst)} && !x.disabled))`), `Wizardstap ${stap + 1}`)
    if (!await klik(knopTekst)) throw new Error(`Wizardstap ${stap + 1} kon niet worden bevestigd.`)
    await wachtTot(() => evaluate(`document.body.innerText.includes('Stap ${stap + 2} van 7') || document.body.innerText.includes('Naar NZBstreamer')`), `Wizardstap ${stap + 2}`)
  }
  await wachtTot(() => evaluate("Boolean([...document.querySelectorAll('button')].find(x => x.textContent.includes('Naar NZBstreamer') && !x.disabled))"), 'Wizard afronden')
  if (!await klik('Naar NZBstreamer')) throw new Error('De wizard kon niet worden afgerond.')
  await wachtTot(() => evaluate("Boolean(document.querySelector('input[type=search]'))"), 'Spotslijst')
  await wachtTot(() => evaluate("document.body.innerText.includes('Browser smoke proef')"), 'Testspot')
  const detail = ++id
  await evaluate("(() => { const link = [...document.querySelectorAll('a')].find(x => x.getAttribute('aria-label') === 'Open Browser smoke proef'); if (!link) return false; link.click(); return true })()")
  await wachtTot(() => evaluate("location.hash.includes('/detail/browser-smoke%40test') && document.body.innerText.includes('Browser smoke proef')"), 'Spotdetail')
  await wachtTot(() => evaluate("[...document.querySelectorAll('button')].some(x => x.textContent.includes('Afspelen'))"), 'Afspelen-knop')
  if (!await klik('Afspelen')) throw new Error('De testspot heeft geen knop Afspelen.')
  await wachtTot(() => evaluate("location.hash.includes('/afspelen/browser-smoke-nzb') && Boolean(document.querySelector('video'))"), 'Webspeler')
  console.log('Browserrooktest geslaagd: eerste-keer-wizard doorlopen, testspot geopend en in de webspeler aangekomen.')
} finally {
  socket?.close()
  await Promise.all([stop(browser), stop(server)])
  ruimTijdelijkeMap(dataMap, 'nzbstreamer-browser-smoke-')
  ruimTijdelijkeMap(browserDataMap, 'nzbstreamer-chrome-smoke-')
}
