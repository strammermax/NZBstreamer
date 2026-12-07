<#
Lokale pipeline: dezelfde stappen als .github/workflows/ci.yml.

  pwsh build.ps1            # tests + (als het kan) Windows-AOT + Docker
  pwsh build.ps1 -Snel      # alleen de NUnit-tests

Stappen die hier niet kunnen, worden overgeslagen met een melding (geen fout):
  - Windows-AOT: Visual Studio C++-buildtools nodig ("Desktop development with C++")
  - Docker (Linux-AOT + image): Docker Desktop moet draaien
#>
param([switch]$Snel)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location $PSScriptRoot
$resultaat = [ordered]@{}

function Stap($naam, [scriptblock]$werk) {
    Write-Host "==> $naam" -ForegroundColor Cyan
    $klok = [Diagnostics.Stopwatch]::StartNew()
    & $werk
    $resultaat[$naam] = "ok ($([int]$klok.Elapsed.TotalSeconds) s)"
}

function Rooktest($url) {
    for ($i = 0; $i -lt 30; $i++) {
        try { $r = Invoke-RestMethod "$url/api/health" -TimeoutSec 2; if ($r.status -eq 'ok') { return } } catch { }
        Start-Sleep -Seconds 1
    }
    throw "Rooktest mislukt: $url/api/health"
}

Stap 'NUnit-tests' { dotnet test -c Release --nologo }
Stap 'Webclient (lint, tests, build)' {
    Push-Location web
    try {
        $stempel = 'node_modules/.package-lock.json'
        if (-not (Test-Path $stempel) -or (Get-Item package-lock.json).LastWriteTime -gt (Get-Item $stempel).LastWriteTime) { npm ci --silent }
        npm run lint
        npm test --if-present   # de nieuwe webclient heeft nog geen tests
        npm run build
    } finally { Pop-Location }
}

if (-not $Snel) {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    $cpp = (Test-Path $vswhere) -and (& $vswhere -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath)
    if ($cpp) {
        Stap 'AOT win-x64' {
            $uit = Join-Path $PSScriptRoot 'out/win-x64'
            dotnet publish src/NZBstreamer.Server -c Release -r win-x64 -o $uit --nologo
            $p = Start-Process (Join-Path $uit 'nzbstreamer.exe') -ArgumentList '--urls', 'http://127.0.0.1:8199' -PassThru -WindowStyle Hidden
            try { Rooktest 'http://127.0.0.1:8199' } finally { Stop-Process $p -Force }
            Write-Host ("    nzbstreamer.exe: {0:N1} MB" -f ((Get-Item (Join-Path $uit 'nzbstreamer.exe')).Length / 1MB))
        }
    } else {
        $resultaat['AOT win-x64'] = 'overgeslagen (geen C++-buildtools)'
    }

    $dockerAan = $false
    try { docker info *> $null; $dockerAan = $true } catch { }
    if ($dockerAan) {
        Stap 'Docker (Linux-AOT)' {
            docker build -t nzbstreamer:lokaal .
            docker rm -f nzbstreamer-rook *> $null
            docker run -d --name nzbstreamer-rook -p 8198:8100 nzbstreamer:lokaal | Out-Null
            try { Rooktest 'http://127.0.0.1:8198' } finally { docker rm -f nzbstreamer-rook | Out-Null }
            Write-Host "    image: $(docker images nzbstreamer:lokaal --format '{{.Size}}')"
        }
    } else {
        $resultaat['Docker (Linux-AOT)'] = 'overgeslagen (Docker draait niet)'
    }
}

Write-Host ''
$resultaat.GetEnumerator() | ForEach-Object { Write-Host ("{0,-22} {1}" -f $_.Key, $_.Value) }
