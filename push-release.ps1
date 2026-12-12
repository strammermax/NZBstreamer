# Push de lokale main en start daarna de releasebuild op deze pc.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

Push-Location $PSScriptRoot
try {
    if ((git branch --show-current) -ne 'main') {
        throw 'Push en release kan alleen vanaf main.'
    }

    git push origin HEAD:refs/heads/main
    & (Join-Path $PSScriptRoot 'release.ps1') -Publiceer
}
finally {
    Pop-Location
}
