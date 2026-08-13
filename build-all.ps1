# Builds the KK and KKS AutoKiss Flow release archives and writes SHA-256 checksums.

[CmdletBinding()]
param(
    [string]$KKGameRoot,
    [string]$KKSGameRoot,

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [string]$MSBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$buildScript = Join-Path $root 'build.ps1'
$localDependencies = Join-Path $root '.dependencies'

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

# Build each target independently because their Unity versions and target frameworks differ.
& $buildScript -Target KK -GameRoot $KKGameRoot -Configuration $Configuration -MSBuild $MSBuild
& $buildScript -Target KKS -GameRoot $KKSGameRoot -Configuration $Configuration -MSBuild $MSBuild

$releaseFiles = @(
    (Join-Path $root 'dist\AutoKissFlow_v0.5.0_KK.zip'),
    (Join-Path $root 'dist\AutoKissFlow_v0.5.0_KKS.zip')
)

# Generate checksums only after both release archives exist.
$checksumPath = Join-Path $root 'dist\SHA256SUMS.txt'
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
