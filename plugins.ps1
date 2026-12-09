# Maakt installatie-ZIP's van de plugins in src/Plugins, om bij Plugins -> "Plugin installeren" te kiezen.
#   pwsh plugins.ps1                  alle plugins (behalve het voorbeeld), voor deze PC (.NET 10 nodig)
#   pwsh plugins.ps1 -Aot -Rid linux-x64   los draaiende AOT-versie (C++-buildtools of Linux nodig)
param([string]$Rid, [switch]$Aot, [string]$Uit = (Join-Path $PSScriptRoot 'dist/plugins'))
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
if (-not $Rid) { $Rid = if ($IsWindows) { 'win-x64' } elseif ((uname -m) -eq 'aarch64') { 'linux-arm64' } else { 'linux-x64' } }
New-Item -ItemType Directory -Force $Uit | Out-Null
$catalogusPlugins = [Collections.Generic.List[object]]::new()
foreach ($map in Get-ChildItem (Join-Path $PSScriptRoot 'src/Plugins') -Directory | Where-Object Name -ne 'Voorbeeld') {
    $manifest = Get-Content (Join-Path $map.FullName 'plugin.json') -Raw | ConvertFrom-Json
    $tmp = Join-Path ([IO.Path]::GetTempPath()) "nzbs-plugin-$($manifest.id)-$([guid]::NewGuid().ToString('N'))"
    # WinFsp (PlexStreamer) kan niet met AOT: die plugin wordt dan een gewone zelfstandige versie.
    $geenAot = [bool](Get-ChildItem $map.FullName -Filter *.csproj | Select-String -Pattern 'winfsp' -Quiet)
    $opties = if (-not $Aot) { @('-p:PublishAot=false', '--self-contained', 'false') } elseif ($geenAot) { @('-p:PublishAot=false', '--self-contained', 'true') } else { @() }
    if ($Aot) { dotnet publish $map.FullName -c Release -r $Rid -o $tmp @opties | Out-Null }
    else { dotnet publish $map.FullName -c Release -o $tmp @opties | Out-Null }
    Get-ChildItem $tmp -Include *.pdb, *.dbg -Recurse | Remove-Item
    if (-not $Aot) {
        $ondersteund = @('win-x64', 'win-arm64', 'linux-x64', 'linux-arm64')
        $runtimes = Join-Path $tmp 'runtimes'
        if (Test-Path -LiteralPath $runtimes) {
            Get-ChildItem -LiteralPath $runtimes -Directory | Where-Object Name -NotIn $ondersteund | Remove-Item -Recurse -Force
        }
    }
    $ridNaam = if ($Aot) { "-$Rid" } else { '' }
    $zip = Join-Path $Uit "plugin-$($manifest.id)-$($manifest.versie)$ridNaam.zip"
    if (Test-Path $zip) { Remove-Item $zip }
    Compress-Archive -Path (Join-Path $tmp '*') -DestinationPath $zip
    Remove-Item $tmp -Recurse -Force
    $catalogusPlugins.Add([pscustomobject]@{
        id = $manifest.id
        naam = $manifest.naam
        versie = $manifest.versie
        bestand = [IO.Path]::GetFileName($zip)
        bytes = (Get-Item -LiteralPath $zip).Length
        sha256 = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    })
    Write-Host "Gemaakt: $zip"
}
$catalogus = [ordered]@{ schemaVersie = 1; sleutelId = $null; handtekening = $null; plugins = @($catalogusPlugins) }
$catalogus | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $Uit 'plugins-catalogus.json') -Encoding utf8NoBOM
Write-Host "Gemaakt: $(Join-Path $Uit 'plugins-catalogus.json') (ondertekeningssleutel bewust leeg)"
