# ChowkBeram.Template

Stateless .NET 10 controller API. See [architecture](ARCHITECTURE.md), [Oracle deployment](deploy/README.md) and [maintenance](AGENTS.md).

## Windows development (PowerShell)

Use SDK 10.0.404 or later in the 10.0.4xx band. Grant this repository Read in Manage Actions access on each of the five ChowkBeram.Common packages. CI uses GITHUB_TOKEN with packages: read. Locally inject a classic PAT with read:packages through a secret manager using the exact github source name:

```powershell
$env:NuGetPackageSourceCredentials_github = "Username=$env:GITHUB_USER;Password=$env:PACKAGES_READ_PAT"
```
From the generated directory, basic .NET work needs no Bash, Python or jq. For a verified release use the supplied locks. For the first authorized dependency bootstrap only, run `dotnet restore --use-lock-file --force-evaluate --no-http-cache` in a disposable copy and review successful locks before adopting them. Do not accept partial files after a failed restore.

```powershell
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test tests/ChowkBeram.Template.UnitTests -c Release --no-build
# Requires Docker Desktop with Linux containers:
dotnet test tests/ChowkBeram.Template.IntegrationTests -c Release --no-build
```

## Full Linux verification

Use Bash, Git, Python 3, jq, OpenSSL, Docker and BuildKit. Export NuGetPackageSourceCredentials_github from your secret manager. Run `bash eng/check-source.sh` and `bash eng/verify.sh`. Use `--bootstrap` only locally for initial locks or deliberate changes. CI never regenerates locks. Cold restore checks origins and hashes, followed by architecture checks, tests, audit, SQL generation and an isolated PostgreSQL, OIDC and non-root image smoke test.

## Local development

Copy .env.example to ignored .env. Set a random alphanumeric development database password and the provider settings below. Run `docker compose up -d db`, export ConnectionStrings__DefaultConnection pointing to that development instance, apply EF migrations as below, then run `docker compose up --build api` or `dotnet run --project src/ChowkBeram.Template.API`. The API does not load .env itself. Never migrate at API startup.

| Environment | Contract |
|---|---|
| ConnectionStrings__DefaultConnection | Required Npgsql service database connection; Compose supplies this locally. |
| Security__Jwt__Authority | Exact HTTPS issuer with OIDC discovery and JWKS. |
| Security__Jwt__Audience | Required API-specific audience distinct from the interactive client. |
| Security__Jwt__RoleClaim / Security__Jwt__ScopeClaim | Match provider role and scope claims. Configure Roles or Scopes in Security:Policies. |
| Security__Jwt__AccessTokenClaim and Security__Jwt__AccessTokenValue | Only for a provider with a documented access-only discriminator instead of at+jwt. |
| OTEL_SERVICE_NAME / OTEL_RESOURCE_ATTRIBUTES | Default ChowkBeram.Template and assembly service.version. Include service.version when overriding attributes. |
| Observability__Otlp__Enabled / Observability__Otlp__Endpoint | Off by default. Use a trusted collector. |
| Proxy__Address / PathBase | Exact trusted proxy address and optional external prefix /cb-template. |

Register the API and scopes with the external provider. Send an access token with sub, valid lifetime and signature as a Bearer header, never in a URL. Use external OAuth client credentials for service callers. No CORS is enabled by default. Only GET /health/live and /health/ready are public in production. Readiness returns 503 for database connectivity failure. Development exposes /openapi/v1.json. GET /api/v1/status requires authentication. POST /api/v1/items with {"name":"Example"} requires items.write; follow Location with items.read. A 401 means invalid credentials; 403 indicates inadequate permissions. Check the exact issuer, audience, token type and clock. Do not log tokens.

To remove the example, replace the item controller, Service contract, Persistence mapping, policies and item-specific tests together. Remove the corresponding DbSet and model registration. Keep historical migrations. Add a new EF migration to drop the table when safe. Readiness checks connectivity independently. If needed register a separate scoped schema health check with the ready tag. Replace the optional items smoke operation with the service’s own authenticated write/read.

## Migration procedure

Use the Persistence project as both target and startup project. Its internal factory reads ConnectionStrings__DefaultConnection without starting the web host or requiring OIDC. Use a separate migration role. From the generated root:

```powershell
dotnet tool restore
$p = 'src/ChowkBeram.Template.Persistence'
dotnet ef database update -p $p -s $p
# After changing the model:
dotnet ef migrations add DescribeChange -p $p -s $p
```

EF migrations and their snapshot are authoritative. Use database update only for development. On Linux after a Release build, run `bash eng/release-sql.sh`. Review artifacts/release.sql, generated from EF with idempotent guards. CI exercises this file on PostgreSQL before CD transfers it unchanged. The deployer uses separate migration credentials and one transaction; the API never migrates. The immutable 001 and 002 files exist only for historical compatibility. A legacy database with only 001 and no checksum ledger (old local Compose) needs its schema verified and the frozen 002 applied once before EF updates. Never baseline a mismatched database. Image rollback does not reverse schema changes. See [deployment](deploy/README.md).
