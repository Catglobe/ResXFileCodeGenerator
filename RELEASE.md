# Publishing a release

The [Release workflow](https://github.com/Catglobe/ResXFileCodeGenerator/actions/workflows/release.yaml) runs on pushes to `main`. Merge a Conventional Commit since the last release: `fix:` for a patch, `feat:` for a minor release, or a `BREAKING CHANGE:` footer for a major release. If you squash merge, use the Conventional Commit format in the squash commit; include the breaking-change footer in its body when needed.

After the tests pass, semantic-release sets the package version, pushes the Git tag, publishes `Catglobe.ResXFileCodeGenerator` to NuGet.org using Trusted Publishing, and creates the GitHub release.

If a run failed before pushing the tag, retry with the latest `main` using **Run workflow** in GitHub Actions or `gh workflow run release.yaml --ref main`. A manual run still needs a release-worthy commit since the last tag.

If the tag was pushed, a rerun sees that version as already released. Check both NuGet.org and GitHub Releases. If neither was published, remove the tag from the failed run before retrying. If either was published, keep the tag and recover the missing publication separately.
