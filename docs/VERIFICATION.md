# Consumption verification — 2026-12-28

Reviewed snapshot: `017f4c1097f941d53ff692183a28c7909795647b`. Architecture tests committed locally in `9a8b3bc`. **Not release-ready.** No push, publication or deployment was performed.

## Verification evidence

| Check | Result | Evidence and limits |
|---|---|---|
| Common source API and tag inspection | PASS | Read-only inspection of the separate Common checkout at v0.1.0-preview.2: AddChowkBeramPostgres uses AddDbContext and UseNpgsql. AddChowkBeramSecurity sets FallbackPolicy to DefaultPolicy, validates access-token types and supports scope and role requirements. The public Common Actions API reports a successful publish workflow for that tag. This does not verify the private binaries. |
| Authenticated package restore and published API verification | BLOCKED | The clean bootstrap outside the sandbox returned GitHub Packages HTTP 401. No process credential, user/machine PAT variables, configured github NuGet credential or authenticated GitHub CLI was available. Cannot establish package-level access or inspect published binaries. No local Common source references, assemblies or substitute feeds used. |
| Five authentic locks, origin/hash review, locked restore and audit | BLOCKED | Failed bootstrap ran in a disposable copy. Zero locks adopted. All five must be generated and reviewed before release. |
| Normal CI refusal of missing locks | PASS | Running scripts/verify-template.ps1 without bootstrap stopped with “Expected five reviewed locks”; it did not generate files. Both scripts reject bootstrap in CI. |
| Project graph and forbidden-reference injection | PASS | Reference and both generated names from folder and package passed graph-only validation. A temporary explicit API → Persistence edge was rejected by MSBuild. Three production and two test projects. |
| Model architecture tests | PASS | Ran both tests from ModelArchitectureTests.cs against the template context, mappings, entities and migrations in a separate public-package-only harness. A deliberate internal → public mutation of ItemEntity in the scratch copy failed ModelAndPersistenceAreInternal with “Public entity: ChowkBeram.Template.Persistence.Entities.ItemEntity”. Reverted the mutation. |
| Compiler filtering and runtime dependencies in isolated graph | PASS | Real Directory.Build.props and targets, .NET SDK 10.0.404, EF Core 10.0.16, Npgsql provider 10.0.0. API probes for the entity, context, EF DbContext and NpgsqlConnection failed with CS0246/CS0234. Published executable contained Persistence, EF, Relational, provider and Npgsql. It executed a Service insert, no-tracking projection and rollback against PostgreSQL. The harness did not include Common or the web host. |
| Full template Release build, all unit tests, API/service reflection tests, full negative builds and API publish | BLOCKED | Private restore required. The isolated checks are not full application results. |
| EF tooling and release SQL generation | PASS | Generated idempotent SQL using the internal factory and existing migrations in the model harness. A first PostgreSQL run exposed a mid-script UTF-8 BOM; the generator now removes it. EF listed 20261228035829_InitialItems as applied after upgrade. |
| PostgreSQL 18 production migration mechanism | PASS | Temporary local cluster and Docker PostgreSQL 18 ran the generated psql script with -X -1 and ON_ERROR_STOP. Fresh apply and repeat succeeded. Injected division-by-zero rolled back all DDL. A legacy 001 checksum ledger upgraded twice, recorded 002 and retained its original row on the local cluster. Containers used a separate restricted runtime role. |
| Docker prerequisites and disposable issuer | PASS | Docker Desktop Linux 29.10.1 started. Compose config validated without interpolation. Docker PostgreSQL and Node HTTPS issuer components exercised separately with Windows path adaptations. Discovery, TLS, JWKS and signature verification succeeded. |
| PostgreSQL Testcontainers integration suite, web fallback, roles, scopes, invalid tokens, readiness, actual API Docker build and runtime | BLOCKED | Image restore and application tests require private packages and locks. Non-root UID, layer secret scan, authenticated HTTP write/read and runtime health have not passed against this application. |
| Local pack and installation | PASS | Release pack of the template project using --no-restore, folder install and local 0.1.0-preview.1 nupkg install in separate CLI homes. Scaffolding only, not a release package. |
| Catalog and Seller generation | PASS | Both installation methods generated Catalog (catalog, 5101) and Seller (seller-api, 5167). Verified five projects, both architecture test files, workflows and smoke scripts, graph, source scan and no old template identity. |
| Packaged locks, generated locked builds and generated integration tests | BLOCKED | No authenticated locks. Verification compares the five packed entries byte-for-byte, counts generated locks and runs locked restore in each generated solution. |
| GitHub Packages template install | BLOCKED | GitHub-only install of ChowkBeram.ServiceTemplate@0.1.0-preview.1 returned CLI exit 103; unauthenticated “not found” does not establish whether it is published. |
| Pinned actions | PASS | git ls-remote matched all four upstream tags to the workflow SHAs: checkout v7.0.1 (3d3c42e5), setup-dotnet v6.1.0 (0f4a354d), upload-artifact v7.0.2 (cf430e03), download-artifact v8.0.2 (9000827c). |
| Reviewed snapshot GitHub CI | FAIL | [Run 52222571441](https://github.com/TechSivaram/ChowkBeram.ServiceTemplate/actions/runs/52222571441) passed checkout/setup and failed bash scripts/verify-template.sh. Public annotation reports exit 1, not the underlying cause. |
| Updated hosted CI and independent repository GITHUB_TOKEN proof | BLOCKED | No authenticated workflow dispatch or package administration access. Local changes are not on the remote. Local generation cannot prove cross-repository token access. |
| Bash syntax, issuer syntax and source scan | PASS | bash -n, node --check, check-source.sh and git diff --check. |
| Publish, production deployment and rollback | NOT RUN | Not authorized. |

## What changed

- [ArchitectureTests.cs](../templates/microservice/tests/ChowkBeram.Template.UnitTests/ArchitectureTests.cs), [ModelArchitectureTests.cs](../templates/microservice/tests/ChowkBeram.Template.UnitTests/ModelArchitectureTests.cs), unit project graph inputs and [negative probes](../templates/microservice/eng/architecture.sh). No additional production or test projects in the template.
- [API integration tests](../templates/microservice/tests/ChowkBeram.Template.IntegrationTests/ApiTests.cs) and a test-only controller exercising a forgotten policy and a role policy. No production authentication handler changes.
- Persistence registration now uses connectivity readiness. Explicitly pinned EF Relational 10.0.16 to match EF and Design after reproducing MSB3277 with 10.0.0 vs 10.0.16. The aligned harness built without that conflict. Common.Core, Common.Data, Common.Security, Common.Observability and Common.Web retain the ChowkBeram prefix and exact 0.1.0-preview.2 request.
- [Release generator](../templates/microservice/eng/release-sql.sh), [Docker smoke checks](../templates/microservice/eng/runtime.sh), disposable issuer, Compose, Oracle runner, CD workflow and runbooks. Existing migrations and historical SQL unchanged.
- [Verification entry point](../scripts/verify-template.sh), service verification, origin checker, Windows development and deployment guidance. See [service README](../templates/microservice/README.md).

## Remaining release steps

1. Follow [package access](PACKAGE-CONSUMPTION.md). Give ServiceTemplate and each generated repository Read in Manage Actions access for all five packages.
2. Manually dispatch **Bootstrap NuGet locks** using the built-in token. Download and review the five locks, origins and hashes; commit valid files and run normal CI. Hosted bootstrap and artifact verification are **NOT RUN** until dispatched.
3. Require the verify job on protected main. Protect release tags and template-release, image-release and production environments with reviewers and branch restrictions. Keep SSH secrets only in production. After authorized source publication, run CI in the template and independently in a generated repository. Verify remote template installation only after confirming a published version.
4. Configure the external OIDC audience, scopes, PostgreSQL runtime and migration roles, and the trusted proxy as described in the [Oracle runbook](../templates/microservice/deploy/README.md). Review the SQL artifact before deployment approval.
