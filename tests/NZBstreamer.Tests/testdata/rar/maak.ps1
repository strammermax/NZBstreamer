param([string]$Rar = 'rar')
$ErrorActionPreference = 'Stop'
# RAR 6.24 kan beide formaten schrijven. Recente versies schrijven alleen RAR5.
$rarExe = (Get-Command $Rar -CommandType Application).Source
$bron = Join-Path ([IO.Path]::GetTempPath()) "rar-fixtures-$([Guid]::NewGuid().ToString('N'))"
$map = Join-Path $bron 'beelden'
New-Item -ItemType Directory -Path $map -Force | Out-Null
try {
    $naam = 'beelden/film-' + [char]0x03a9 + '.mkv'
    $bytes = [byte[]]::new(61000)
    for ($i = 0; $i -lt $bytes.Length; $i++) {
        $bytes[$i] = ($i * 17 + ($i -shr 8)) % 251
    }
    [IO.File]::WriteAllBytes((Join-Path $bron $naam), $bytes)
    [IO.File]::WriteAllBytes((Join-Path $map 'kort.mkv'), $bytes[0..1023])
    [IO.File]::WriteAllText((Join-Path $bron 'commentaar.txt'), 'RAR testarchief')

    function Maak([string]$Archief, [string]$Bestand, [string[]]$Opties) {
        $pad = Join-Path $PSScriptRoot $Archief
        # Schrijf naar een nieuwe tijdelijke map zodat oude delen nooit worden hergebruikt.
        $tijdelijk = Join-Path $bron $Archief
        & $rarExe a -cfg- -idq -y -tsm- @Opties $tijdelijk $Bestand
        if ($LASTEXITCODE -ne 0) { throw "RAR kon $Archief niet maken (exit $LASTEXITCODE)." }
        $delen = @(Get-ChildItem -LiteralPath $bron -File | Where-Object {
            $_.Name -eq $Archief -or $_.Name -like "$([IO.Path]::GetFileNameWithoutExtension($Archief)).part*.rar"
        })
        if ($delen.Count -eq 1) {
            Copy-Item -LiteralPath $delen[0].FullName -Destination $pad -Force
            return
        }
        foreach ($deel in $delen) {
            Copy-Item -LiteralPath $deel.FullName -Destination (Join-Path $PSScriptRoot $deel.Name) -Force
        }
    }

    Push-Location $bron
    try {
        Maak r4-single.rar 'beelden/kort.mkv' @('-ma4', '-m0')
        Maak r5-single.rar 'beelden/kort.mkv' @('-ma5', '-m0', '-zcommentaar.txt', '-qo+')
        Maak r4-multi.rar $naam @('-ma4', '-m0', '-v20k')
        Maak r5-multi.rar $naam @('-ma5', '-m0', '-v20k')
        Maak r5-compressed.rar $naam @('-ma5', '-m3')
        Maak r5-encrypted.rar 'beelden/kort.mkv' @('-ma5', '-m0', '-hptest')
        Maak r5-encrypted-data.rar 'beelden/kort.mkv' @('-ma5', '-m0', '-ptest')
    } finally { Pop-Location }
} finally {
    $root = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    $resolved = (Resolve-Path -LiteralPath $bron).Path
    if ($resolved.StartsWith($root, [StringComparison]::OrdinalIgnoreCase) -and
        (Split-Path -Leaf $resolved) -match '^rar-fixtures-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
