# Service template refactor verification

## Structure and change inventory

The generated solution has three production projects and two test projects. The repository packaging project remains outside that solution. The former business project became Service; the former data project became Persistence. API → Service → Persistence → PostgreSQL. Both test projects reference all three explicitly. Removed the item-store interface, context CRUD wrapper, fake store and API-owned database registration. No repository or additional unit of work replaces them.

Changed or added paths relative to the repository:

- AGENTS.md, docs/{ARCHITECTURE,VERIFICATION}.md, scripts/verify-template.sh
- templates/microservice/ (all remaining paths below):
  - AGENTS.md, ARCHITECTURE.md, README.md, ChowkBeram.Template.slnx, Directory.Build.props, Directory.Build.targets, compose.yaml
  - .github/workflows/cd.yml, deploy/README.md, eng/{architecture,verify}.sh
  - src/ChowkBeram.Template.API/: project file, Program.cs, Contracts/ItemResponse.cs, Controllers/{Items,Status}Controller.cs
  - src/ChowkBeram.Template.Service/: project file, DependencyInjection.cs, DTOs/ItemDto.cs, Interfaces/IItemService.cs, Services/ItemService.cs (replaces Items.cs)
  - src/ChowkBeram.Template.Persistence/: project file, DependencyInjection.cs, Contexts/ServiceDbContext.cs, Configurations/ItemConfiguration.cs, Entities/ItemEntity.cs, Factories/DesignTimeFactory.cs, Migrations/20261228035829_InitialItems{,.Designer}.cs, Migrations/ServiceDbContextModelSnapshot.cs, Migrations/db/{001_items,002_ef_baseline}.sql (001 moved unchanged)
  - tests/ChowkBeram.Template.UnitTests/: project file, ItemServiceTests.cs, ArchitectureTests.cs
  - tests/ChowkBeram.Template.IntegrationTests/: project file, ApiTests.cs

The existing sourceName substitution, API-only Docker entrypoint, whole-source Docker restore, CI verify entrypoint and package content glob already cover the new names. The CD archive now reads the SQL from Persistence. No changes to Common or its central pins: ChowkBeram.Common.Core, ChowkBeram.Common.Data, ChowkBeram.Common.Web, ChowkBeram.Common.Security and ChowkBeram.Common.Observability each request 0.1.0-preview.2. These are requested versions, not authenticated publication evidence.

## Evidence

| Check | Result | Scope |
|---|---|---|
| Source scan, Bash syntax, Compose config, deployment archive | PASS | Both migration scripts, Compose and deploy script included. No live deployment. |
| MSBuild references and transitivity | PASS | All five project targets and deliberate forbidden API reference tested in reference and generated layouts. |
| Internal context and entity | PASS | Isolated model assembly built; Roslyn probe named as API received CS0122 for both types even with a direct assembly reference. Generated friends exclude API. |
| Service DTO surface | PASS | Source inspection: create accepts CreateItemDto and returns a Common result of ItemDto; lookup returns nullable ItemDto. Implementation internal. |
| EF migration generation | PASS | SDK 10.0.404, dotnet-ef/EF 10.0.16 and Npgsql EF provider 10.0.0 in a separate NuGet.org-only model project. Internal factory scaffolded InitialItems, emitted SQL and reported no pending changes. Not a build against Common.Data. |
| Template packaging and isolated installation | PASS | Local preview only, no empty locks included. CLI feed update check unavailable. |
| Independent generation | PASS | Catalog default /catalog/ port 5101; Seller custom /seller-api/ port 5167. Five projects each, substituted friends and no template identity residue. |
| Private restore, published API inspection, origins and audit | BLOCKED | Repository bootstrap reached GitHub Packages but returned HTTP 401. No authenticated lock set. No filesystem Common packages used. |
| Release builds, resolved NuGet compile/runtime graph, full API negative compilations, publish output | BLOCKED | Requires successful restore for the reference and generated solutions. |
| Unit and reflection architecture tests | BLOCKED | No test binaries built. |
| PostgreSQL migration execution, transactions, API, DI, JWT, OpenAPI and health tests | BLOCKED | Restore and Docker Desktop Linux engine unavailable. |
| Docker build and runtime | BLOCKED | Missing engine pipe and private package access. |
| Hosted cross-repository token proof | NOT RUN | Workflows request package access; no remote run. |
| Production deployment, rollback, publication | NOT RUN | Not authorized. |

## Release prerequisites

Grant each repository read access on all five packages as described in [package access](PACKAGE-CONSUMPTION.md). Inject credentials through the secret manager, start the Linux Docker engine and run `bash scripts/verify-template.sh --bootstrap` for this dependency change. Review five locks and rerun without bootstrap. Require the verify job and branch protections described in [service architecture](../templates/microservice/ARCHITECTURE.md). Do not release this preview before the blocked checks pass. See [deployment prerequisites](DEPLOYMENT.md).
