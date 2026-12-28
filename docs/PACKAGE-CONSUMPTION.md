# Private packages

The [central pins](../templates/microservice/Directory.Packages.props) target Common.Core, Web, Data, Security and Observability at **0.1.0-preview.2**. This is a prerelease matching the inspected Common tag, not a verified stable publication. No published assembly is certified until an authenticated cold run succeeds. Common.Testing is not required by these tests.

Use a classic PAT with read:packages and a user with read access to each package; authorize organization SSO where applicable. Inject a full credential through a process-scoped secret manager, never a committed file:

```powershell
$env:NuGetPackageSourceCredentials_github = "Username=$env:GITHUB_USER;Password=$env:PACKAGES_READ_PAT"
```
```sh
export NuGetPackageSourceCredentials_github="Username=$GITHUB_USER;Password=$PACKAGES_READ_PAT"
```

The variable suffix matches the exact source key github. The service config clears inherited package feeds and maps ChowkBeram.* to GitHub and other packages to nuget.org. For remote template installation configure a user-level source named github pointing at https://nuget.pkg.github.com/TechSivaram/index.json. No password belongs in that URL.

Grant this repository **and each generated repository** Read under Manage Actions access on each Common package. Use contents: read and packages: read with GITHUB_TOKEN. Only if sharing cannot be enabled, use a narrowly scoped read-only classic PAT and its owner login in protected CI secrets on trusted revisions, never on forks. Publishing needs packages: write, separately.

NU1301/401: check source name, PAT scope, expiry and access. A 403 can indicate repository or SSO restrictions; a 404 may hide an inaccessible package. Check the actual version before changing pins. Restore into an empty cache, check .nupkg.metadata with eng/verify-origin.py and inspect dotnet list package --include-transitive. Never use locally packed substitutes. Lock hash changes need review.
