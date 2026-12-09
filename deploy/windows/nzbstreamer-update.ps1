param()

$ErrorActionPreference = 'Stop'
$repo = 'strammermax/NZBstreamer'
$dataMap = Join-Path $env:ProgramData 'NZBstreamer\data'
$pendingPath = Join-Path $dataMap 'updates\pending-update.json'
$installMap = Join-Path $env:ProgramFiles 'NZBstreamer'
$logMap = Join-Path $dataMap 'updates'

function Schrijf-Fout([string]$Tekst) {
    try { Set-Content -LiteralPath (Join-Path $logMap 'update-fout.txt') -Value $Tekst -Encoding UTF8 }
    catch { }
}

function Herstel-ServerNaFout {
    try {
        $mode = [string](Get-ItemProperty -LiteralPath 'HKLM:\Software\NZBstreamer' -ErrorAction Stop).InstallMode
        if ($mode -eq 'Service') {
            Start-Service -Name 'NZBstreamer' -ErrorAction Stop
        } elseif ($mode -eq 'AllInOne') {
            $gebruiker = (Get-CimInstance Win32_ComputerSystem).UserName
            $exe = Join-Path $installMap 'nzbstreamer.exe'
            if ($gebruiker -and (Test-Path -LiteralPath $exe -PathType Leaf)) {
                $actie = New-ScheduledTaskAction -Execute $exe -Argument "--Data `"$dataMap`""
                $principal = New-ScheduledTaskPrincipal -UserId $gebruiker -LogonType Interactive -RunLevel Limited
                $trigger = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(2)
                Register-ScheduledTask -TaskName 'NZBstreamerStartNaUpdate' -Action $actie -Principal $principal -Trigger $trigger -Force | Out-Null
                Start-ScheduledTask -TaskName 'NZBstreamerStartNaUpdate'
            }
        }
    } catch { Schrijf-Fout ("Herstart na mislukte update: " + $_.Exception.Message) }
}

try {
    if (-not (Test-Path -LiteralPath $pendingPath -PathType Leaf)) { throw 'Er staat geen geverifieerde NZBstreamer-update klaar.' }
    $pending = Get-Content -LiteralPath $pendingPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($pending.tag -notmatch '^pc-v\d+([.]\d+){2,3}$') { throw 'De releasetag is ongeldig.' }
    $version = $pending.tag.Substring(4)
    $expectedName = "nzbstreamer-$version-x64.msi"
    $expectedPath = [IO.Path]::GetFullPath((Join-Path (Join-Path $logMap $pending.tag) $expectedName))
    if ([IO.Path]::GetFullPath([string]$pending.bestand) -ne $expectedPath -or -not (Test-Path -LiteralPath $expectedPath -PathType Leaf)) { throw 'Het MSI-bestand staat niet in de verwachte update map.' }

    $headers = @{ Accept = 'application/vnd.github+json'; 'User-Agent' = 'NZBstreamer-updater' }
    $release = Invoke-RestMethod -Headers $headers -Uri "https://api.github.com/repos/$repo/releases/tags/$($pending.tag)"
    $asset = @($release.assets | Where-Object name -eq $expectedName | Select-Object -First 1)
    if ($asset.Count -ne 1) { throw 'GitHub leverde geen unieke MSI voor deze release.' }
    $digestMatch = [regex]::Match([string]$asset[0].digest, '^sha256:([0-9a-fA-F]{64})$')
    if (-not $digestMatch.Success) { throw 'GitHub leverde geen geldige SHA-256-digest voor de MSI.' }
    $expectedHash = $digestMatch.Groups[1].Value.ToLowerInvariant()
    $actualHash = (Get-FileHash -LiteralPath $expectedPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualHash -ne $expectedHash) { throw 'De SHA-256-controle van de MSI is mislukt.' }

    $modeInfo = Get-ItemProperty -LiteralPath 'HKLM:\Software\NZBstreamer' -ErrorAction Stop
    $installMode = [string]$modeInfo.InstallMode
    if ($installMode -notin @('AllInOne', 'Service', 'ClientOnly')) { throw 'De geïnstalleerde NZBstreamer-modus is onbekend.' }
    $accountMode = if ($modeInfo.AccountMode -eq 'Meerdere') { 'Meerdere' } else { 'Een' }
    $arguments = @('/i', "`"$expectedPath`"", '/qn', '/norestart', 'REBOOT=ReallySuppress', "INSTALLMODE=$installMode", "ACCOUNTMODE=$accountMode")
    $pluginProperties = @{
        PluginBoekenlezer = 'PLUGIN_BOEKENLEZER'; PluginEmby = 'PLUGIN_EMBY'; PluginJellyfin = 'PLUGIN_JELLYFIN'
        PluginKodi = 'PLUGIN_KODI'; PluginMuziek = 'PLUGIN_MUZIEK'; PluginOndertitels = 'PLUGIN_ONDERTITELS'
        PluginPlex = 'PLUGIN_PLEX'; PluginSabnzbd = 'PLUGIN_SABNZBD'; PluginWensenlijst = 'PLUGIN_WENSENLIJST'; PluginTrailer = 'PLUGIN_TRAILER'
    }
    foreach ($naam in $pluginProperties.Keys) { $arguments += "$($pluginProperties[$naam])=$([int]$modeInfo.$naam)" }
    $runKey = Get-ItemProperty -LiteralPath 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue
    $arguments += "AUTOSTART=$([int][bool]$runKey.NZBstreamer)"
    $arguments += "DESKTOPSHORTCUT=$([int](Test-Path -LiteralPath (Join-Path $env:PUBLIC 'Desktop\NZBstreamer.lnk')))"

    Get-CimInstance Win32_Process | Where-Object { $_.Name -in @('nzbstreamer.exe', 'nzbstreamer-server.exe') -and $_.ExecutablePath -and $_.ExecutablePath.StartsWith($installMap, [StringComparison]::OrdinalIgnoreCase) } | ForEach-Object {
        Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue
    }
    Start-Sleep -Seconds 2
    $msiLog = Join-Path $logMap 'msi-update.log'
    $process = Start-Process -FilePath 'msiexec.exe' -ArgumentList ($arguments + @('/L*V', "`"$msiLog`"")) -Wait -PassThru -WindowStyle Hidden
    if ($process.ExitCode -notin @(0, 3010)) { throw "Windows Installer is gestopt met foutcode $($process.ExitCode). Bekijk msi-update.log." }

    if ($installMode -eq 'AllInOne') {
        $gebruiker = (Get-CimInstance Win32_ComputerSystem).UserName
        if ($gebruiker) {
            $actie = New-ScheduledTaskAction -Execute (Join-Path $installMap 'nzbstreamer.exe') -Argument "--Data `"$dataMap`""
            $principal = New-ScheduledTaskPrincipal -UserId $gebruiker -LogonType Interactive -RunLevel Limited
            $trigger = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(2)
            Register-ScheduledTask -TaskName 'NZBstreamerStartNaUpdate' -Action $actie -Principal $principal -Trigger $trigger -Force | Out-Null
            Start-ScheduledTask -TaskName 'NZBstreamerStartNaUpdate'
        }
    }
    Remove-Item -LiteralPath $pendingPath -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $expectedPath -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath (Join-Path $logMap 'update-fout.txt') -Force -ErrorAction SilentlyContinue
}
catch {
    Schrijf-Fout $_.Exception.Message
    Herstel-ServerNaFout
    throw
}
