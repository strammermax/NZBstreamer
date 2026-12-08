param(
    [Parameter(Mandatory = $true)][string]$PublishDir,
    [Parameter(Mandatory = $true)][string]$OutputPath,
    [string]$Version = '1.0.0'
)

$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $PublishDir).Path
$destination = [IO.Path]::GetFullPath($OutputPath)
if (-not (Test-Path -LiteralPath (Join-Path $source 'nzbstreamer.exe')) -or
    -not (Test-Path -LiteralPath (Join-Path $source 'nzbstreamer-server.exe')) -or
    -not (Test-Path -LiteralPath (Join-Path $source 'wwwroot\index.html'))) {
    throw 'PublishDir moet trayprogramma, server en webclient bevatten.'
}
if ($Version -notmatch '^\d+\.\d+\.\d+(\.\d+)?$') { throw 'Version moet uit drie of vier getallen bestaan.' }
$wix = Get-Command wix -ErrorAction SilentlyContinue
if (-not $wix) { throw 'Installeer WiX Toolset CLI 5.0.2 voordat je de MSI bouwt.' }

$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$stage = Join-Path $tempRoot ('nzbstreamer-msi-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    Get-ChildItem -LiteralPath $source -Recurse -File | Where-Object { $_.Extension -notin '.pdb', '.dbg' } | ForEach-Object {
        $relative = [IO.Path]::GetRelativePath($source, $_.FullName)
        $target = Join-Path $stage $relative
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        Copy-Item -LiteralPath $_.FullName -Destination $target
    }
    New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
    $wxs = Join-Path $PSScriptRoot 'installer.wxs'
    & $wix.Source build -arch x64 -d "PublishDir=$stage" -d "Version=$Version" $wxs -o $destination
    if ($LASTEXITCODE -ne 0) { throw "WiX bouwen is mislukt (exitcode $LASTEXITCODE)." }
} finally {
    $resolvedStage = [IO.Path]::GetFullPath($stage)
    if (-not $resolvedStage.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase)) { throw 'Onverwachte tijdelijke map; niet verwijderd.' }
    Remove-Item -LiteralPath $resolvedStage -Recurse -Force
}
