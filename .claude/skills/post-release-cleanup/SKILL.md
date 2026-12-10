---
name: post-release-cleanup
description: Merges a released release/* branch back into its line (main, support/18.x, or support/17.x), tags the merge commit, creates the GitHub Release, bumps version.json for the next cycle, and deletes the release branch. Use after the release build has published the package to MyGet and NuGet.org.
allowed-tools: Bash, Read, Edit, AskUserQuestion
---

# Post-Release Cleanup (satellite)

Run this **after** the release branch's CI build has published the package: its Prerelease stage
(MyGet) and its Release stage (NuGet.org, after a manual approval in the run) both succeeded. This is
the point where a version is actually shipped, so tagging and creating the GitHub Release happen here,
not on branch push.

## Workflow

1. **Confirm the release actually shipped.** Ask the user (AskUserQuestion) to confirm the release
   branch's build published to MyGet and NuGet.org (Prerelease and Release stages green). If not
   confirmed, stop — do not tag or merge an unpublished release.

2. **Identify the release branch and its target:**
   - `release/*` branches cut from `main` merge back into `main` (v19)
   - `release/*` branches cut from `support/18.x` merge back into `support/18.x` (v18)
   - `release/*` branches cut from `support/17.x` merge back into `support/17.x` (v17)

   Never delete `main`, `support/18.x` or `support/17.x`.

   If ambiguous, ask the user.

3. **Fetch latest state:**
   ```bash
   git fetch origin --tags
   ```

4. **Merge the release branch into its target:**
   ```bash
   git checkout main                  # or support/18.x, support/17.x
   git pull origin main                # or support/18.x, support/17.x
   git merge --no-ff origin/release/<name> -m "Merge release/<name> into <target>"   # <target> = the branch checked out above
   ```

   If git says "Already up to date", there is no merge commit to tag. Usually the `--allow-empty` step
   in `/release-management` was skipped (an empty-diff release), or the branch was already merged (for
   example on a re-run). Stop and report.

5. **Read the shipped version** from `version.json` on the merge commit (this is the released version set
   by `/release-management`, e.g. `18.0.0` or `19.0.0`).

6. **Tag the merge commit and push the tag:**
   ```bash
   git tag release-<version>
   git push origin release-<version>
   ```
   Tag naming is `release-<version>` (e.g. `release-18.0.0`, `release-17.0.0`, `release-19.0.0`)
   — matches the existing tag convention in this repo.

7. **Create the GitHub Release:**
   ```bash
   gh release create release-<version> --target <branch> --generate-notes   # plus --latest=false off main, see below
   ```
   GitHub marks a new release as Latest by default. Latest belongs to the newest major, v19 from
   `release-19.0.0` on (Rick, 10-12-2026). So a v19 release (`--target main`) takes the default, and a
   release on an older line (`--target support/18.x` for v18, `--target support/17.x` for v17) adds
   `--latest=false`, or it would take Latest from v19:
   ```bash
   gh release create release-19.0.1 --target main --generate-notes
   gh release create release-18.1.2 --target support/18.x --latest=false --generate-notes
   gh release create release-17.1.1 --target support/17.x --latest=false --generate-notes
   ```
   Always pass `--generate-notes` (GitHub's auto-generated summary of merged PRs since the previous
   release). For a major's first stable release (as for `19.0.0`), also pass `--notes-file` with a short
   intro and a `## Breaking changes` section copied from "Breaking changes for consumers" in that
   major's upgrade file (`docs/upgrades/v<major>.md`; v19's is archived at
   `docs/archive/upgrades/v19.md`); gh puts the `--notes-file` text above the generated notes:
   ```bash
   gh release create release-19.0.0 --target main --generate-notes --notes-file notes.md
   ```
   Patch and minor releases on v19, v18 and v17 stay generated-only. Never add `--prerelease` to a stable release. The pipeline has no
   `github_release_connection` set, so it creates no GitHub Release itself: this step is manual.

8. **Push the merge commit:**
   ```bash
   git push origin main               # or support/18.x, support/17.x
   ```

9. **Bump `version.json` on the target branch** for the next cycle:
   - **Stable release:** patch-bump (e.g. `19.0.0` → `19.0.1`, `18.1.1` → `18.1.2`) so the next cycle's
     builds carry a version above the just-shipped one.
   - **`19.0.0`:** the Automate floors (`[19.0.0, 19.999.999)`), the Engage floor and `version.json` were
     already on `main` when the release branch was cut, see `/release-management`. (v19 had one
     pre-release, `19.0.0-rc1`, first, tagged with its full version, `release-19.0.0-rc1`.)
   - **What builds pack.** `main` is in `publicReleaseRefSpec`, so a `main` build packs the bare
     `version.json` version (`19.0.0`), the same as a `release/*` build. Nothing is published from `main`
     itself: `azure-pipelines.yml` skips both publish stages off `release/*` and `hotfix/*`. `support/*`
     isn't in `publicReleaseRefSpec`, so its builds pack a `-preview` pre-release of the `version.json`
     version (`18.1.1--preview.<height>.g<sha>`; format from Umbraco.GitVersioning.Extensions; read
     `PackageVersion`, not NBGV's `NuGetPackageVersion`). That sorts below the release of the same
     version. Don't rely on the suffix bump to order nightlies.

   Commit as:
   ```bash
   git commit -am "chore(release): Bump <branch> to <new-version> after <release-branch-name> release"
   git push origin main                # or support/18.x, support/17.x
   ```

10. **Delete the release branch, local and remote:**
    ```bash
    git branch -d release/<name>
    git push origin --delete release/<name>
    ```

11. **Report summary:**
    ```
    ✓ Merged release/2026.07.3 into main
    ✓ Tagged release-19.0.0 and pushed
    ✓ Created GitHub Release release-19.0.0 (auto-generated notes)
    ✓ Bumped main to 19.0.1 for the next cycle
    ✓ Deleted release/2026.07.3 (local + remote)
    ```

## Notes

- Always run from repository root.
- This is a light version of the core Umbraco.Automate `post-release-cleanup` skill — no changelog
  files, no release manifest, no multi-product tag scanning (single product, one `version.json`).
- Do not tag or create a release for a branch whose package was not actually published.
- If no `release/*` branch matches, or the merge conflicts, stop and report — do not force-resolve
  conflicts silently.
