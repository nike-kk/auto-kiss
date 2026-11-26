# Builds one AutoKiss edition/game target and creates its install-ready release archive.
# If -GameRoot is omitted, the script uses the local .dependencies reference directory.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('KK', 'KKS')]
    [string]$Target,

    [ValidateSet('AutoKiss', 'AutoHSetup')]
    [string]$Product = 'AutoKiss',

    [string]$GameRoot,

    [string]$MSBuild
)

# ValidateSet is case-insensitive; use canonical names for artifacts and MSBuild.
$Target = $Target.ToUpperInvariant()
$Product = if ($Product -eq 'AutoKiss') { 'AutoKiss' } else { 'AutoHSetup' }

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\AutoKiss\AutoKiss.csproj'

# Rebuilding a release invalidates the previous complete matrix.
$checksumPath = Join-Path $root 'dist\SHA256SUMS.txt'
if (Test-Path $checksumPath) {
    Remove-Item -Force $checksumPath
}

# Resolve MSBuild from an explicit path, PATH, or Visual Studio Installer.
function Resolve-MSBuild([string]$ExplicitPath) {
    if ($ExplicitPath) {
        return $ExplicitPath
    }

    $command = Get-Command msbuild -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path $vswhere) {
        $found = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild `
            -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        if ($found) {
            return $found
        }
    }

    throw 'MSBuild.exe was not found. Install Visual Studio or Visual Studio Build Tools with MSBuild and the required .NET Framework targeting pack.'
}

# Release binaries must not retain local build/reference paths (for example through PDB metadata).
function Assert-NoLocalPathsInReleaseBinary([string]$Path, [string[]]$LocalPaths) {
    if (-not (Test-Path $Path)) {
        throw "Release privacy check could not find binary: $Path"
    }

    $bytes = [System.IO.File]::ReadAllBytes($Path)
    $ascii = [System.Text.Encoding]::UTF8.GetString($bytes)
    $unicode = [System.Text.Encoding]::Unicode.GetString($bytes)
    $needles = @()

    foreach ($localPath in $LocalPaths) {
        if ([String]::IsNullOrWhiteSpace($localPath)) {
            continue
        }
        $resolved = $localPath.TrimEnd('\', '/')
        $needles += $resolved
        $needles += $resolved.Replace('\', '/')
    }

    foreach ($needle in ($needles | Select-Object -Unique)) {
        if ($ascii.IndexOf($needle, [System.StringComparison]::OrdinalIgnoreCase) -ge 0 -or
            $unicode.IndexOf($needle, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
            throw "Release privacy check failed: $Path contains a local absolute path rooted at $needle"
        }
    }
}

# KK has multiple common data-directory names. KKS uses one known directory name.
function Resolve-GameDataDir([string]$Game, [string]$ReferenceRoot) {
    $candidates = if ($Game -eq 'KK') {
        @('Koikatu_Data', 'Koikatsu Party_Data')
    } else {
        @('KoikatsuSunshine_Data')
    }

    foreach ($candidate in $candidates) {
        if (Test-Path (Join-Path $ReferenceRoot "$candidate\Managed")) {
            return $candidate
        }
    }

    throw "Could not find the Managed folder for $Game. Checked: $($candidates -join ', ') below $ReferenceRoot"
}

# Resolve the reference root. Local development can keep private references in .dependencies/.
if ([String]::IsNullOrWhiteSpace($GameRoot)) {
    $localDependencies = Join-Path $root '.dependencies'
    if (Test-Path $localDependencies) {
        $GameRoot = $localDependencies
        Write-Host "Using local reference directory: $GameRoot"
    } else {
        throw 'No reference root was supplied. Pass -GameRoot or create a local .dependencies reference directory.'
    }
}

if (-not (Test-Path $GameRoot)) {
    throw "Reference root does not exist: $GameRoot"
}
$GameRoot = (Resolve-Path $GameRoot).Path

# BepInEx and Harmony are compile-time references shared by both targets.
$requiredCommonReferences = @(
    'BepInEx\core\BepInEx.dll',
    'BepInEx\core\0Harmony.dll'
)
foreach ($relativePath in $requiredCommonReferences) {
    $path = Join-Path $GameRoot $relativePath
    if (-not (Test-Path $path)) {
        throw "Required reference was not found: $path"
    }
}

$msbuildExe = Resolve-MSBuild $MSBuild
$gameDataDir = Resolve-GameDataDir $Target $GameRoot
$managedDir = Join-Path $GameRoot "$gameDataDir\Managed"

# Validate Unity references before invoking MSBuild so missing local files fail clearly.
$requiredUnityModules = if ($Target -eq 'KK') {
    @('UnityEngine.dll')
} else {
    @(
        'UnityEngine.dll',
        'UnityEngine.CoreModule.dll',
        'UnityEngine.AnimationModule.dll',
        'UnityEngine.IMGUIModule.dll',
        'UnityEngine.InputLegacyModule.dll',
        'UnityEngine.TextRenderingModule.dll'
    )
}
$missingUnityModules = @($requiredUnityModules | Where-Object {
    -not (Test-Path (Join-Path $managedDir $_))
})
if ($missingUnityModules.Count -gt 0) {
    throw "Required $Target Unity reference(s) were not found in $managedDir`: $($missingUnityModules -join ', ')"
}

$versionMatch = [regex]::Match((Get-Content (Join-Path $root 'src/AutoKiss/Plugin.cs') -Raw), 'public const string PluginVersion = "([0-9]+\.[0-9]+\.[0-9]+)";')
if (-not $versionMatch.Success) { throw 'PluginVersion constant not found.' }
$version = $versionMatch.Groups[1].Value
$dllName = "${Target}_${Product}.dll"

# Compile the shared source tree with the target-specific framework and constants.
& $msbuildExe $project `
    /t:Rebuild `
    /p:Configuration=Release `
    /p:GameTarget=$Target `
    /p:ProductTarget=$Product `
    /p:GameRoot="$GameRoot" `
    /p:GameDataDir=$gameDataDir `
    /v:minimal | Out-Host

if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE"
}

$builtDll = Join-Path $root "src\AutoKiss\bin\$Product\$Target\Release\$dllName"
if (-not (Test-Path $builtDll)) {
    throw "Build output was not found: $builtDll"
}

Assert-NoLocalPathsInReleaseBinary $builtDll @($root, $GameRoot, $env:USERPROFILE)

# Stage only the plugin and license in the release archive.
$targetDistRoot = Join-Path $root "dist\$Product\$Target"
if (Test-Path $targetDistRoot) {
    Remove-Item -Recurse -Force $targetDistRoot
}
$packageRoot = Join-Path $targetDistRoot "BepInEx\plugins\$Product"
New-Item -ItemType Directory -Force -Path $packageRoot | Out-Null
Copy-Item -Force $builtDll (Join-Path $packageRoot $dllName)
Copy-Item -Force (Join-Path $root 'LICENSE') (Join-Path $targetDistRoot 'LICENSE')

$zipPath = Join-Path $root "dist\${Product}_v${version}_$Target.zip"
if (Test-Path $zipPath) {
    Remove-Item -Force $zipPath
}
Compress-Archive -Path (Join-Path $targetDistRoot '*') -DestinationPath $zipPath

$framework = if ($Target -eq 'KK') { '.NET Framework 3.5' } else { '.NET Framework 4.6' }
Write-Host "Target framework: $framework"
Write-Host "Reference root: $GameRoot"
Write-Host "Game data dir: $gameDataDir"
Write-Host "Built: $builtDll"
Write-Host "Package: $zipPath"

# The only pipeline output is the archive path for build-all.ps1.
Write-Output $zipPath
