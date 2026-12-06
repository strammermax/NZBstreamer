# Start NZBstreamer om te ontwikkelen/testen: server (poort 8100) en webclient (poort 5173), elk in een eigen venster.
#   pwsh start.ps1            server + webclient
#   pwsh start.ps1 -Alleen server|web
# Opent daarna zelf de browser. Of dubbelklik start.cmd.
# Gegevens (instellingen, spots.db, NZB's, downloads): src/NZBstreamer.Server/bin/Release/net10.0/data
param([ValidateSet('beide', 'server', 'web')][string]$Alleen = 'beide')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

function Test-Poort([int]$p) { [bool](Get-NetTCPConnection -LocalPort $p -State Listen -ErrorAction SilentlyContinue) }

if ($Alleen -in 'beide', 'server') {
    if (Test-Poort 8100) { Write-Host 'Server draait al op poort 8100 (eerst dat venster sluiten om te herstarten).' -ForegroundColor Yellow }
    else {
        Start-Process pwsh -WorkingDirectory $root -ArgumentList '-NoExit', '-Command',
            'dotnet run -c Release --project src/NZBstreamer.Server -- --urls http://0.0.0.0:8100'
        Write-Host 'Server start op http://localhost:8100 (eerste keer bouwen duurt even).'
    }
}
if ($Alleen -in 'beide', 'web') {
    if (Test-Poort 5173) { Write-Host 'Webclient draait al op poort 5173.' -ForegroundColor Yellow }
    else {
        if (-not (Test-Path "$root/web/node_modules")) { Push-Location "$root/web"; npm ci; Pop-Location }
        Start-Process pwsh -WorkingDirectory "$root/web" -ArgumentList '-NoExit', '-Command', 'npm run dev -- --port 5173 --strictPort'
        Write-Host 'Webclient start op http://localhost:5173'
    }
}
# Wachten tot alles luistert (max 3 minuten: de eerste keer bouwen duurt even), dan de browser openen.
$adres = if ($Alleen -eq 'server') { 'http://localhost:8100' } else { 'http://localhost:5173' }
$poorten = switch ($Alleen) { 'server' { , 8100 } 'web' { , 5173 } default { 8100, 5173 } }
Write-Host 'Wachten tot alles klaar is…'
for ($i = 0; $i -lt 180 -and @($poorten | Where-Object { -not (Test-Poort $_) }).Count -gt 0; $i++) { Start-Sleep 1 }
if (@($poorten | Where-Object { -not (Test-Poort $_) }).Count -gt 0) {
    Write-Host 'Nog niet alles draait; kijk in de vensters voor fouten. De browser opent toch.' -ForegroundColor Yellow
}
Start-Process $adres
Write-Host "Geopend: $adres. Stoppen: sluit de vensters."
