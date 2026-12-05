#!/usr/bin/env pwsh
# Runs the web tests and builds, the unit tests, and packs every Exo tool into ./artifacts.
[CmdletBinding()]
param(
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'

function Invoke-Step([string]$Name, [scriptblock]$Command) {
    Write-Host "==> $Name" -ForegroundColor Cyan
    & $Command
    if ($LASTEXITCODE -ne 0) {
        throw "$Name failed with exit code $LASTEXITCODE"
    }
}

Push-Location $root
try {
    $installed = Join-Path $root 'node_modules/.package-lock.json'
    $lock = Join-Path $root 'package-lock.json'
    if (-not (Test-Path $installed) -or (Get-Item $lock).LastWriteTimeUtc -gt (Get-Item $installed).LastWriteTimeUtc) {
        Invoke-Step 'npm ci' { npm ci }
    }
    # The plugin carries the tools' version, so a copied plugin updates when the tools do. Neither file counts towards
    # the version (version.json), so committing the stamp does not move it on.
    $version = (dotnet msbuild (Join-Path $root 'src/Exo.Platform') -nologo -restore -t:GetBuildVersion -getProperty:NuGetPackageVersion -p:SkipWebBuild=true | Select-Object -Last 1).Trim()
    if ($LASTEXITCODE -ne 0 -or $version -notmatch '^\d+\.\d+\.\d+') {
        throw "Could not read the version: $version"
    }
    foreach ($file in 'plugins/exo/.claude-plugin/plugin.json', '.claude-plugin/marketplace.json') {
        $path = Join-Path $root $file
        $json = [System.IO.File]::ReadAllText($path)
        $stamped = [regex]::Replace($json, '"version":\s*"[^"]*"', "`"version`": `"$version`"")
        if ($stamped -ne $json) {
            [System.IO.File]::WriteAllText($path, $stamped)
        }
    }
    Write-Host "Version $version" -ForegroundColor Cyan

    Invoke-Step 'npm test' { npm test }
    Invoke-Step 'npm run build' { npm run build }

    foreach ($tests in 'Exo.Platform.UnitTests', 'ExoCode.UnitTests', 'ExoRelease.UnitTests', 'ExoInvestigate.UnitTests') {
        Invoke-Step "dotnet test $tests" { dotnet test --project (Join-Path $root "test/$tests") --configuration $Configuration -p:SkipWebBuild=true }
    }

    if (Test-Path $artifacts) {
        Remove-Item $artifacts -Recurse -Force
    }
    foreach ($project in 'Exo.Platform', 'ExoCode', 'ExoRelease', 'ExoInvestigate') {
        Invoke-Step "dotnet pack $project" {
            dotnet pack (Join-Path $root "src/$project") --configuration $Configuration --output $artifacts -p:SkipWebBuild=true
        }
    }
}
finally {
    Pop-Location
}

Write-Host "Packages written to $artifacts" -ForegroundColor Green
