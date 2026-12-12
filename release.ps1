<#
Release vanaf de eigen PC: vorige versie op GitHub opzoeken, changelog maken, bouwen, en op verzoek pushen en uploaden.

  pwsh release.ps1                    alleen bouwen in dist/release/<versie>; er gaat niets naar GitHub
  pwsh release.ps1 -Publiceer         ook main pushen en een pre-release met alle bestanden maken (vraagt eerst "ja")
  pwsh release.ps1 -Versie 2026.12.08.5   zelf een versienummer kiezen

Versienummer: jjjj.mm.dd; een tweede of latere release op dezelfde dag krijgt .2, .3, enzovoort.

Gebouwd wordt de laatste commit, in een schone tijdelijke map: niet-gecommitte bestanden gaan niet mee.
De tag heet pc-v<versie>, zodat de workflow op GitHub (tags v*) niet ook start.
#>
param([string]$Versie, [switch]$Publiceer)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location $PSScriptRoot

if ($Publiceer) {
    if ((git rev-parse --abbrev-ref HEAD) -ne 'main') { throw 'Publiceren kan alleen vanaf main.' }
    $remoteMain = git ls-remote --exit-code origin refs/heads/main
    $remoteCommit = ($remoteMain -split '\s+')[0]
    try { git merge-base --is-ancestor $remoteCommit HEAD }
    catch {
        throw "De lokale main bevat GitHub-main ($remoteCommit) niet. Bouw de release vanuit een actuele checkout."
    }
}
# De AOT-linker zoekt vswhere.exe; die staat niet standaard in PATH.
$installer = "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer"
if (Test-Path $installer) { $env:PATH = "$installer;$env:PATH" }

# 1. Vorige versie van GitHub. Een lokale build heeft geen GitHub CLI-aanmelding nodig.
if ($Publiceer) {
    $tags = @(gh release list --limit 100 --json tagName --jq '.[].tagName')
} else {
    $tags = @(git ls-remote --tags --refs origin 'pc-v*' | ForEach-Object { ($_ -split '\s+')[1] -replace '^refs/tags/' })
}
$tags = @($tags | Where-Object { $_ -match '^pc-v[0-9]+([.][0-9]+){2,3}$' })
$vorige = $tags | Sort-Object { [version]($_ -replace '^pc-v') } | Select-Object -Last 1
if (-not $Versie) {
    # Al gebruikt: op GitHub, of lokaal al eens gebouwd.
    $gebruikt = @($tags -replace '^pc-v') + @(Get-ChildItem (Join-Path $PSScriptRoot 'dist/release') -Directory -ErrorAction SilentlyContinue | ForEach-Object Name)
    $vandaag = Get-Date -Format 'yyyy.MM.dd'
    $volgnummers = @(
        foreach ($naam in $gebruikt) {
            if ($naam -eq $vandaag) { 1 }
            elseif ($naam -match "^$([regex]::Escape($vandaag))\.(\d+)$") { [int]$Matches[1] }
        }
    )
    $Versie = if ($volgnummers.Count -eq 0) { $vandaag } else { "$vandaag.$(($volgnummers | Measure-Object -Maximum).Maximum + 1)" }
}
if ($Versie -notmatch '^[0-9]+([.][0-9]+){2,3}$') { throw "Ongeldig versienummer: $Versie" }
$tag = "pc-v$Versie"
if ($tags -contains $tag) { throw "$tag bestaat al op GitHub." }
$commit = git rev-parse HEAD
$uit = Join-Path $PSScriptRoot "dist/release/$Versie"
if (Test-Path $uit) { throw "$uit bestaat al; verwijder die map of kies een ander versienummer." }
Write-Host "Versie $Versie (vorige: $(if ($vorige) { $vorige } else { 'geen' })), commit $($commit.Substring(0, 7))" -ForegroundColor Cyan

$werk = Join-Path ([IO.Path]::GetTempPath()) "nzbs-release-$([guid]::NewGuid().ToString('N'))"
git worktree add --quiet --detach $werk $commit
try {
    New-Item -ItemType Directory -Force $uit | Out-Null
    # Alles wat in beeld komt ook in een logbestand; dat blijft op deze PC (er kunnen mapnamen in staan).
    Start-Transcript (Join-Path $uit 'bouwlog.txt') | Out-Null

    # 2. Changelog
    if ($vorige) { git fetch --quiet origin "refs/tags/${vorige}:refs/tags/${vorige}" }
    $bereik = if ($vorige) { "$vorige..$commit" } else { $commit }
    $regels = @(git log $bereik --no-merges --pretty='- %s' | Where-Object { $_ -notmatch '^- (Opdracht|Nachtlijst|Takenlijst|Werk verslag|Open punten|Lijst met)' })
    $changelog = Join-Path $uit 'CHANGELOG.md'
    @("# NZBstreamer $Versie", '', "Datum: $(Get-Date -Format 'yyyy-MM-dd')", '', '## Wijzigingen', '') + $regels |
        Set-Content $changelog

    # 3. Bouwen: eerst alle controles, dan de pakketten
    Push-Location $werk
    try {
        npm ci --prefix web --no-audit --no-fund
        npm run lint --prefix web
        npm test --prefix web
        npm run build --prefix web
        dotnet test -c Release --nologo
        $app = Join-Path $werk 'uit'
        dotnet publish src/NZBstreamer.Server -c Release -r win-x64 -o $app "-p:Version=$Versie"
        $webroot = Join-Path $app 'wwwroot'
        function Copy-Inhoud($bron, $doel) {
            New-Item -ItemType Directory -Force $doel | Out-Null
            Get-ChildItem -LiteralPath $bron -File | Copy-Item -Destination $doel -Force
            foreach ($map in Get-ChildItem -LiteralPath $bron -Directory) {
                Copy-Inhoud $map.FullName (Join-Path $doel $map.Name)
            }
        }
        Copy-Inhoud (Join-Path $werk 'web/dist') $webroot
        $tray = Join-Path $werk 'tray-out'
        dotnet publish src/NZBstreamer.Desktop -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o $tray
        $bundel = Join-Path $werk 'single-exe-bundle'
        dotnet publish src/NZBstreamer.Server -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o $bundel "-p:Version=$Versie"
        Copy-Inhoud (Join-Path $webroot '') (Join-Path $bundel 'wwwroot')
        $bundelZip = Join-Path $werk 'single-exe-bundle.zip'
        Compress-Archive -Path (Join-Path $bundel '*') -DestinationPath $bundelZip
        $los = Join-Path $werk 'single-exe-out'
        dotnet publish src/NZBstreamer.Desktop -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false "-p:BundleArchive=$bundelZip" -o $los
        $losPad = Join-Path $uit "NZBstreamer-$Versie.exe"
        Copy-Item (Join-Path $los 'nzbstreamer.exe') $losPad
        & (Join-Path $werk 'deploy/smoke-desktop-bundle.ps1') -Bestand $losPad
        Move-Item (Join-Path $app 'nzbstreamer.exe') (Join-Path $app 'nzbstreamer-server.exe')
        Copy-Item (Join-Path $tray 'nzbstreamer.exe') (Join-Path $app 'nzbstreamer.exe')
        Get-ChildItem $app -Recurse -Include *.pdb, *.dbg | Remove-Item
        Copy-Item README.md, THIRD-PARTY.md $app
        Copy-Item deploy/windows/LEESMIJ.txt $app
        Copy-Item deploy/windows/nzbstreamer-update.ps1 $app
        Copy-Item deploy/windows/LEESMIJ.txt $uit
        Copy-Item deploy/lxc/NZBstreamer-lxc.sh $uit
        $plugins = Join-Path $uit 'plugins'
        & ./plugins.ps1 -Uit $plugins
        Copy-Item (Join-Path $plugins 'plugins-catalogus.json') $uit
        Copy-Inhoud $plugins (Join-Path $app 'plugins')
        Get-ChildItem -LiteralPath $plugins -Filter *.zip -File | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $uit $_.Name)
        }
        Get-ChildItem -LiteralPath (Join-Path $app 'plugins') -Filter *.zip -File | ForEach-Object {
            $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLower()
            "$hash  plugins/$($_.Name)"
        } | Set-Content (Join-Path $app 'SHA256SUMS')
        $zip = Join-Path $uit "nzbstreamer-$Versie-win-x64.zip"
        Compress-Archive -Path (Join-Path $app '*') -DestinationPath $zip
        $uitgepakt = Join-Path $werk 'rooktest-uitgepakt'
        Expand-Archive -LiteralPath $zip -DestinationPath $uitgepakt
        & (Join-Path $werk 'deploy/smoke-server.ps1') -Map $uitgepakt
        node (Join-Path $werk 'deploy/browser-smoke.mjs') $uitgepakt
        foreach ($rid in @('linux-x64', 'linux-arm64')) {
            $linuxApp = Join-Path $werk "uit-$rid"
            dotnet publish src/NZBstreamer.Server -c Release -r $rid --self-contained true -p:PublishAot=false -o $linuxApp "-p:Version=$Versie"
            Copy-Inhoud $webroot (Join-Path $linuxApp 'wwwroot')
            Copy-Inhoud $plugins (Join-Path $linuxApp 'plugins')
            Copy-Item README.md, THIRD-PARTY.md $linuxApp
            $lxc = Join-Path $linuxApp 'deploy/lxc'
            New-Item -ItemType Directory -Force $lxc | Out-Null
            Copy-Item deploy/lxc/install.sh, deploy/lxc/install-client.sh, deploy/lxc/nzbstreamer.service, deploy/lxc/nzbstreamer-update.sh $lxc
            Get-ChildItem -LiteralPath (Join-Path $linuxApp 'plugins') -Filter *.zip -File | ForEach-Object {
                $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLower()
                "$hash  plugins/$($_.Name)"
            } | Set-Content (Join-Path $linuxApp 'SHA256SUMS')
            $tar = Join-Path $uit "nzbstreamer-$Versie-$rid.tar.gz"
            tar -czf $tar -C $linuxApp .
        }
        if (Get-Command wix -ErrorAction SilentlyContinue) {
            & (Join-Path $werk 'src/NZBstreamer.Setup/build.ps1') -PublishDir $app -OutputPath (Join-Path $uit "nzbstreamer-$Versie-x64.msi") -Version $Versie
            Get-ChildItem -LiteralPath $uit -Filter '*.wixpdb' -File | Remove-Item
        }
    }
    finally { Pop-Location }

    Get-ChildItem -LiteralPath $uit -Recurse -File | Where-Object { $_.Extension -in '.zip', '.gz', '.exe', '.msi', '.sh' } | Sort-Object FullName |
        ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower())  $([IO.Path]::GetRelativePath($uit, $_.FullName).Replace('\', '/'))" } |
        Set-Content (Join-Path $uit 'SHA256SUMS')
    Write-Host "Gebouwd: $uit" -ForegroundColor Green

    # 4. Pushen en uploaden
    if (-not $Publiceer) {
        Write-Host 'Niets naar GitHub gestuurd. Gebruik -Publiceer om te pushen en te uploaden.'
        return
    }
    if ((Read-Host "main (tot $($commit.Substring(0, 7))) pushen en $tag als pre-release uploaden? [j/N]").Trim() -notin @('j', 'ja')) {
        Write-Host 'Afgebroken; er is niets naar GitHub gestuurd.'
        return
    }
    $actueleMain = git ls-remote --exit-code origin refs/heads/main
    if (($actueleMain -split '\s+')[0] -ne $commit) {
        git push origin "${commit}:refs/heads/main"
    }
    $bestanden = @(Get-ChildItem $uit -File | Where-Object Name -ne 'bouwlog.txt' | ForEach-Object FullName)
    gh release create $tag @bestanden --target $commit --title "NZBstreamer $Versie" --notes-file $changelog --prerelease
}
finally {
    try { Stop-Transcript | Out-Null } catch { }
    Set-Location $PSScriptRoot
    try { git worktree remove --force $werk }
    catch { Write-Warning "De tijdelijke werkmap kon niet worden opgeruimd: $werk. $($_.Exception.Message)" }
}
