# Private packages

The [central pins](../templates/microservice/Directory.Packages.props) target Common.Core, Web, Data, Security and Observability at **0.1.0-preview.2**. This is a prerelease matching the inspected Common tag, not a verified stable publication. No published assembly is certified until an authenticated cold run succeeds. Common.Testing is not required by these tests.

## Generate the five locks with GitHub Actions (no PAT)

Use [Bootstrap NuGet locks](../.github/workflows/bootstrap-locks.yml) only for initial creation or an intentional dependency change. This manual job uses the run's built-in `GITHUB_TOKEN`. It cannot commit, push, tag, publish or deploy.

1. A package administrator must open **Package settings → Manage Actions access → Add repository** for each package below. Grant **TechSivaram/ChowkBeram.ServiceTemplate** the **Read** role. Repeat for each independent generated repository that needs to restore them. Repository source access alone is not package access.
   - ChowkBeram.Common.Core
   - ChowkBeram.Common.Data
   - ChowkBeram.Common.Observability
   - ChowkBeram.Common.Security
   - ChowkBeram.Common.Web
2. Ensure Actions is enabled and policy allows `contents: read` and `packages: read`. The workflow must exist on the default branch for manual dispatch. Land it through the repository's approved process first. If required checks already reject missing locks, a maintainer must resolve that initial merge constraint; do not enable automatic bootstrap in CI.
3. With repository write access, go to **Actions → Bootstrap NuGet locks → Run workflow**. Select the trusted branch containing the intended project files and central pins (normally **main**), then click **Run workflow**. Note the run's commit SHA. No input, custom secret or local NuGet login is needed.
4. After both clean restores, origin checks and lock comparison succeed, open the run summary and download **Artifacts → nuget-lock-files**. Save the ZIP in Downloads. Use the same commit locally. In PowerShell, from the repository root with a clean worktree, enter the run SHA when prompted:

```powershell
git fetch origin
$sha = Read-Host "Bootstrap run commit SHA"
git switch -c review/nuget-locks $sha
$review = Join-Path $env:TEMP ("nuget-locks-" + [guid]::NewGuid())
Expand-Archive -LiteralPath "$HOME/Downloads/nuget-lock-files.zip" -DestinationPath $review
$projects = @('src/ChowkBeram.Template.API', 'src/ChowkBeram.Template.Service',
    'src/ChowkBeram.Template.Persistence', 'tests/ChowkBeram.Template.UnitTests',
    'tests/ChowkBeram.Template.IntegrationTests')
$locks = $projects | ForEach-Object { "templates/microservice/$_/packages.lock.json" }
foreach ($lock in $locks) {
    $file = Join-Path $review $lock
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing: $lock" }
    $graph = (Get-Content -LiteralPath $file -Raw | ConvertFrom-Json).dependencies.'net10.0'
    if (!$graph -or @($graph.PSObject.Properties).Count -eq 0) { throw "Empty: $lock" }
}
foreach ($lock in $locks) { Copy-Item -LiteralPath (Join-Path $review $lock) -Destination $lock }
git add -- $locks
git diff --cached --stat
git diff --cached -- $locks
```

5. Check that only these five files are staged. Review direct and transitive versions, project references and package content hashes against the intended dependency changes and the run's origin output. Do not accept unexplained changes. After review:

```powershell
git commit -m "Add reviewed NuGet locks for all five template projects"
git push -u origin review/nuget-locks
```

6. Open a pull request to main. **CI → verify** runs automatically on push and PR; alternatively choose **Actions → CI → Run workflow** on that branch. Require success before merging. Confirm main CI passes after merge. Re-running an old failed tag uses its old commit, not the new locks. A future release must point to a reviewed commit containing them.

**Failure handling:** HTTP 401/403 or a package-not-found error (including NU1101/NU1102) stops the workflow before upload. Check the run's effective token permissions, all five repository grants above, the exact source key `github` and owner `TechSivaram`. GitHub can hide inaccessible packages behind a 404. Confirm the pinned version actually exists for every package. Correct access or publication issues and dispatch again; do not change pins merely to work around access errors.

## Optional local private restore

Only if restoring locally, use a classic PAT with read:packages and a user with read access to each package; authorize organization SSO where applicable. Inject a full credential through a process-scoped secret manager, never a committed file:

```powershell
$env:NuGetPackageSourceCredentials_github = "Username=$env:GITHUB_USER;Password=$env:PACKAGES_READ_PAT"
```
```sh
export NuGetPackageSourceCredentials_github="Username=$GITHUB_USER;Password=$PACKAGES_READ_PAT"
```

The variable suffix matches the exact source key github. The service config clears inherited package feeds and maps ChowkBeram.* to GitHub and other packages to nuget.org. For remote template installation configure a user-level source named github pointing at https://nuget.pkg.github.com/TechSivaram/index.json. No password belongs in that URL.

GitHub Actions uses the built-in token with the repository grants above. Publishing needs packages: write, separately.

NU1301/401: check source name, PAT scope, expiry and access. A 403 can indicate repository or SSO restrictions; a 404 may hide an inaccessible package. Check the actual version before changing pins. Restore into an empty cache, check .nupkg.metadata with eng/verify-origin.py and inspect dotnet list package --include-transitive. Never use locally packed substitutes. Lock hash changes need review.
