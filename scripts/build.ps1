[CmdletBinding()]
param(
    [string] $DotnetPath,
    [string] $DalamudHome
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$buildDirectory = Join-Path $repositoryRoot 'artifacts\build'
$packageDirectory = Join-Path $repositoryRoot 'artifacts\AlxBag'
$archivePath = Join-Path $repositoryRoot 'artifacts\latest.zip'

if (-not $DotnetPath) {
    $localDotnet = Join-Path $repositoryRoot '.tools\dotnet\dotnet.exe'
    if (Test-Path -LiteralPath $localDotnet -PathType Leaf) {
        $DotnetPath = $localDotnet
    } else {
        $dotnetCommand = Get-Command dotnet -ErrorAction Stop
        $DotnetPath = $dotnetCommand.Source
    }
}

function Invoke-Dotnet {
    param([string[]] $Arguments)
    & $DotnetPath @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments -join ' ') failed with exit code $LASTEXITCODE."
    }
}

$previousDalamudHome = $env:DALAMUD_HOME
try {
    if ($DalamudHome) {
        $resolvedDalamudHome = (Resolve-Path -LiteralPath $DalamudHome -ErrorAction Stop).Path
        if (-not (Test-Path -LiteralPath (Join-Path $resolvedDalamudHome 'Dalamud.dll'))) {
            throw "Dalamud.dll not found in $resolvedDalamudHome."
        }
        $env:DALAMUD_HOME = $resolvedDalamudHome
    }
    $effectiveDalamudHome = $env:DALAMUD_HOME
    if (-not $effectiveDalamudHome) {
        $effectiveDalamudHome = Join-Path $env:APPDATA 'XIVLauncher\addon\Hooks\dev'
    }
    $dalamudAssembly = Join-Path $effectiveDalamudHome 'Dalamud.dll'
    if (-not (Test-Path -LiteralPath $dalamudAssembly -PathType Leaf)) {
        throw "Dalamud.dll not found at $dalamudAssembly. Install Dalamud or pass -DalamudHome."
    }
    $dalamudVersion = [Reflection.AssemblyName]::GetAssemblyName($dalamudAssembly).Version
    if ($dalamudVersion.Major -ne 15) {
        throw "This release targets Dalamud API 15, but the supplied Dalamud assembly is version $dalamudVersion. Use matching dependencies or migrate the plugin."
    }

    $pluginProject = Join-Path $repositoryRoot 'src\AlxBag\AlxBag.csproj'
    $testProject = Join-Path $repositoryRoot 'tests\AlxBag.Core.Tests\AlxBag.Core.Tests.csproj'
    Invoke-Dotnet -Arguments @('restore', $testProject)
    Invoke-Dotnet -Arguments @('run', '--project', $testProject, '--configuration', 'Release', '--no-restore')
    Invoke-Dotnet -Arguments @('restore', $pluginProject)
    Invoke-Dotnet -Arguments @('build', $pluginProject, '--configuration', 'Release', '--no-restore', '--output', $buildDirectory)

    # Only our own runtime assemblies belong in a plugin package. Dalamud supplies its assemblies.
    $manifestCandidates = @(
        (Join-Path $buildDirectory 'AlxBag.json'),
        (Join-Path $buildDirectory 'AlxBag\AlxBag.json')
    )
    $manifestPath = $manifestCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    if (-not $manifestPath) {
        throw 'The build did not generate AlxBag.json. Check the Dalamud SDK packaging output.'
    }
    $manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($manifest.InternalName -ne 'AlxBag' -or [int] $manifest.DalamudApiLevel -ne 15) {
        throw 'The generated manifest must describe AlxBag for Dalamud API 15.'
    }
    New-Item -ItemType Directory -Path $packageDirectory -Force | Out-Null
    $packageFiles = @()
    # Update dependencies first; the main DLL is the development-plugin reload trigger.
    foreach ($fileName in @('AlxBag.Core.dll')) {
        $sourceFile = Join-Path $buildDirectory $fileName
        if (-not (Test-Path -LiteralPath $sourceFile -PathType Leaf)) {
            throw "Required build output is missing: $sourceFile"
        }
        $targetFile = Join-Path $packageDirectory $fileName
        Copy-Item -LiteralPath $sourceFile -Destination $targetFile -Force
        $packageFiles += $targetFile
    }
    $targetManifest = Join-Path $packageDirectory 'AlxBag.json'
    Copy-Item -LiteralPath $manifestPath -Destination $targetManifest -Force
    $packageFiles += $targetManifest
    $dependencyManifest = Join-Path $buildDirectory 'AlxBag.deps.json'
    if (Test-Path -LiteralPath $dependencyManifest -PathType Leaf) {
        $targetDependencies = Join-Path $packageDirectory 'AlxBag.deps.json'
        Copy-Item -LiteralPath $dependencyManifest -Destination $targetDependencies -Force
        $packageFiles += $targetDependencies
    }
    $mainAssembly = Join-Path $buildDirectory 'AlxBag.dll'
    if (-not (Test-Path -LiteralPath $mainAssembly -PathType Leaf)) {
        throw "Required build output is missing: $mainAssembly"
    }
    $targetAssembly = Join-Path $packageDirectory 'AlxBag.dll'
    Copy-Item -LiteralPath $mainAssembly -Destination $targetAssembly -Force
    $packageFiles += $targetAssembly
    $iconSource = Join-Path $repositoryRoot 'assets\alxbag-icon.png'
    if (Test-Path -LiteralPath $iconSource -PathType Leaf) {
        $targetIcon = Join-Path $packageDirectory 'alxbag-icon.png'
        Copy-Item -LiteralPath $iconSource -Destination $targetIcon -Force
        $packageFiles += $targetIcon
        Copy-Item -LiteralPath $iconSource -Destination (Join-Path $buildDirectory 'alxbag-icon.png') -Force
    }
    Compress-Archive -LiteralPath $packageFiles -DestinationPath $archivePath -Force
    Write-Host "Plugin: $(Join-Path $packageDirectory 'AlxBag.dll')"
    Write-Host "Paket:  $archivePath"
    Write-Host "Version: $($manifest.AssemblyVersion), Dalamud API $($manifest.DalamudApiLevel)"
} finally {
    $env:DALAMUD_HOME = $previousDalamudHome
}
