# Publishing a SphereBag release

SphereBag ships from [GitHub Releases](https://github.com/Kichiro42/SphereBag/releases). Dalamud reads the live [custom plugin catalog](https://raw.githubusercontent.com/Kichiro42/SphereBag/main/pluginmaster.json) from `main`. Publish and verify the package before updating that catalog.

## 1. Choose the version and prepare the release PR

Use the latest published release, the live catalog and the changes merged since that release to choose the next four-part version. Increase the major number for incompatible changes, the minor number for compatible features, or the patch number for fixes and cosmetic updates. Use zero for the fourth part in ordinary releases. For version `2.1.2.0`, the tag is `v2.1.2.0` and the release title is `SphereBag v2.1.2.0`. Confirm the version before proceeding if the maintainer requests approval.

Fetch `origin` and start a release branch from the current `origin/main`. Check GitHub Releases and remote tags for the proposed version. Each release needs these three changes.

| File | Change |
| --- | --- |
| [SphereBag.csproj](../src/SphereBag/SphereBag.csproj) | Set `<Version>` to the new four-part version. This is the source of the package version. |
| [CHANGELOG.md](../CHANGELOG.md) | Add the version, release date and user-facing changes. |
| [ProjectInfo.cs](../src/SphereBag/ProjectInfo.cs) | Add the matching entry to the in-game changelog. |

Open a pull request against `main`. Wait for the required GitHub checks, including **Secret scan** and **Build, test and package**, and merge through the normal branch protection rules. The CI build runs [scripts/build.ps1](../scripts/build.ps1), which runs the core tests and packages the plugin. To reproduce it locally, follow [Build locally](../README.md#build-locally) with the matching Dalamud dependencies. After a successful local build, check `artifacts/SphereBag/SphereBag.json` for the expected `AssemblyVersion`.

## 2. Tag the merged commit and publish

Fetch `origin/main` after the merge. Identify the resulting commit on `main` that contains the release PR. Confirm it is reachable from `origin/main` and inspect its project version and changelog entries before tagging. Use that commit's exact SHA, since `main` may advance after the merge. From the repository root in PowerShell, replace the example values with the approved version and verified commit.

```powershell
$version = '2.1.2.0'
$tag = "v$version"
$releaseCommit = '<verified commit SHA from main>'
git merge-base --is-ancestor $releaseCommit origin/main
if ($LASTEXITCODE -ne 0) { throw 'The release commit must be on origin/main.' }
$projectXml = git show "${releaseCommit}:src/SphereBag/SphereBag.csproj"
if ($LASTEXITCODE -ne 0) { throw 'Could not read the tagged project source.' }
$project = [xml]($projectXml -join "`n")
if ($project.SelectSingleNode('/Project/PropertyGroup/Version').InnerText -cne $version) {
    throw "The project version on $releaseCommit must be $version."
}

$repositoryChangelog = git show "${releaseCommit}:CHANGELOG.md"
if ($LASTEXITCODE -ne 0) { throw 'Could not read the repository changelog.' }
$inGameChangelog = git show "${releaseCommit}:src/SphereBag/ProjectInfo.cs"
if ($LASTEXITCODE -ne 0) { throw 'Could not read the in-game changelog.' }
$versionPattern = [regex]::Escape($version)
# git show returns an array of lines. Join them so -notmatch returns a Boolean.
if (($repositoryChangelog -join "`n") -notmatch "(?m)^## $versionPattern ") {
    throw "The repository changelog is missing version $version."
}
if (($inGameChangelog -join "`n") -notmatch ('(?m)^\s*\("{0}",' -f $versionPattern)) {
    throw "The in-game changelog is missing version $version."
}
```

Once the version matches and you have confirmed the tag is available, create and push the annotated tag.

```powershell
git tag -a $tag $releaseCommit -m "SphereBag $tag"
if ($LASTEXITCODE -ne 0) { throw 'Tag creation failed.' }
git push origin "refs/tags/$tag"
```

The tag push starts the [Release workflow](../.github/workflows/release.yml). It builds the package, checks that the generated manifest's `AssemblyVersion` matches the tag and publishes `artifacts/latest.zip` as `latest.zip`. Find the run for the tag and commit, then wait for it to succeed. With GitHub CLI, use `gh run list --workflow release.yml --branch $tag` and `gh run watch <run-id> --exit-status`.

Open the published release and verify that the title and tag match and that the release is public and stable. Download `latest.zip` using its public release URL and read the `SphereBag.json` inside the ZIP. Confirm that `AssemblyVersion` matches the release version, `InternalName` is `SphereBag`, and `DalamudApiLevel` matches the intended catalog entry. Use the actual download URL from this check for the catalog PR.

## 3. Update the live Dalamud catalog

Once the package passes those checks, open a catalog PR from the current `origin/main` and update the SphereBag entry in [pluginmaster.json](../pluginmaster.json).

| Field | Value |
| --- | --- |
| `AssemblyVersion` | `AssemblyVersion` from the ZIP manifest, without the `v` prefix |
| `DownloadLinkInstall` | Verified `https://github.com/Kichiro42/SphereBag/releases/download/<tag>/latest.zip` URL |
| `DownloadLinkUpdate` | Same direct URL as `DownloadLinkInstall` |
| `Changelog` | User-facing notes for this release |

Parse the edited JSON and verify that both URLs point to the published asset. Link the release in the catalog PR and merge once the required checks pass. Check that `main` has not already switched to a newer catalog version. The live SphereBag catalog is deployed by merging `pluginmaster.json` to `main`.

After merging, fetch the [public catalog](https://raw.githubusercontent.com/Kichiro42/SphereBag/main/pluginmaster.json) and compare the SphereBag entry with the verified release version and download URL. Store the response in a variable before piping it to `Where-Object` so PowerShell filters the individual entries in the JSON array.

```powershell
$verifiedDownloadUrl = '<verified public latest.zip URL>'
$catalog = Invoke-RestMethod -Uri 'https://raw.githubusercontent.com/Kichiro42/SphereBag/main/pluginmaster.json' -ErrorAction Stop
$entries = @($catalog | Where-Object InternalName -eq 'SphereBag')
if ($entries.Count -ne 1) { throw 'Expected exactly one SphereBag entry.' }
$entry = $entries[0]
if ($entry.AssemblyVersion -cne $version -or
    $entry.DownloadLinkInstall -cne $verifiedDownloadUrl -or
    $entry.DownloadLinkUpdate -cne $verifiedDownloadUrl) {
    throw "The public catalog does not match the verified release $version."
}
```

Confirm that the shared download URL is publicly reachable. If the public URL still serves the previous catalog, check `origin/main` and retry the public URL before reporting completion. Report the release link, catalog PR and verified version.

## Recover a failed release

- **Branch protection rejects a push to `main`.** Push the changes to a branch and open a PR. Let the required checks run before merging.
- **The manifest version differs from the tag.** Inspect `<Version>` in the exact tagged commit. A changelog or catalog edit cannot set the package version. Correct the project through a PR. If a failed attempt already reserved the intended tag, check for a published release and active runs before resolving the tag collision with the maintainer. A published tag and its package must stay paired with the original source.
- **The tagged source is correct and a run failed for a transient reason.** Check existing runs for the tag and retry the failed run if appropriate. If no tag-triggered run exists, dispatch the Release workflow with the verified tag as both the workflow ref and the `tag` input, and supply `SphereBag <tag>` as the title. Check for an active or successful run before dispatching.
- **The ZIP is missing or fails verification.** Keep the live catalog on its last verified release while diagnosing the workflow. If a catalog update already went live, use a corrective PR to restore the previous version, both URLs and its changelog.

In `v2.1.2.0`, the first run built `2.1.1.0` because the project file still held the old version. The direct push to `main` also lacked its required checks. A corrected project version, successful package run and merged PR restored agreement between the tag, package and catalog. The steps above check those conditions before each publication.

## Host a separate custom repository

Follow [Build locally](../README.md#build-locally) to generate the package and manifest. Run the following steps from the repository root.

1. Publish `artifacts\latest.zip` as a release asset or on a public HTTPS host.
2. Generate the repository JSON using the direct download URL and the `AssemblyVersion` from the generated manifest.

   ```powershell
   $releaseUrl = Read-Host 'Direct HTTPS download URL for latest.zip'
   $releaseVersion = Read-Host 'Version from the packaged SphereBag manifest'
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\New-PluginRepository.ps1 -ReleaseZipUrl $releaseUrl -Version $releaseVersion
   ```

3. Publish `artifacts\repo.json` at a public HTTPS URL.
4. Add that URL under **Experimental → Custom Plugin Repositories** in `/xlsettings`, then install SphereBag through `/xlplugins`.

See the [repository generation script](../scripts/New-PluginRepository.ps1) and the [Dalamud manifest and packaging documentation](https://github.com/goatcorp/DalamudPackager).
