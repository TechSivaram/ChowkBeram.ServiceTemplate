# ChowkBeram.ServiceTemplate design

## Requirements and layout

Ship a source-installed `dotnet new` template for an independent, private .NET 10 repository. The developer chooses a service name once. Generating files needs no cloud access. Building requires GitHub Packages read access. The template repository has no runtime role and Common remains independently versioned.

```text
.github/workflows/template.yml     Generate a different service name and test it
AGENTS.md                          Instructions for Codex
template/
  .template.config/template.json   dotnet new identity, cb-service and names
  ServiceSeed.slnx                 API, BL, DL and tests
  src/ServiceSeed.Api/             HTTP entry point and composition
  src/ServiceSeed.BL/              Use cases, item contract and validation
  src/ServiceSeed.DL/              EF Core context and PostgreSQL persistence
  tests/ServiceSeed.Tests/         Unit and HTTP/database integration tests
  db/                              Ordered SQL release scripts
  eng/                             Verification and package source checks
  deploy/                          OCI Compute operations and rollback
  .github/workflows/service.yml    Service CI and approved deployment
  Directory.Packages.props         Centrally pinned versions
  NuGet.Config                     Source routing without credentials
  Dockerfile                       Runtime-only, non-root image
```

See the [service architecture](template/ARCHITECTURE.md) for dependency boundaries, the example HTTP contract, Twelve-Factor deployment decisions and operational assumptions.

## Acceptance criteria

1. Generate a renamed service in a new folder. No project reference leaves that folder. No credentials, template caches, test fixtures in the API or Common binaries are embedded.
2. Restore from a new cache. Verify the actual downloaded source for all five Common packages. Reject a local substitute in the live check. Bootstrap locks from the real feed once and commit them in the generated repository.
3. Exercise invalid input, database persistence, anonymous probes, bearer challenges and scoped access. Build and test with warnings as errors. Check formatting, audit all dependencies and build a portable image.
4. Keep image publication and OCI deployment manual and protected. Roll back the previous container on readiness failure. No deployment during verification.

The CI workflow in this repository is the cross-repository integration test. A successful Common publication alone does not prove the template repository has been granted access.
