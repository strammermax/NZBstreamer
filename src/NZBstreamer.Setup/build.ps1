param(
    [Parameter(Mandatory = $true)][string]$PublishDir,
    [Parameter(Mandatory = $true)][string]$OutputPath,
    [string]$Version = '2026.01.01'
)

$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $PublishDir).Path
$destination = [IO.Path]::GetFullPath($OutputPath)
if (-not (Test-Path -LiteralPath (Join-Path $source 'nzbstreamer.exe')) -or
    -not (Test-Path -LiteralPath (Join-Path $source 'nzbstreamer-server.exe')) -or
    -not (Test-Path -LiteralPath (Join-Path $source 'wwwroot\index.html'))) {
    throw 'PublishDir moet trayprogramma, server en webclient bevatten.'
}
if ($Version -notmatch '^(\d{4})\.(\d{1,2})\.(\d{1,2})(?:\.(\d+))?$') { throw 'Version moet de datumvorm jjjj.mm.dd[.volgnummer] hebben.' }
$jaar = [int]$Matches[1] % 100
$maand = [int]$Matches[2]
$dag = [int]$Matches[3]
$volgnummer = if ($Matches[4]) { [int]$Matches[4] } else { 1 }
if ($maand -notin 1..12 -or $dag -notin 1..31 -or $volgnummer -notin 1..99) { throw 'Datumversie bevat een ongeldige maand, dag of volgnummer.' }
$productVersion = '{0}.{1}.{2}' -f $jaar, $maand, ($dag * 100 + $volgnummer)
$wix = Get-Command wix -ErrorAction SilentlyContinue
if (-not $wix) { throw 'Installeer WiX Toolset CLI 5.0.2 voordat je de MSI bouwt.' }

$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$stage = Join-Path $tempRoot ('nzbstreamer-msi-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    $payload = Join-Path $stage 'payload'
    New-Item -ItemType Directory -Path $payload | Out-Null
    Get-ChildItem -LiteralPath $source -Recurse -File | Where-Object { $_.Extension -notin '.pdb', '.dbg' -and $_.Name -ne 'nzbstreamer-server.exe' } | ForEach-Object {
        $relative = [IO.Path]::GetRelativePath($source, $_.FullName)
        $target = Join-Path $payload $relative
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        Copy-Item -LiteralPath $_.FullName -Destination $target
    }
    $serverExe = Join-Path $stage 'nzbstreamer-server.exe'
    Copy-Item -LiteralPath (Join-Path $source 'nzbstreamer-server.exe') -Destination $serverExe
    $serviceExe = Join-Path $stage 'nzbstreamer-service.exe'
    Copy-Item -LiteralPath $serverExe -Destination $serviceExe
    New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
    $wxs = Join-Path $PSScriptRoot 'installer.wxs'
    & (Join-Path $PSScriptRoot 'genereer-icoon.ps1')
    $icon = Join-Path $PSScriptRoot 'icoon.ico'
    $actionsProject = Join-Path $PSScriptRoot '..\NZBstreamer.Setup.Actions\NZBstreamer.Setup.Actions.csproj'
    & dotnet build $actionsProject -c Release
    if ($LASTEXITCODE -ne 0) { throw 'De C#-installatieacties konden niet worden gebouwd.' }
    $actions = Join-Path (Split-Path $actionsProject -Parent) 'bin\x64\Release\net48\NZBstreamer.Setup.Actions.CA.dll'
    & $wix.Source build -arch x64 -ext WixToolset.UI.wixext -d "PublishDir=$payload" -d "ServerPath=$serverExe" -d "ServiceServerPath=$serviceExe" -d "ActionsPath=$actions" -d "IconPath=$icon" -d "Version=$productVersion" $wxs -o $destination
    if ($LASTEXITCODE -ne 0) { throw "WiX bouwen is mislukt (exitcode $LASTEXITCODE)." }
} finally {
    $resolvedStage = [IO.Path]::GetFullPath($stage)
    if (-not $resolvedStage.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase)) { throw 'Onverwachte tijdelijke map; niet verwijderd.' }
    Remove-Item -LiteralPath $resolvedStage -Recurse -Force
}
