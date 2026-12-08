param([Parameter(Mandatory)][string]$Map)
$ErrorActionPreference = 'Stop'
$Map = (Resolve-Path -LiteralPath $Map).Path
$serverPath = Join-Path $Map 'nzbstreamer-server.exe'
if (-not (Test-Path -LiteralPath $serverPath)) { $serverPath = Join-Path $Map 'nzbstreamer.exe' }
if (-not (Test-Path -LiteralPath $serverPath)) { $serverPath = Join-Path $Map 'nzbstreamer' }
if (-not (Test-Path -LiteralPath $serverPath) -and (Test-Path -LiteralPath (Join-Path $Map 'nzbstreamer.dll'))) { $serverPath = (Get-Command dotnet).Source }
if (-not (Test-Path -LiteralPath $serverPath)) { throw "Serverprogramma ontbreekt in $Map" }

$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$listener.Start()
$port = ([Net.IPEndPoint]$listener.LocalEndpoint).Port
$listener.Stop()
$dataMap = Join-Path ([IO.Path]::GetTempPath()) "nzbstreamer-smoke-$([guid]::NewGuid().ToString('N'))"
$start = [Diagnostics.ProcessStartInfo]::new($serverPath)
$start.WorkingDirectory = $Map
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
if ((Split-Path -Leaf $serverPath) -eq 'dotnet.exe' -or (Split-Path -Leaf $serverPath) -eq 'dotnet') { $start.ArgumentList.Add((Join-Path $Map 'nzbstreamer.dll')) }
$start.ArgumentList.Add('--urls')
$start.ArgumentList.Add("http://127.0.0.1:$port")
$start.ArgumentList.Add('--Data')
$start.ArgumentList.Add($dataMap)
$process = [Diagnostics.Process]::new()
$process.StartInfo = $start
try {
    if (-not $process.Start()) { throw 'Serverproces startte niet.' }
    $http = [Net.Http.HttpClient]::new()
    $base = "http://127.0.0.1:$port"
    $health = $null
    for ($i = 0; $i -lt 120; $i++) {
        if ($process.HasExited) { throw "Server stopte tijdens starten (exitcode $($process.ExitCode)): $($process.StandardError.ReadToEnd())" }
        try { $health = $http.GetAsync("$base/api/health").GetAwaiter().GetResult(); if ($health.IsSuccessStatusCode) { break } }
        catch [Net.Http.HttpRequestException] { }
        catch [Threading.Tasks.TaskCanceledException] { }
        Start-Sleep -Milliseconds 500
    }
    if ($null -eq $health -or -not $health.IsSuccessStatusCode) { throw 'De uitgepakte server gaf geen succesvolle /api/health.' }
    $health.Dispose()
    $page = $http.GetStringAsync($base).GetAwaiter().GetResult()
    if ($page -notmatch '<html|<!doctype') { throw 'De webclientpagina uit de uitgepakte map ontbreekt.' }
    Write-Host "Pakketrooktest geslaagd: /api/health en webpagina op $base"
}
finally {
    if ($null -ne $http) { $http.Dispose() }
    if (-not $process.HasExited) { $process.Kill($true); $null = $process.WaitForExit(5000) }
    $process.Dispose()
}
