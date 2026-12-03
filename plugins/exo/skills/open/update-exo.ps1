#!/usr/bin/env pwsh
# Installs or updates the three Exo tools to the newest version in the package source.
# Windows locks a running tool's files, so running Exo tools stop the update unless -StopRunning stops them first.
[CmdletBinding()]
param(
    # A folder of .nupkg files or a NuGet feed; defaults to EXO_PACKAGE_SOURCE.
    [string]$Source = $env:EXO_PACKAGE_SOURCE,
    [switch]$StopRunning,
    # Reinstalls a version that is already installed, as for a local build of work not yet committed.
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
if (-not $Source) {
    Write-Host 'Give -Source: the artifacts folder that ./build.ps1 writes, or set EXO_PACKAGE_SOURCE.' -ForegroundColor Yellow
    exit 2
}
$tools = [ordered]@{
    exocode        = 'Talary.ExoCode'
    exorelease     = 'Talary.ExoRelease'
    exoinvestigate = 'Talary.ExoInvestigate'
}

$running = @(Get-Process -Name @($tools.Keys) -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
    $named = ($running | Group-Object Name | ForEach-Object { "$($_.Name) ($($_.Count) process$(if ($_.Count -gt 1) { 'es' }))" }) -join ', '
    if (-not $StopRunning) {
        Write-Host "Running now: $named. Run again with -StopRunning to stop them, or close the Claude sessions that use them." -ForegroundColor Yellow
        exit 2
    }
    Write-Host "Stopping $named."
    $running | Stop-Process -Force
    Start-Sleep -Seconds 1
}

# A settings file of its own lists only the Exo source: package source mapping in the user's NuGet settings refuses
# --add-source, and the tool packages need nothing else.
$config = Join-Path ([System.IO.Path]::GetTempPath()) "exo-nuget-$PID.config"

# NuGet reads a relative folder from where the settings file is, so a local folder goes in as a full path.
if (Test-Path -LiteralPath $Source -PathType Container) { $Source = (Resolve-Path -LiteralPath $Source).Path }
@"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="exo" value="$([System.Security.SecurityElement]::Escape($Source))" />
  </packageSources>
  <packageSourceMapping>
    <clear />
  </packageSourceMapping>
</configuration>
"@ | Set-Content -Path $config -Encoding utf8

# A tool installed under an earlier package name holds the command, so it goes before the install.
foreach ($line in dotnet tool list --global | Select-Object -Skip 2) {
    $id, $null, $commands = -split $line
    if ($commands -and $tools.Contains($commands) -and $id -ne $tools[$commands].ToLowerInvariant()) {
        Write-Host "$commands`: removing the earlier package $id"
        dotnet tool uninstall --global $id | Out-Null
    }
}

$installed = dotnet tool list --global | Out-String
$failed = @()
foreach ($command in $tools.Keys) {
    $id = $tools[$command]
    $has = $installed -match [regex]::Escape($id.ToLowerInvariant())
    if ($has -and $Force) {
        dotnet tool uninstall --global $id | Out-Null
        $has = $false
    }

    $verb = if ($has) { 'update' } else { 'install' }
    Write-Host "$command`: dotnet tool $verb"
    dotnet tool $verb --global $id --configfile $config
    if ($LASTEXITCODE -ne 0) { $failed += $command }
}
Remove-Item $config -ErrorAction SilentlyContinue

if ($failed.Count -gt 0) {
    Write-Host "Could not install or update: $($failed -join ', ')." -ForegroundColor Red
    exit 1
}

Write-Host ''
dotnet tool list --global | Select-String -Pattern 'talary\.exo'
Write-Host ''
Write-Host 'Done. Run /reload-plugins in every Claude session that uses Exo, so it starts the new version.' -ForegroundColor Green
