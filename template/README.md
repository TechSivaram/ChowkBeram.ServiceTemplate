# ServiceSeed

.NET 10 API with a replaceable item example. API owns HTTP, authentication and composition. BL owns validation and the item store contract. DL implements the contract using EF Core and PostgreSQL. See [architecture](ARCHITECTURE.md), [deployment](deploy/README.md) and [Codex instructions](AGENTS.md).

## Restore private packages

Install the SDK pinned in global.json. Create a private repository for this service. In each Common package's **Manage Actions access**, grant this repository **Read** access to Core, Security, Web, Data and Observability. Authorize the template repository separately. CI uses the built-in repository token with packages:read. No write access is necessary. See [GitHub Packages for NuGet](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry).

For a developer account with read access, use a classic GitHub token scoped to read:packages. Inject the environment variable `NuGetPackageSourceCredentials_ChowkBeram` through your secret manager, formatted as `Username=YOUR_LOGIN;Password=YOUR_TOKEN`. Alternatively configure user-level NuGet credentials for the exact source name ChowkBeram. Never place tokens in a project file, image, log or committed config.

Generate lock files once from the published packages and commit all four packages.lock.json files. Lock files are specific to the generated project names and downloaded package hashes. Do not commit locks from a substitute feed.

```sh
dotnet restore --force-evaluate -warnaserror
dotnet restore --locked-mode -warnaserror
dotnet build -c Release --no-restore
dotnet test -c Release --no-build --filter 'Database!=Postgres'
```

For a cold verification on Linux with Bash, Docker, jq, Python 3 and OpenSSL, run `bash eng/verify.sh --bootstrap` for the first restore or an intentional version change. Review the resulting locks. Run `bash eng/verify.sh` thereafter. It restores into a temporary empty cache, checks NuGet metadata against the GitHub registry, builds, checks formatting, audits transitive packages, applies the SQL to disposable PostgreSQL 18, runs the full suite with coverage and builds the container. CI requires committed locks. Restricted fork workflows without private package access cannot run this verification.

## Configure and run

Supply settings before startup. No database credentials or real identity provider settings are shipped.

| Variable | Purpose |
| --- | --- |
| ConnectionStrings__DefaultConnection | Required Npgsql connection string for this service's database. Use a restricted runtime role and verified TLS in production. |
| Security__Jwt__Authority | Required exact HTTPS issuer with discovery and JWKS. |
| Security__Jwt__Audience | Required unique API audience distinct from the client ID. |
| Security__Jwt__ScopeClaim | Optional provider scope claim, default scope. |
| Security__Jwt__AccessTokenClaim and Security__Jwt__AccessTokenValue | Only for providers using a documented access-only discriminator instead of at+jwt. Set both or neither. |
| OTEL_SERVICE_NAME | Optional telemetry resource name, default ServiceSeed. |
| Observability__Otlp__Enabled and Observability__Otlp__Endpoint | Optional log, metric and trace export to a trusted OTLP collector. Off by default. |
| ASPNETCORE_HTTP_PORTS | HTTP port behind TLS termination, 8080 in the image. |
| ConnectionStrings__TestPostgres | Tests only. Use a disposable database with the same schema. |

Provision a separate PostgreSQL database for each environment. Before the first deployment, apply `psql -v ON_ERROR_STOP=1 -f db/001_items.sql` as the migration role using PostgreSQL environment settings for the intended database. Apply each numbered file once, in order, recording the applied version in your release system. Grant the runtime role schema usage and SELECT/INSERT on items. Never run integration tests against production.

```sh
dotnet run --project src/ServiceSeed.Api --no-launch-profile
```

Use /health/live for liveness and /health/ready to verify schema access. Only these two health endpoints are anonymous. POST /items takes JSON `{"name":"Sample"}` and requires items.write. GET /items/{id} requires items.read. Obtain access tokens from the external OIDC provider. The integration suite uses the real bearer challenge and a test-assembly-only identity handler for granted scopes. No test handler is shipped in the API.

Replace the item example, SQL and scopes together. Production callers never provide their identity through test headers. Telemetry goes to stdout and optionally OTLP. Do not log credentials or business payloads. Changes to the common libraries belong in their own repository.
