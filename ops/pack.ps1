<#
.SYNOPSIS  Tests the engine and publishes CyberQuest.Engine as a NuGet package into the local feed.
.EXAMPLE   .\ops\pack.ps1
.EXAMPLE   .\ops\pack.ps1 -Feed D:\Dev\NuGetLocalFeed -SkipTests
#>
param(
    [string]$Feed = 'D:\Dev\NuGetLocalFeed',
    [string]$Configuration = 'Release',
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    if (-not $SkipTests) { dotnet test tests/CyberQuest.Engine.Tests -c $Configuration; if ($LASTEXITCODE) { throw 'tests failed' } }
    New-Item -ItemType Directory -Force $Feed | Out-Null
    dotnet pack src/CyberQuest.Engine -c $Configuration -o $Feed
    if ($LASTEXITCODE) { throw 'pack failed' }
    Get-ChildItem $Feed -Filter 'CyberQuest.Engine.*.nupkg' | Sort-Object LastWriteTime | Select-Object -Last 1 | ForEach-Object { "Packed: $($_.FullName)" }
}
finally { Pop-Location }
