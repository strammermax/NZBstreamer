param([Parameter(Mandatory)][string]$Bestand)
$ErrorActionPreference = 'Stop'
$Bestand = (Resolve-Path -LiteralPath $Bestand).Path
$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$dataMap = Join-Path $tempRoot ('nzbstreamer-single-exe-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dataMap | Out-Null
$start = [Diagnostics.ProcessStartInfo]::new($Bestand)
if ([IO.Path]::GetExtension($Bestand) -eq '.dll') { $start.FileName = (Get-Command dotnet).Source; $start.ArgumentList.Add($Bestand) }
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.Environment['NZBSTREAMER_DESKTOP_DATA'] = $dataMap
$success = $false
$process = [Diagnostics.Process]::new()
$process.StartInfo = $start
$http = [Net.Http.HttpClient]::new()
$http.Timeout = [TimeSpan]::FromSeconds(3)
try {
    if (-not $process.Start()) { throw 'De losse exe startte niet.' }
    $processId = $process.Id
    $startedAt = [DateTime]::UtcNow
    $base = $null
    for ($i = 0; $i -lt 120; $i++) {
        $portFile = Join-Path $dataMap 'desktop-port.txt'
        if (Test-Path -LiteralPath $portFile) {
            $port = [int](Get-Content -LiteralPath $portFile -Raw)
            if ($port -in 1..65535) {
                $probe = "http://127.0.0.1:$port"
                try { $health = $http.GetAsync("$probe/api/health").GetAwaiter().GetResult(); if ($health.IsSuccessStatusCode) { $base = $probe; $health.Dispose(); break }; $health.Dispose() }
                catch [Net.Http.HttpRequestException] { }
                catch [Threading.Tasks.TaskCanceledException] { }
            }
        }
        if ($process.HasExited) { throw "De losse exe stopte tijdens starten (exitcode $($process.ExitCode))." }
        Start-Sleep -Milliseconds 500
    }
    if (-not $base) { throw 'De losse exe gaf geen succesvolle /api/health.' }
    $page = $http.GetStringAsync($base).GetAwaiter().GetResult()
    if ($page -notmatch '<html|<!doctype') { throw 'De losse exe serveerde de webclient niet.' }
    $success = $true
    $startMs = [int]([DateTime]::UtcNow - $startedAt).TotalMilliseconds
    Write-Host "Losse-exe-rooktest geslaagd: alleen $([IO.Path]::GetFileName($Bestand)); /api/health en webpagina op $base in ${startMs}ms"
}
finally {
    $http.Dispose()
    if (-not $process.HasExited) { $process.Kill($true); $null = $process.WaitForExit(10000) }
    $process.Dispose()
    if ($success) { foreach ($pad in @(Get-ChildItem -LiteralPath $tempRoot -Directory -Filter "NZBstreamer-$processId-*" -ErrorAction SilentlyContinue)) {
        $resolved = [IO.Path]::GetFullPath($pad.FullName)
        if ($resolved.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase)) { Remove-Item -LiteralPath $resolved -Recurse -Force -ErrorAction SilentlyContinue }
    }
    }
    else { Get-ChildItem -LiteralPath $tempRoot -Directory -Filter "NZBstreamer-$processId-*" -ErrorAction SilentlyContinue | Select-Object -ExpandProperty FullName | Write-Host }
    $resolvedData = [IO.Path]::GetFullPath($dataMap)
    if ($resolvedData.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase)) { Remove-Item -LiteralPath $resolvedData -Recurse -Force -ErrorAction SilentlyContinue }
}
