<#
PC-opdracht 008: functioneel document van Start (Loek) en onze Start-plugins, per pagina.
Draait volledig lokaal (Ollama op 11435, qwen2.5-coder:14b). Niets gaat naar buiten. Hervatbaar: wat klaar is, wordt overgeslagen.

  pwsh docs/opdrachten/pc/functioneel.ps1                 # alles (duurt ~1-2 uur)
  pwsh docs/opdrachten/pc/functioneel.ps1 -Alleen Plugins # alleen de plugins

Stap 1: elke bron in stukken van ~10.000 tekens → per stuk aantekeningen (docs/functioneel/notities/, NIET in git).
Stap 2: per pagina/scherm de aantekeningen samenvoegen → docs/functioneel/start-functies.md (wel in git).
Regel: in eigen woorden beschrijven WAT de gebruiker kan, nooit code of teksten van Loek overnemen.
#>
param(
    [ValidateSet('Alles', 'Start', 'Plugins', 'Site')][string]$Alleen = 'Alles',
    [string]$Site = 'http://192.168.20.134:8000/',
    [string]$Model = 'qwen2.5-coder:14b',
    [string]$Loek = 'D:\Project\Start-plugin\Loek\Start_v26.11.30c\Start',
    [string]$Plugins = 'D:\Project\Start-plugin\src\Start\Start\Plugins',
    [int]$Stuk = 10000
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..\..')
$uit = Join-Path $root 'docs\functioneel'
$notities = Join-Path $uit 'notities'
New-Item -ItemType Directory -Force $notities | Out-Null

# Ollama (zelfde poort als aider.ps1; de server op 11434 hoort bij Prefect en blijft ongemoeid).
$basis = 'http://127.0.0.1:11435'
try { Invoke-RestMethod "$basis/api/version" -TimeoutSec 2 | Out-Null } catch {
    $oud = $env:OLLAMA_HOST; $env:OLLAMA_HOST = '127.0.0.1:11435'
    Start-Process (Join-Path $env:LOCALAPPDATA 'Programs\Ollama\ollama.exe') -ArgumentList 'serve' -WindowStyle Hidden
    $env:OLLAMA_HOST = $oud
    for ($i = 0; $i -lt 30; $i++) { try { Invoke-RestMethod "$basis/api/version" -TimeoutSec 2 | Out-Null; break } catch { Start-Sleep 1 } }
}

function Vraag([string]$prompt) {
    $body = @{ model = $Model; prompt = $prompt; stream = $false; options = @{ num_ctx = 8192; temperature = 0.2 } } | ConvertTo-Json -Depth 5
    for ($poging = 1; $poging -le 3; $poging++) {
        try { return (Invoke-RestMethod "$basis/api/generate" -Method Post -Body ([Text.Encoding]::UTF8.GetBytes($body)) -ContentType 'application/json' -TimeoutSec 900).response }
        catch { Write-Host "  opnieuw ($poging): $($_.Exception.Message)" -ForegroundColor Yellow; Start-Sleep 5 }
    }
    throw 'Ollama antwoordt niet.'
}

# Bronnen: (groep, bestand). Groep = Start of plugin-naam.
$bronnen = @()
if ($Alleen -in 'Alles', 'Start') {
    foreach ($f in 'Help_Handleiding.md.txt', 'Start.html', 'Start.py') { $bronnen += [pscustomobject]@{ Groep = 'Start'; Pad = Join-Path $Loek $f } }
}
if ($Alleen -in 'Alles', 'Plugins') {
    foreach ($d in Get-ChildItem $Plugins -Directory | Sort-Object Name) {
        foreach ($f in Get-ChildItem $d.FullName -Recurse -File -Include *.py, *.html, *.js, *.json, *.md | Where-Object { $_.FullName -notmatch '\\(__pycache__|node_modules)\\' } | Sort-Object FullName) {
            $bronnen += [pscustomobject]@{ Groep = "plugin-$($d.Name)"; Pad = $f.FullName }
        }
    }
}

# Draaiende Start, ALLEEN LEZEN: Edge zonder venster opent de pagina met een gewone GET en geeft de opgebouwde HTML.
# Er wordt NIETS geklikt of verstuurd (geen POST: nooit een NZB of spot posten). Uit de HTML alleen de bediening
# (knoppen, labels, keuzes, menu's, tooltips); spottitels en lange sleutelachtige reeksen gaan eruit.
if ($Alleen -in 'Alles', 'Site') {
    $ui = Join-Path $notities '_site-bediening.txt'
    if (-not (Test-Path $ui)) {
        $edge = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
        $profiel = Join-Path $env:TEMP 'nzbs-functioneel-edge'
        $h = & $edge --headless=new --disable-gpu --virtual-time-budget=15000 --user-data-dir=$profiel --dump-dom $Site 2>$null | Out-String
        $h = [regex]::Replace($h, '(?s)<(script|style|svg)\b.*?</\1>', ' ')
        $r = [Collections.Generic.List[string]]::new()
        foreach ($m in [regex]::Matches($h, '(?s)<(h1|h2|h4|button|label|option|legend|summary|th|a)\b[^>]*>(.*?)</\1>')) {
            $t = [Net.WebUtility]::HtmlDecode(([regex]::Replace($m.Groups[2].Value, '<[^>]+>', ' ') -replace '\s+', ' ').Trim())
            if ($t.Length -ge 2 -and $t.Length -le 120) { $r.Add("$($m.Groups[1].Value): $t") }
        }
        foreach ($m in [regex]::Matches($h, '\b(title|aria-label|placeholder)="([^"]{2,150})"')) { $r.Add("$($m.Groups[1].Value): $([Net.WebUtility]::HtmlDecode($m.Groups[2].Value))") }
        [IO.File]::WriteAllLines($ui, [string[]]($r | Select-Object -Unique | Where-Object { $_ -notmatch '[A-Za-z0-9+/_-]{24,}' }))
    }
    $bronnen += [pscustomobject]@{ Groep = 'Start'; Pad = $ui; Naam = 'Start__live-site' }
}

$opdracht = @'
Je leest een stuk broncode van een Nederlandse Usenet/Spotnet-app ("Start") of een plugin ervan.
Beschrijf in het NEDERLANDS en in EIGEN WOORDEN welke functies dit stuk de GEBRUIKER biedt.
Geef GEEN code, geen variabelenamen en geen letterlijke teksten uit de code.
Schrijf per functie één regel in precies dit formaat:
- [Pagina of scherm] Functie: wat de gebruiker kan doen of ziet | Instellingen: welke (of -) | Server: wat er op de achtergrond gebeurt (of -)
Wees UITGEBREID en CONCREET: elke knop, keuzelijst (met de mogelijke keuzes), schakelaar, standaardwaarde, grens,
melding en sneltoets is een eigen regel. Liever 30 precieze regels dan 5 algemene.
Gebruik als pagina bijvoorbeeld: Hoofdscherm, Zoeken, Filters, Spotdetail, Instellingen > <tab>, Watchlist, Ranglijst,
Downloads/SABnzbd, Speler, Pluginbeheer, of de naam van de plugin. Bevat dit stuk alleen opmaak of hulpcode zonder
functie voor de gebruiker, schrijf dan precies: GEEN
'@

# Stap 1: aantekeningen per stuk.
$teller = 0
foreach ($b in $bronnen) {
    $tekst = [IO.File]::ReadAllText($b.Pad)
    $naam = if ($b.PSObject.Properties['Naam']) { $b.Naam } else { ($b.Groep + '__' + ($b.Pad.Substring(([string]$(if ($b.Groep -eq 'Start') { $Loek } else { $Plugins })).Length).TrimStart('\') -replace '[\\/:]', '_')) }
    # Handleiding en site-bediening zijn compact en rijk: kleinere stukken (eigen bestandsnamen, oude notities blijven ongebruikt).
    $klein = $b.Pad -like '*Help_Handleiding*' -or $b.PSObject.Properties['Naam']
    $grootte = if ($klein) { 3000 } else { $Stuk }
    if ($klein) { $naam += '__fijn' }
    for ($i = 0; $i * $grootte -lt $tekst.Length; $i++) {
        $doel = Join-Path $notities ('{0}__{1:000}.md' -f $naam, $i)
        $teller++
        if (Test-Path $doel) { continue }
        $deel = $tekst.Substring($i * $grootte, [Math]::Min($grootte, $tekst.Length - $i * $grootte))
        Write-Host ("[{0}] {1} stuk {2}" -f $teller, $naam, $i) -ForegroundColor Cyan
        $antwoord = Vraag "$opdracht`n`nBron: $($b.Groep) / $([IO.Path]::GetFileName($b.Pad))`n---`n$deel`n---"
        [IO.File]::WriteAllText($doel, "<!-- $($b.Groep) | $([IO.Path]::GetFileName($b.Pad)) | stuk $i -->`n$antwoord`n")
    }
}

# Stap 2: regels verzamelen en per pagina samenvoegen.
$regels = foreach ($f in Get-ChildItem $notities -Filter *.md | Sort-Object Name) {
    $groep = ($f.Name -split '__')[0]
    foreach ($r in Get-Content $f.FullName) {
        # Het model laat de haken soms weg: "- [Pagina] Functie: …" en "- Pagina Functie: …" zijn allebei goed.
        if ($r -match '^\s*-\s*\[?(?<p>[^\]|]+?)\]?\s+(?<rest>Functie:.+)$') { [pscustomobject]@{ Groep = $groep; Pagina = $Matches.p.Trim(); Tekst = $Matches.rest.Trim() } }
    }
}
$doc = [Collections.Generic.List[string]]::new()
$doc.Add('# Functioneel overzicht: Start (Loek) en onze Start-plugins')
$doc.Add('')
$doc.Add("Gemaakt door de PC (lokaal model $Model) op $(Get-Date -Format 'yyyy-MM-dd'). In eigen woorden; geen code of teksten van Loek.")
$doc.Add('Doel: per pagina weten welke functies NZBstreamer moet hebben (vergelijk met docs/pva.md en docs/instellingen.md).')
$doc.Add('')
foreach ($g in $regels | Group-Object Groep | Sort-Object { if ($_.Name -eq 'Start') { '0' } else { $_.Name } }) {
    $doc.Add("## $(if ($g.Name -eq 'Start') { 'Start (Loek)' } else { 'Plugin: ' + $g.Name.Substring(7) })")
    $doc.Add('')
    foreach ($p in $g.Group | Group-Object Pagina | Sort-Object Name) {
        $samenvoeg = @'
Hieronder staan aantekeningen over functies van één pagina of scherm, uit verschillende stukken code.
Maak er één nette, ontdubbelde lijst van in het NEDERLANDS. Eén regel per functie, in dit formaat:
- **Functie**: wat de gebruiker kan doen of ziet. *Instellingen:* … *Server:* …
Laat "Instellingen" of "Server" weg als ze "-" zijn. Voeg niets toe dat niet in de aantekeningen staat. Geen code.
Wees VOLLEDIG: bewaar elk detail (keuzes, standaardwaarden, grenzen, varianten); voeg alleen echte dubbelingen samen.
'@
        $lijst = ($p.Group.Tekst | Select-Object -Unique) -join "`n"
        if ($lijst.Length -gt 20000) { $lijst = $lijst.Substring(0, 20000) }
        Write-Host "samenvoegen: $($g.Name) / $($p.Name)" -ForegroundColor Cyan
        $doc.Add("### $($p.Name)")
        $doc.Add('')
        $doc.Add((Vraag "$samenvoeg`n`nPagina: $($p.Name)`n---`n$lijst`n---").Trim())
        $doc.Add('')
    }
}
$doel = Join-Path $uit 'start-functies.md'
[IO.File]::WriteAllLines($doel, $doc)
Write-Host "Klaar: $doel" -ForegroundColor Green
