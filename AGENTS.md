# SphereBag repository instructions

For version bumps, release tags, GitHub Releases, or Dalamud catalog changes, read [Publishing a SphereBag release](docs/RELEASING.md) before making changes.

- Set the package version in `src/SphereBag/SphereBag.csproj` and update both changelogs. Publish the release from the merged, checked release commit on `main`.
- Verify that the GitHub Release serves `latest.zip` and that the manifest inside it matches the tag. Then update the live Dalamud catalog through `pluginmaster.json` on `main`.
- Respect branch protection and use pull requests. Preserve published release tags and check for an existing workflow run before starting a retry.
