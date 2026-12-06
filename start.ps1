# Start NZBstreamer om te ontwikkelen/testen: server (poort 8100) en webclient (poort 5173), elk in een eigen venster.
#   pwsh start.ps1            server + webclient
#   pwsh start.ps1 -Alleen server|web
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
Write-Host ''
Write-Host 'Open http://localhost:5173 in je browser. Stoppen: sluit de vensters.'
