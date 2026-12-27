# Architecture and requirements

Each service owns one HTTP API, its business rules and its PostgreSQL schema. Build once and promote an immutable image. Stateless replicas share only the service database. No dependency on a Common checkout, marketplace logic, identity server or shared service database.

| Project | Owns | References |
| --- | --- | --- |
| API | Minimal API routes, HTTP mapping, DI, authorization policies, health, logging | BL, DL, Common.Web, Common.Security, Common.Observability |
| BL | Item validation, use cases, persistence contract | Common.Core |
| DL | EF Core mapping, PostgreSQL persistence and database probe | BL, Common.Data, EF Core |
| Tests | Isolated use cases and HTTP tests with PostgreSQL | BL, API |

API handlers call BL. Only the composition root selects the DL implementation. The single item store interface is the test seam. EF Core already manages tracking and transactions. No generic repository, base controller, mediator or service locator.

## Service contract

POST /items accepts a name, trims it, validates 1-120 characters and returns 201 with a location. GET /items/{id} returns 200 or 404. These are shared service records, not private user data. Replace this example before shipping a real domain. Scope checks are separate for reads and writes. Missing credentials return 401, insufficient scope returns 403. Anonymous health checks expose status only. Readiness requires the schema, liveness does not.

External OIDC discovery and access-token validation belong to Common.Security. Assign a different API audience to each service. Keep private keys, passwords, issuance and refresh flows out of service code. The provider owns identities. If user ownership is added, key it by issuer and subject together.

## Operational requirements

- .NET 10 SDK from global.json, PostgreSQL 18, a private GitHub repository, and read access to the pinned Common packages including transitive dependencies.
- Configuration comes from environment variables or injected secrets. Fail startup on missing mandatory settings. Apply versioned SQL in an explicit release step using a separate database role. API startup never changes schema.
- One web process per container. JSON logs to stdout, distributed trace correlation, optional OTLP, graceful shutdown and no persistent local files. Use the same image for staging and production.
- Run locked restore, audit, Release compilation, unit and PostgreSQL HTTP tests, package origin checks and image build before release. Deploy behind TLS with private database connectivity. Never put restore credentials in an image.
- The deployment targets Oracle Compute with OCIR. The infrastructure owner provides the VM, connectivity, registry, database, TLS, secrets and approved deployment runner. No cloud resources are provisioned by this repository.
