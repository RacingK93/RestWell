param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Release')
. (Join-Path $PSScriptRoot 'Find-DotNet.ps1')
$projectRoot = Split-Path $PSScriptRoot -Parent
Push-Location $projectRoot
try {
    & $DotNet build RestWell.slnx -c $Configuration
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    & $DotNet run --project tests/RestWell.Core.Tests -c $Configuration --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Countdown checks failed.' }
    & $DotNet run --project tests/RestWell.App.Tests -c $Configuration --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Application checks failed.' }
}
finally { Pop-Location }
