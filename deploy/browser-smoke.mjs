import { spawn, spawnSync } from 'node:child_process'
import { createServer } from 'node:net'
import { existsSync, mkdtempSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

const map = process.argv[2]
if (!map) throw new Error('Gebruik: node deploy/browser-smoke.mjs <uitgepakte-map>')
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

const appPort = await vrijePoort()
const debugPort = await vrijePoort()
const dataMap = mkdtempSync(join(tmpdir(), 'nzbstreamer-browser-smoke-'))
writeFileSync(join(dataMap, 'settings.json'), JSON.stringify({ verbindingen: { host: '', poort: 563, ssl: true, maxVerbindingen: 2, syncVerbindingen: 1 }, achtergrond: { periodeDagen: 30, afbeeldingen: false, beschrijvingen: false, reacties: false, syncMinuten: 0 } }))
const server = spawn(serverPath, ['--urls', `http://127.0.0.1:${appPort}`, '--Data', dataMap], { cwd: map, windowsHide: true, stdio: 'ignore' })
const browser = spawn(chromePath, [
  '--headless=new', '--no-first-run', '--no-default-browser-check', '--disable-gpu',
  `--remote-debugging-port=${debugPort}`, `--user-data-dir=${mkdtempSync(join(tmpdir(), 'nzbstreamer-chrome-smoke-'))}`,
  'about:blank',
], { windowsHide: true, stdio: 'ignore' })

let socket
try {
  await wachtTot(async () => (await fetch(`http://127.0.0.1:${appPort}/api/health`)).ok, 'Servergezondheid')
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
  const call = method => new Promise(resolve => {
    const current = ++id
    pending.set(current, resolve)
    socket.send(JSON.stringify({ id: current, method }))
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
  const url = `http://127.0.0.1:${appPort}/#/`
  const nav = ++id
  const navigated = new Promise(resolve => { pending.set(nav, resolve); socket.send(JSON.stringify({ id: nav, method: 'Page.navigate', params: { url } })) })
  await navigated
  await wachtTot(() => evaluate("document.readyState === 'complete'"), 'Pagina laden')
  await wachtTot(() => evaluate("Boolean(document.querySelector('input[type=search]'))"), 'Zoekscherm')
  const input = "document.querySelector('input[type=search]')"
  await evaluate(`(() => { const el = ${input}; const set = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set; set.call(el, 'Dune'); el.dispatchEvent(new Event('input', { bubbles: true })); return el.value === 'Dune' })()`)
  await wachtTot(() => evaluate("[...performance.getEntriesByType('resource')].some(x => x.name.includes('/api/spots'))"), 'Zoekaanvraag')
  const detail = ++id
  const detailNav = new Promise(resolve => { pending.set(detail, resolve); socket.send(JSON.stringify({ id: detail, method: 'Page.navigate', params: { url: `http://127.0.0.1:${appPort}/#/detail/browser-smoke@test` } })) })
  await detailNav
  await wachtTot(() => evaluate("document.body.innerText.includes('Spot laden') || Boolean(document.querySelector('[role=alert]'))"), 'Spotdetail')
  console.log('Browserrooktest geslaagd: app gestart, spots gezocht en spotdetail geopend.')
} finally {
  socket?.close()
  await Promise.all([stop(browser), stop(server)])
}
