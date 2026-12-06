<#
Lokale AI-hulp (Aider + Ollama qwen2.5-coder:14b) voor kleine klussen.
Ollama voor programmeren draait op poort 11435 (de oude server op 11434 hoort bij Prefect en blijft ongemoeid).

  pwsh aider.ps1                         # Aider in een eigen branch ollama/<datum>
  pwsh aider.ps1 -Branch ollama/tests    # andere branch
#>
param([string]$Branch = "ollama/$(Get-Date -Format yyyyMMdd-HHmm)", [string]$Model = 'qwen2.5-coder:14b')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$basis = 'http://127.0.0.1:11435'
try { Invoke-RestMethod "$basis/api/version" -TimeoutSec 2 | Out-Null } catch {
    Write-Host 'Ollama (11435) starten…' -ForegroundColor Cyan
    $oud = $env:OLLAMA_HOST; $env:OLLAMA_HOST = '127.0.0.1:11435'
    Start-Process (Join-Path $env:LOCALAPPDATA 'Programs\Ollama\ollama.exe') -ArgumentList 'serve' -WindowStyle Hidden
    $env:OLLAMA_HOST = $oud
    for ($i = 0; $i -lt 20; $i++) { try { Invoke-RestMethod "$basis/api/version" -TimeoutSec 2 | Out-Null; break } catch { Start-Sleep 1 } }
}
if ((git branch --show-current) -ne $Branch) { git switch -c $Branch 2>$null; if ($LASTEXITCODE) { git switch $Branch } }
$env:OLLAMA_API_BASE = $basis
aider --model "ollama_chat/$Model" --test-cmd 'pwsh build.ps1 -Snel'
