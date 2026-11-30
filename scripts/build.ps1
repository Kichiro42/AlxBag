[CmdletBinding()]
param(
    [string] $DotnetPath,
    [string] $DalamudHome
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$buildDirectory = Join-Path $repositoryRoot 'artifacts\build'
# Retain the installed plugin ID and the existing dev-plugin path.
$pluginInternalName = 'AlxBag'
$packageDirectory = Join-Path $repositoryRoot "artifacts\$pluginInternalName"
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

function Initialize-KamiToolKitSource {
    param([string] $PluginProject)

    $projectXml = [xml](Get-Content -LiteralPath $PluginProject -Raw)
    $revision = [string]$projectXml.Project.PropertyGroup.KamiToolKitRevision
    $archiveHash = '272B0B377479E9513EFA3E9D74B47A088F00D2848E8297CF9224738B30208203'
    $dependencyDirectory = Join-Path $repositoryRoot 'artifacts\upstream-dependencies'
    $sourceDirectory = Join-Path $dependencyDirectory "KamiToolKit-$revision"
    if (Test-Path -LiteralPath (Join-Path $sourceDirectory 'KamiToolKit.csproj') -PathType Leaf) {
        return $sourceDirectory
    }

    New-Item -ItemType Directory -Path $dependencyDirectory -Force | Out-Null
    $archive = Join-Path $dependencyDirectory "KamiToolKit-$($revision.Substring(0, 8)).tar.gz"
    if (-not (Test-Path -LiteralPath $archive -PathType Leaf)) {
        $uri = "https://codeload.github.com/MidoriKami/KamiToolKit/tar.gz/$revision"
        Invoke-WebRequest -UseBasicParsing -Uri $uri -OutFile "$archive.download"
        if ((Get-FileHash -LiteralPath "$archive.download").Hash -ne $archiveHash) {
            throw 'Downloaded KamiToolKit source archive failed checksum verification.'
        }
        Move-Item -LiteralPath "$archive.download" -Destination $archive
    }
    if ((Get-FileHash -LiteralPath $archive).Hash -ne $archiveHash) {
        throw "KamiToolKit source archive has an unexpected checksum: $archive"
    }
    & tar.exe -xzf $archive -C $dependencyDirectory
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath (Join-Path $sourceDirectory 'KamiToolKit.csproj') -PathType Leaf)) {
        throw 'Could not extract the pinned KamiToolKit source.'
    }
    return $sourceDirectory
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

    $pluginProject = Join-Path $repositoryRoot 'src\SphereBag\SphereBag.csproj'
    $kamiSource = Initialize-KamiToolKitSource -PluginProject $pluginProject
    $testProject = Join-Path $repositoryRoot 'tests\SphereBag.Core.Tests\SphereBag.Core.Tests.csproj'
    Invoke-Dotnet -Arguments @('restore', $testProject)
    Invoke-Dotnet -Arguments @('run', '--project', $testProject, '--configuration', 'Release', '--no-restore')
    Invoke-Dotnet -Arguments @('restore', $pluginProject, '--maxcpucount:1')
    Invoke-Dotnet -Arguments @('build', $pluginProject, '--configuration', 'Release', '--no-restore', '--maxcpucount:1', '--output', $buildDirectory)

    # Include the plugin's private dependencies. Dalamud supplies its own assemblies.
    $manifestCandidates = @(
        (Join-Path $buildDirectory "$pluginInternalName.json"),
        (Join-Path $buildDirectory "$pluginInternalName\$pluginInternalName.json")
    )
    $manifestPath = $manifestCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    if (-not $manifestPath) {
        throw "The build did not generate $pluginInternalName.json. Check the Dalamud SDK packaging output."
    }
    $manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($manifest.Name -cne 'SphereBag' -or $manifest.InternalName -cne $pluginInternalName -or [int] $manifest.DalamudApiLevel -ne 15) {
        throw 'The generated manifest must describe SphereBag for Dalamud API 15.'
    }
    New-Item -ItemType Directory -Path $packageDirectory -Force | Out-Null
    $packageFiles = @()
    # Update dependencies first; the main DLL is the development-plugin reload trigger.
    foreach ($fileName in @('SphereBag.Core.dll', 'KamiToolKit.dll', 'SixLabors.ImageSharp.dll')) {
        $sourceFile = Join-Path $buildDirectory $fileName
        if (-not (Test-Path -LiteralPath $sourceFile -PathType Leaf)) {
            throw "Required build output is missing: $sourceFile"
        }
        $targetFile = Join-Path $packageDirectory $fileName
        Copy-Item -LiteralPath $sourceFile -Destination $targetFile -Force
        $packageFiles += $targetFile
    }
    $nugetRoot = $env:NUGET_PACKAGES
    if (-not $nugetRoot) {
        $nugetRoot = Join-Path $env:USERPROFILE '.nuget\packages'
    }
    $kamiAssetsSource = Join-Path $kamiSource 'Assets'
    $kamiAssetsTarget = Join-Path $packageDirectory 'Assets'
    New-Item -ItemType Directory -Path $kamiAssetsTarget -Force | Out-Null
    Copy-Item -Path (Join-Path $kamiAssetsSource '*') -Destination $kamiAssetsTarget -Recurse -Force
    $packageFiles += $kamiAssetsTarget
    $dependencyLicenses = @{
        'KamiToolKit-LICENSE' = Join-Path $kamiSource 'LICENSE'
        'ImageSharp-LICENSE' = Join-Path $nugetRoot 'sixlabors.imagesharp\3.1.12\LICENSE'
    }
    foreach ($name in $dependencyLicenses.Keys) {
        $targetLicense = Join-Path $packageDirectory $name
        Copy-Item -LiteralPath $dependencyLicenses[$name] -Destination $targetLicense -Force
        $packageFiles += $targetLicense
    }
    $targetManifest = Join-Path $packageDirectory "$pluginInternalName.json"
    Copy-Item -LiteralPath $manifestPath -Destination $targetManifest -Force
    $packageFiles += $targetManifest
    $dependencyManifest = Join-Path $buildDirectory "$pluginInternalName.deps.json"
    if (Test-Path -LiteralPath $dependencyManifest -PathType Leaf) {
        $targetDependencies = Join-Path $packageDirectory "$pluginInternalName.deps.json"
        Copy-Item -LiteralPath $dependencyManifest -Destination $targetDependencies -Force
        $packageFiles += $targetDependencies
    }
    $mainAssembly = Join-Path $buildDirectory "$pluginInternalName.dll"
    if (-not (Test-Path -LiteralPath $mainAssembly -PathType Leaf)) {
        throw "Required build output is missing: $mainAssembly"
    }
    $targetAssembly = Join-Path $packageDirectory "$pluginInternalName.dll"
    $packageFiles += $mainAssembly
    foreach ($fileName in @('LICENSE', 'THIRD-PARTY-NOTICES.md')) {
        $sourceFile = Join-Path $repositoryRoot $fileName
        $targetFile = Join-Path $packageDirectory $fileName
        Copy-Item -LiteralPath $sourceFile -Destination $targetFile -Force
        $packageFiles += $targetFile
    }
    $iconSource = Join-Path $repositoryRoot 'assets\spherebag-icon.png'
    if (Test-Path -LiteralPath $iconSource -PathType Leaf) {
        $targetIcon = Join-Path $packageDirectory 'spherebag-icon.png'
        Copy-Item -LiteralPath $iconSource -Destination $targetIcon -Force
        $packageFiles += $targetIcon
        Copy-Item -LiteralPath $iconSource -Destination (Join-Path $buildDirectory 'spherebag-icon.png') -Force
    }
    Compress-Archive -LiteralPath $packageFiles -DestinationPath $archivePath -Force

    # Copy the DLL after packaging so the archiver cannot lock the DLL Dalamud reloads.
    Copy-Item -LiteralPath $mainAssembly -Destination $targetAssembly -Force
    Write-Host "Plugin: $targetAssembly"
    Write-Host "Paket:  $archivePath"
    Write-Host "Version: $($manifest.AssemblyVersion), Dalamud API $($manifest.DalamudApiLevel)"
} finally {
    $env:DALAMUD_HOME = $previousDalamudHome
}
