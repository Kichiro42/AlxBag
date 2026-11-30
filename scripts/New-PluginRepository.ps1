[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $ReleaseZipUrl,
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+\.\d+$')]
    [string] $Version,
    [string] $ManifestPath,
    [string] $OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $ManifestPath) { $ManifestPath = Join-Path $PSScriptRoot '..\artifacts\SphereBag\SphereBag.json' }
if (-not $OutputPath) { $OutputPath = Join-Path $PSScriptRoot '..\artifacts\repo.json' }
$releaseUri = $null
if (-not [Uri]::TryCreate($ReleaseZipUrl, [UriKind]::Absolute, [ref] $releaseUri) -or
    $releaseUri.Scheme -ne 'https' -or $releaseUri.IsLoopback -or
    $releaseUri.UserInfo -or $releaseUri.Fragment -or
    -not $releaseUri.AbsolutePath.EndsWith('.zip', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'ReleaseZipUrl must be a direct HTTPS URL to a public .zip file, without credentials or a fragment.'
}
$releaseHost = $releaseUri.DnsSafeHost.ToLowerInvariant().TrimEnd('.')
if ($releaseHost -notmatch '\.' -or
    $releaseHost -match '(^|\.)(example\.(com|org|net)|localhost)$' -or
    $releaseHost -match '\.(local|internal|test|invalid)$' -or
    $releaseUri.AbsolutePath -match '(?i)([<>]|/OWNER/|/YOUR[-_]|/REPO/|/PLACEHOLDER/)') {
    throw 'Replace the placeholder with the public download URL of your uploaded release package.'
}
$literalAddress = $null
if ([Net.IPAddress]::TryParse($releaseHost, [ref] $literalAddress)) {
    $addressBytes = $literalAddress.GetAddressBytes()
    if ($literalAddress.AddressFamily -ne [Net.Sockets.AddressFamily]::InterNetwork -or
        $addressBytes[0] -in @(0, 10, 127) -or $addressBytes[0] -ge 224 -or
        ($addressBytes[0] -eq 169 -and $addressBytes[1] -eq 254) -or
        ($addressBytes[0] -eq 172 -and $addressBytes[1] -ge 16 -and $addressBytes[1] -le 31) -or
        ($addressBytes[0] -eq 192 -and $addressBytes[1] -eq 168)) {
        throw 'ReleaseZipUrl must use a public host, not a private or local IP address.'
    }
}

$manifest = Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($manifest.InternalName -cne 'SphereBag' -or [int] $manifest.DalamudApiLevel -ne 15) {
    throw 'ManifestPath must point to the generated SphereBag manifest for Dalamud API 15.'
}
if ($manifest.AssemblyVersion -ne $Version) {
    throw "Requested version $Version differs from the built manifest version $($manifest.AssemblyVersion). Build the matching release first."
}
foreach ($propertyName in @('DownloadLinkInstall', 'DownloadLinkUpdate', 'DownloadLinkTesting')) {
    $manifest | Add-Member -NotePropertyName $propertyName -NotePropertyValue $releaseUri.AbsoluteUri -Force
}
$manifest | Add-Member -NotePropertyName IsHide -NotePropertyValue $false -Force
$manifest | Add-Member -NotePropertyName IsTestingExclusive -NotePropertyValue $false -Force
$manifest | Add-Member -NotePropertyName LastUpdate -NotePropertyValue ([DateTimeOffset]::UtcNow.ToUnixTimeSeconds()) -Force
$resolvedOutput = [IO.Path]::GetFullPath($OutputPath)
$outputDirectory = [IO.Path]::GetDirectoryName($resolvedOutput)
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$json = ConvertTo-Json -InputObject @($manifest) -Depth 20
[IO.File]::WriteAllText($resolvedOutput, $json + [Environment]::NewLine, (New-Object Text.UTF8Encoding($false)))
Write-Host "Repository-Datei: $resolvedOutput"
Write-Host 'Upload this JSON separately and use its public HTTPS URL in Dalamud. Download reachability was not checked.'
