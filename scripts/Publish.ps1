. (Join-Path $PSScriptRoot 'Find-DotNet.ps1')
$projectRoot = Split-Path $PSScriptRoot -Parent
$output = Join-Path $projectRoot 'dist\RestWell-win-x64'
Push-Location $projectRoot
try {
    & (Join-Path $PSScriptRoot 'Build.ps1')
    & $DotNet publish src/RestWell.App/RestWell.App.csproj -c Release -r win-x64 --self-contained true -o $output -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    Copy-Item -LiteralPath (Join-Path $projectRoot 'QUICKSTART.txt') -Destination $output -Force
    Compress-Archive -Path (Join-Path $output '*') -DestinationPath (Join-Path $projectRoot 'dist\RestWell-win-x64.zip') -Force
    Write-Output ('Ready: ' + (Join-Path $output 'RestWell.exe'))
}
finally { Pop-Location }
