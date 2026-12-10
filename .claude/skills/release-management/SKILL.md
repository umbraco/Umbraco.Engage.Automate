---
name: release-management
description: Creates a release branch for this Umbraco.Automate satellite - bumps the Directory.Packages.props Automate package ranges and version.json to a stable version for the chosen Umbraco CMS major line. Use when preparing a new release.
allowed-tools: Bash, Read, Edit, AskUserQuestion
---

# Release Manager (satellite)

Prepares a release branch for this repo. This is a **light** version of the core Umbraco.Automate
`release-management` skill — this repo has a single product, no changelog, and no release manifest,
so there is no version-bump analysis, cascade, or manifest generation to do.

## Branch model

- `main` = the **v19** line. Pushes to it build but don't publish. Each release is cut from it as a
  `release/*` branch (v19 had one pre-release, `19.0.0-rc1`, first, see "v19" below).
- `support/18.x` = the **v18** line
- `support/17.x` = the **v17** line

Releases are cut as `release/YYYY.MM.N` branches. `N` is a single counter shared across **all** lines
in a given month (e.g. `release/2026.07.1` for v18, `release/2026.07.2` for v17 in the same month) —
not a separate counter per line.

## Workflow

1. **Ask which line to release** using AskUserQuestion:
   - v19 (from `main`) — see "v19" below
   - v18 (from `support/18.x`)
   - v17 (from `support/17.x`)

2. **Fetch latest state:**
   ```bash
   git fetch origin --tags
   ```

3. **Determine the next release number for the current month.** Release branches are deleted after
   merge-back (see `/post-release-cleanup`), so scan merge commit messages on all lines for this month's
   releases, and also list any `release/*` branch not merged back yet (a release waiting for its
   NuGet.org approval or its cleanup):
   ```bash
   git log origin/main origin/support/18.x origin/support/17.x --merges --oneline \
     --grep="Merge release/$(date +%Y.%m)\." -E
   git branch -r --list "origin/release/$(date +%Y.%m).*"
   ```
   Find the highest `N` used this month across all lines and use `N+1`. If none this month, `N=1`.

4. **Confirm the branch name** with the user (default: computed name, e.g. `release/2026.07.3`).

5. **Create and check out the release branch** from the correct base:
   ```bash
   git checkout -b release/<name> origin/main            # v19
   git checkout -b release/<name> origin/support/18.x    # v18
   git checkout -b release/<name> origin/support/17.x    # v17
   ```

6. **Bump `Directory.Packages.props`:** every `PackageVersion` for `Umbraco.Automate`, `.Core`, or
   `.Testing` → range `[X.0.0, X.999.999)` where `X` is the target line's major version (19, 18 or 17;
   for v19 see "v19").
   NuGet resolves a range to its floor, so this is what pulls the stable `X.0.0` package rather than a
   prerelease. Floating `X.0.0-*` does NOT work here — it resolves to the highest *prerelease*, never
   the stable release. Leave product-dependency ranges (e.g. `Umbraco.Commerce.Cms.Startup`) untouched
   — those are managed separately.

7. **`version.json` `"version"`.** Only the **first release of a major** sets stable `X.0.0` (drop any
   pre-release suffix). Every later release keeps the version already in the file:
   `/post-release-cleanup` patch-bumps it after each release (`18.1.1` → `18.1.2`). Never set it back to
   `X.0.0` on a major that has shipped: that version is published, so both feeds would reject the push.
   Check the version isn't on MyGet or nuget.org before pushing the branch.

8. **Show the diff and commit.** Steps 6 and 7 usually change nothing (the line already holds its
   floors and next version), and a plain commit then fails with "nothing to commit". Commit with
   `--allow-empty` every time:
   ```bash
   git add Directory.Packages.props version.json
   git commit --allow-empty -m "build(deps): Release v<X> against Umbraco.Automate <X>.0.0"
   ```
   Without a commit of its own the release branch has nothing for `/post-release-cleanup`'s merge:
   it says "Already up to date", and there is no merge commit to tag or for step 3's monthly counter scan.

9. **Report next steps:**
   ```
   ✓ Created release branch: release/2026.07.3
   ✓ Bumped Directory.Packages.props + version.json to 19.0.0

   Next steps:
   - Push: git push -u origin release/2026.07.3
   - CI (azure-pipelines.yml, the shared Umbraco.Build template) runs on push: Build, SBOM and Test,
     then Prerelease pushes the package to MyGet, then Release waits for manual approval and pushes
     it to NuGet.org
   - Approve "Wait for manual approval" in the run's Release stage to push to NuGet.org
   - Once both publish stages are green, run /post-release-cleanup to merge back, tag, and create the GitHub Release
   ```

## v19

`main` is the v19 line and a stable line like `support/18.x` and `support/17.x`: use `X` = 19 in the
steps above, with the base branch `origin/main`. `19.0.0` is cut this way.

- **Guard.** Before step 5, stop if `git show origin/main:version.json` isn't a `19.x` version. `main`
  was the v18 line until the v19 branch merged into it, so a cut started earlier would release v18 as v19.
- **Floors.** `Umbraco.Automate`, `.Core` and `.Testing` are `[19.0.0, 19.999.999)`. `Umbraco.Engage.Core`
  is `[19.0.0, 19.999.999)`, left alone and managed by hand as on the other lines.
- **`nuget.config`** lists nuget.org only, so the release restores from nuget.org. If a needed package
  isn't there, stop and ask: don't add a feed to the shipped repo without a decision.
- **Pre-releases for a future major** can follow the earlier pre-release path in this file's git history,
  at commit `1600de7` (the last version of it, with the base-branch guard, the `--allow-empty` rule and
  the NU5104 product-floor rule).

## Notes

- Always run from repository root.
- Do not add changelog generation, release manifests, or dependency cascade logic — none of that
  exists in this repo, and adding it is out of scope for this skill.
- If `Directory.Packages.props` has no matching `Umbraco.Automate*` entries for some reason, stop and
  ask the user rather than guessing.
