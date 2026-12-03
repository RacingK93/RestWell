. (Join-Path $PSScriptRoot 'Find-DotNet.ps1')
$projectRoot = Split-Path $PSScriptRoot -Parent
$appProject = Join-Path $projectRoot 'src\RestWell.App\RestWell.App.csproj'
$output = Join-Path $projectRoot 'dist\RestWell-portable-win-x64'
Push-Location $projectRoot
try {
    & (Join-Path $PSScriptRoot 'Build.ps1')
    & $DotNet publish $appProject -p:PublishProfile=PortableExe -o $output
    if ($LASTEXITCODE -ne 0) { throw 'Single-file EXE publish failed.' }

    [xml]$project = Get-Content -LiteralPath $appProject -Raw
    $version = [string]$project.Project.PropertyGroup.Version
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Unexpected application version.' }
    $filename = 'RestWell-' + $version + '-win-x64.exe'
    $destination = Join-Path $projectRoot ('dist\' + $filename)
    Copy-Item -LiteralPath (Join-Path $output 'RestWell.exe') -Destination $destination -Force
    $digest = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath ($destination + '.sha256') -Value ($digest + '  ' + $filename) -Encoding Ascii
    Write-Output ('Send this file: ' + $destination)
}
finally { Pop-Location }
