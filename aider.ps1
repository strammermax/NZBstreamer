<#
Lokale AI-hulp (Aider + Ollama qwen2.5-coder:14b) voor kleine klussen: extra tests en documentatie.
Ollama voor programmeren draait op poort 11435 (de oude server op 11434 hoort bij Prefect en blijft ongemoeid).
Werkafspraak (docs/pva.md): blijft op main, commit alleen lokaal, pusht nooit; alleen tests/ en docs/.

  pwsh aider.ps1                                                    # interactief
  pwsh aider.ps1 -Opdracht docs/opdrachten/aider/001-tests-opslag.md   # opdracht uitvoeren zonder vragen
#>
param([string]$Opdracht, [string]$Model = 'qwen2.5-coder:14b')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if ((git branch --show-current) -ne 'main') { throw 'Aider werkt alleen op main (zie Werkafspraak in docs/pva.md).' }
$basis = 'http://127.0.0.1:11435'
try { Invoke-RestMethod "$basis/api/version" -TimeoutSec 2 | Out-Null } catch {
    Write-Host 'Ollama (11435) starten…' -ForegroundColor Cyan
    $oud = $env:OLLAMA_HOST; $env:OLLAMA_HOST = '127.0.0.1:11435'
    Start-Process (Join-Path $env:LOCALAPPDATA 'Programs\Ollama\ollama.exe') -ArgumentList 'serve' -WindowStyle Hidden
    $env:OLLAMA_HOST = $oud
    for ($i = 0; $i -lt 20; $i++) { try { Invoke-RestMethod "$basis/api/version" -TimeoutSec 2 | Out-Null; break } catch { Start-Sleep 1 } }
}
$env:OLLAMA_API_BASE = $basis
$argumenten = @('--model', "ollama_chat/$Model", '--test-cmd', 'dotnet test -c Debug --nologo', '--auto-test', '--no-auto-lint')
if ($Opdracht) {
    # Bestanden die Aider mag wijzigen (regel "Bewerk: …") en mag lezen ("Lees: …") staan in de opdracht.
    $tekst = Get-Content $Opdracht -Raw
    $bewerk = ([regex]::Match($tekst, '(?m)^Bewerk:\s*(.+)$').Groups[1].Value -split '\s+') | Where-Object { $_ }
    $lees = ([regex]::Match($tekst, '(?m)^Lees:\s*(.+)$').Groups[1].Value -split '\s+') | Where-Object { $_ }
    $argumenten += @('--message-file', $Opdracht, '--yes-always') + ($lees | ForEach-Object { '--read', $_ }) + $bewerk
}
aider @argumenten
