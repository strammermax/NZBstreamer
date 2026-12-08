<#
Zelfde controles als GitHub, lokaal en vóór de push. Draait vanzelf via .githooks/pre-push; los: pwsh pushcheck.ps1
Controleert de commit zelf (in een schone tijdelijke map), niet wat nog niet gecommit is.
Eenmalig aanzetten na een verse clone: git config core.hooksPath .githooks      Overslaan: git push --no-verify
#>
param([string]$Commit = 'HEAD')
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location $PSScriptRoot
# Variabelen die git aan een hook meegeeft, zouden de tijdelijke map in de war brengen.
Remove-Item Env:GIT_DIR, Env:GIT_WORK_TREE, Env:GIT_INDEX_FILE -ErrorAction SilentlyContinue
$installer = "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer"
if (Test-Path $installer) { $env:PATH = "$installer;$env:PATH" }

$werk = Join-Path ([IO.Path]::GetTempPath()) "nzbs-pushcheck-$([guid]::NewGuid().ToString('N'))"
git worktree add --quiet --detach $werk $Commit
try {
    Set-Location $werk
    Write-Host '== [1/4] Webclient: pakketten, lint en bouw' -ForegroundColor Cyan
    npm ci --prefix web --no-audit --no-fund
    npm run lint --prefix web
    npm run build --prefix web
    Write-Host '== [2/4] Webtests (als die er zijn)' -ForegroundColor Cyan
    npm test --prefix web --if-present
    Write-Host '== [3/4] Servertests' -ForegroundColor Cyan
    dotnet test -c Release --nologo
    Write-Host '== [4/4] AOT-bouw van de server' -ForegroundColor Cyan
    if (-not $IsWindows -or (Test-Path "$installer/vswhere.exe")) {
        dotnet publish src/NZBstreamer.Server -c Release --nologo -o (Join-Path $werk 'uit')
    }
    else { Write-Host 'Overgeslagen: C++-buildtools niet gevonden.' }
    Write-Host '== OK: klaar om te pushen.' -ForegroundColor Green
}
finally {
    Set-Location $PSScriptRoot
    git worktree remove --force $werk
}
