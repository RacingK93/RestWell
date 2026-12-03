$ErrorActionPreference = 'Stop'
$dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
if ($dotnetCommand) { $script:DotNet = $dotnetCommand.Source }
else {
    $localSdk = Join-Path $env:LOCALAPPDATA 'RestWell\Development\dotnet\dotnet.exe'
    if (-not (Test-Path -LiteralPath $localSdk)) {
        throw 'Install the .NET 10 SDK from https://dotnet.microsoft.com/download/dotnet/10.0 first.'
    }
    $script:DotNet = $localSdk
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
