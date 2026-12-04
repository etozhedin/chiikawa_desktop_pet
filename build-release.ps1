[CmdletBinding()]
param([string]$DotNet = '', [switch]$SkipWindowsSmokeTest, [string]$OutputDirectory = 'dist')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location $PSScriptRoot
try {
    if (!$DotNet) {
        $local = Join-Path $PSScriptRoot '.tools\dotnet\dotnet.exe'
        $DotNet = if (Test-Path $local) { $local } else { (Get-Command dotnet -ErrorAction Stop).Source }
    }
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_NOLOGO = '1'
    $env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot '.tools\cli-home'
    $env:NUGET_PACKAGES = Join-Path $PSScriptRoot '.tools\packages'
    function Dotnet-Step([string[]]$Arguments) {
        & $DotNet @Arguments
        if ($LASTEXITCODE -ne 0) { throw "dotnet failed: $Arguments (exit $LASTEXITCODE)" }
    }
    $outputPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
    New-Item -ItemType Directory -Path $outputPath,artifacts -Force | Out-Null
    Dotnet-Step @('restore','ChiikawaDesktopPets.sln')
    Dotnet-Step @('build','ChiikawaDesktopPets.sln','-c','Release','--no-restore')
    # Dependency-free executable test harness; a nonzero exit fails the release.
    Dotnet-Step @('run','--project','tests/ChiikawaDesktopPets.Tests','-c','Release','--no-build')
    Dotnet-Step @('publish','src/ChiikawaDesktopPets.Windows','-c','Release','-r','win-x64','--self-contained','true','--no-restore','-o',$outputPath)
    $exe = Join-Path $outputPath 'ChiikawaDesktopPets.exe'
    if (!(Test-Path $exe)) { throw 'Publish did not produce ChiikawaDesktopPets.exe.' }
    $verification = Join-Path $PSScriptRoot 'artifacts\embedded-resources.txt'
    $process = Start-Process -FilePath $exe -ArgumentList @('--verify-resources',('"'+$verification+'"')) -PassThru -Wait -WindowStyle Hidden
    Get-Content -LiteralPath $verification
    if ($process.ExitCode -ne 0) { throw 'Embedded resource verification failed.' }
    if (!$SkipWindowsSmokeTest) {
        $smokeReport = Join-Path $PSScriptRoot 'artifacts\windows-smoke.txt'
        $process = Start-Process -FilePath $exe -ArgumentList @('--smoke-test',('"'+$smokeReport+'"'),'--data-dir',('"'+(Join-Path $PSScriptRoot 'artifacts\test-data')+'"')) -PassThru -Wait -WindowStyle Hidden
        Get-Content -LiteralPath $smokeReport
        if ($process.ExitCode -ne 0) { throw 'Windows integration smoke test failed.' }
    }
    $extra = @(Get-ChildItem -LiteralPath $outputPath -File | Where-Object Name -ne 'ChiikawaDesktopPets.exe')
    if ($extra.Count -gt 0) { throw 'The output folder contains extra files. Publish to a clean folder for a single-file distribution.' }
    $size = (Get-Item -LiteralPath $exe).Length
    Write-Host ('Release ready: {0} ({1:N2} MiB; {2:N0} bytes)' -f $exe,($size/1MB),$size)
    Write-Host 'A clean Windows machine portability test remains required before claiming clean-machine portability.'
} finally { Pop-Location }
