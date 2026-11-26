# Builds all four edition/game release archives and writes SHA-256 checksums.

[CmdletBinding()]
param(
    [string]$KKGameRoot,
    [string]$KKSGameRoot,

    [string]$MSBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$buildScript = Join-Path $PSScriptRoot 'build.ps1'
$localDependencies = Join-Path $root '.dependencies'

# A previous completion marker must not survive a failed matrix build.
$checksumPath = Join-Path $root 'dist\SHA256SUMS.txt'
if (Test-Path $checksumPath) {
    Remove-Item -Force $checksumPath
}

# Resolve omitted roots from the local private reference directory.
if ([String]::IsNullOrWhiteSpace($KKGameRoot) -and (Test-Path $localDependencies)) {
    $KKGameRoot = $localDependencies
}
if ([String]::IsNullOrWhiteSpace($KKSGameRoot) -and (Test-Path $localDependencies)) {
    $KKSGameRoot = $localDependencies
}

if ([String]::IsNullOrWhiteSpace($KKGameRoot)) {
    throw 'KK reference root is missing. Pass -KKGameRoot or create .dependencies.'
}
if ([String]::IsNullOrWhiteSpace($KKSGameRoot)) {
    throw 'KKS reference root is missing. Pass -KKSGameRoot or create .dependencies.'
}

# Build both editions for each game independently.
$releaseFiles = foreach ($product in @('AutoKiss', 'AutoHSetup')) {
    & $buildScript -Product $product -Target KK -GameRoot $KKGameRoot -MSBuild $MSBuild
    & $buildScript -Product $product -Target KKS -GameRoot $KKSGameRoot -MSBuild $MSBuild
}

if (@($releaseFiles).Count -ne 4 -or @($releaseFiles | Select-Object -Unique).Count -ne 4) {
    throw 'Expected four distinct edition/game archives.'
}

# Generate checksums only after all four release archives exist.
$lines = foreach ($file in $releaseFiles) {
    if (-not (Test-Path $file)) {
        throw "Expected release file was not produced: $file"
    }
    $hash = Get-FileHash -Algorithm SHA256 -Path $file
    "{0}  {1}" -f $hash.Hash.ToLowerInvariant(), (Split-Path -Leaf $file)
}
$lines | Set-Content -Encoding ASCII -Path $checksumPath

Write-Host ''
Write-Host 'Release files:'
$releaseFiles | ForEach-Object { Write-Host "  $_" }
Write-Host "  $checksumPath"
