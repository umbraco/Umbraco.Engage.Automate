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

- `main` = the **v18** line. Decided (Rick, 10-12-2026): after the `19.0.0` release, cut `support/18.x` from
  `main`, then merge `v19/dev` into `main`, so `main` becomes the v19 line and v18 moves to `support/18.x`.
  These are release steps and haven't happened yet. Until they do, v19 releases are cut from `v19/dev`.
- `v19/dev` = the **v19** line. Long-lived. Pushes to it build but don't publish. Each release is cut
  from it as a `release/*` branch (v19 had one pre-release, `19.0.0-rc1`, first, see "v19" below).
- `support/17.x` = the **v17** line

Releases are cut as `release/YYYY.MM.N` branches. `N` is a single counter shared across **all** lines
in a given month (e.g. `release/2026.07.1` for v18, `release/2026.07.2` for v17 in the same month) —
not a separate counter per line.

## Workflow

1. **Ask which line to release** using AskUserQuestion:
   - v18 (from `main`)
   - v17 (from `support/17.x`)
   - v19 (from `v19/dev`) — see "v19" below

2. **Fetch latest state:**
   ```bash
   git fetch origin --tags
   ```

3. **Determine the next release number for the current month.** Release branches are deleted after
   merge-back (see `/post-release-cleanup`), so scan merge commit messages on all lines for this month's
   releases, and also list any `release/*` branch not merged back yet (a release waiting for its
   NuGet.org approval or its cleanup):
   ```bash
   git log origin/main origin/support/17.x origin/v19/dev --merges --oneline \
     --grep="Merge release/$(date +%Y.%m)\." -E
   git branch -r --list "origin/release/$(date +%Y.%m).*"
   ```
   Find the highest `N` used this month across all lines and use `N+1`. If none this month, `N=1`.

4. **Confirm the branch name** with the user (default: computed name, e.g. `release/2026.07.3`).

5. **Create and check out the release branch** from the correct base:
   ```bash
   git checkout -b release/<name> origin/main            # v18
   git checkout -b release/<name> origin/support/17.x    # v17
   git checkout -b release/<name> origin/v19/dev         # v19
   ```

6. **Bump `Directory.Packages.props`:** every `PackageVersion` for `Umbraco.Automate`, `.Core`, or
   `.Testing` → range `[X.0.0, X.999.999)` where `X` is the target line's major version (18 or 17;
   for v19 see "v19").
   NuGet resolves a range to its floor, so this is what pulls the stable `X.0.0` package rather than a
   prerelease. Floating `X.0.0-*` does NOT work here — it resolves to the highest *prerelease*, never
   the stable release. Leave product-dependency ranges (e.g. `Umbraco.Commerce.Cms.Startup`) untouched
   — those are managed separately.

7. **Bump `version.json` `"version"`** → stable `X.0.0` (drop any pre-release suffix).

8. **Show the diff and commit:**
   ```bash
   git add Directory.Packages.props version.json
   git commit -m "build(deps): Release v<X> against Umbraco.Automate <X>.0.0"
   ```

9. **Report next steps:**
   ```
   ✓ Created release branch: release/2026.07.3
   ✓ Bumped Directory.Packages.props + version.json to 18.0.0

   Next steps:
   - Push: git push -u origin release/2026.07.3
   - CI (azure-pipelines.yml, the shared Umbraco.Build template) runs on push: Build, SBOM and Test,
     then Prerelease pushes the package to MyGet, then Release waits for manual approval and pushes
     it to NuGet.org
   - Approve "Wait for manual approval" in the run's Release stage to push to NuGet.org
   - Once both publish stages are green, run /post-release-cleanup to merge back, tag, and create the GitHub Release
   ```

## v19

`v19/dev` is a stable line like `main` and `support/17.x`: use `X` = 19 in the steps above, with the base
branch `origin/v19/dev`. `19.0.0` is cut this way.

- **`version.json`.** Step 7's "stable `X.0.0`" is only for the first release of the major. After it,
  `/post-release-cleanup` patch-bumps `v19/dev` (`19.0.0` → `19.0.1`), and the next release keeps the
  version already in the file. Never set it back to `19.0.0`: that version is published, so both feeds
  would reject the push. Check the version isn't on MyGet or nuget.org before pushing the branch.

- **Floors.** `Umbraco.Automate`, `.Core` and `.Testing` are `[19.0.0, 19.999.999)`. `Umbraco.Engage.Core`
  is `[19.0.0, 19.999.999)`, left alone and managed by hand as on the other lines.
- **Empty diff.** When `v19/dev` already holds the release's floors and `version.json`, steps 6 and 7
  change nothing (the usual case on v19) and a plain commit fails with "nothing to commit". Commit with
  `git commit --allow-empty -m "<message>"`. Without it the release branch has no commit of its own,
  `/post-release-cleanup`'s merge says "Already up to date", and there is no merge commit to tag or for
  step 3's monthly counter scan.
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
