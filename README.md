# ChowkBeram.ServiceTemplate

Generate an independent .NET 10 API. Start with [architecture](docs/ARCHITECTURE.md), [package access](docs/PACKAGE-CONSUMPTION.md) and [deployment](docs/DEPLOYMENT.md). The [reference service](templates/microservice/README.md) doubles as the generated runbook.

## Install and generate

From this checkout, choose **one** install method (use --force for a deliberate reinstall):

```sh
dotnet new install ./templates/microservice
# Alternatively, pack and install locally:
dotnet pack packaging -c Release
dotnet new install ./artifacts/ChowkBeram.ServiceTemplate.0.1.0-preview.1.nupkg
# After an approved release, with the authenticated github source configured:
dotnet new install ChowkBeram.ServiceTemplate@0.1.0-preview.1
```

Create the first service outside this checkout, in a new directory:

```sh
dotnet new chowkberam-service -n ChowkBeram.Catalog --service-slug catalog --host-port 5101 -o ../ChowkBeram.Catalog
cd ../ChowkBeram.Catalog
bash eng/check-source.sh
bash eng/verify.sh
```

Before first release, follow the [manual GitHub Actions lock bootstrap](docs/PACKAGE-CONSUMPTION.md) to generate, review and commit all five locks using GITHUB_TOKEN. No local PAT is required. For ordinary Windows builds see the [PowerShell workflow](templates/microservice/README.md). A release built by the publish workflow includes verified locks. Never accept empty locks from a failed restore. Use a dotted C# identifier for the name. The name-only form `dotnet new chowkberam-service -n ChowkBeram.Seller` defaults to seller and 5101. Assign different ports on a shared host. Slugs start with a lowercase letter, contain only lowercase ASCII letters, digits or internal hyphens, and are at most 63 characters. Ports are 1024–65535. Invalid values become inert markers and fail MSBuild validation; generation itself can still create files.

## Verify and release

Use .NET SDK 10.0.404 or later 10.0.4xx patch, Bash, Python 3, jq, Git, Docker with Linux containers and BuildKit. Run `bash scripts/verify-template.sh` or `./scripts/verify-template.ps1` with Git Bash on Windows (prefer Linux CI). Only request --bootstrap / -Bootstrap for intentional dependency changes. Normal CI rejects missing locks; the dedicated manual workflow does not invoke the general bootstrap script. It tests the reference, packs it, and cold-verifies Catalog and Seller. The package-only command above proves packaging, not private-feed access.

Protect main and version tags. Configure required reviewers on template-release, image-release and production. CI uses read-only packages access; forks do not receive it. Only an approved vMAJOR.MINOR.PATCH tag (optional prerelease suffix) should trigger publication. Generated CI never deploys. Manual CD on main publishes a commit-versioned GHCR image; only the production input plus environment approval enables SSH. See [Oracle setup](templates/microservice/deploy/README.md).
