# ChowkBeram.Template

Stateless .NET 10 controller API. See [architecture](ARCHITECTURE.md), [Oracle deployment](deploy/README.md) and [maintenance](AGENTS.md).

## Build and verify

Use SDK 10.0.404 or later in the 10.0.4xx band. Grant this repository Read in Manage Actions access on each of the five ChowkBeram.Common packages. CI uses GITHUB_TOKEN with packages: read. Locally inject a classic PAT with read:packages through a secret manager using the exact github source name:

```powershell
$env:NuGetPackageSourceCredentials_github = "Username=$env:GITHUB_USER;Password=$env:PACKAGES_READ_PAT"
```
```sh
export NuGetPackageSourceCredentials_github="Username=$GITHUB_USER;Password=$PACKAGES_READ_PAT"
bash eng/check-source.sh
bash eng/verify.sh
```

Use Linux Bash, Python 3, jq, Docker and BuildKit. Only for first-time missing locks or intentional updates, run `bash eng/verify.sh --bootstrap`, review and commit all five locks. Never commit empty locks or use local substitutes. A 401 requires checking package permissions and credential expiry. The script uses empty caches, checks download origins, audits transitive packages, tests real JWT validation against test-only keys and PostgreSQL 18 with Testcontainers, collects coverage and builds the image. For a shorter loop:

```sh
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test tests/ChowkBeram.Template.UnitTests -c Release --no-build
dotnet test tests/ChowkBeram.Template.IntegrationTests -c Release --no-build
docker build --secret id=github,env=NuGetPackageSourceCredentials_github .
```

## Local development

Copy .env.example to ignored .env. Set a random alphanumeric development database password and the provider settings below. Run `docker compose up --build`. PostgreSQL runs src/ChowkBeram.Template.Persistence/Migrations/db/*.sql only on first volume initialization. Apply later scripts separately, in numeric order, to that database. Alternatively start only db and export the settings in your shell before `dotnet run --project src/ChowkBeram.Template.API`. The API does not load .env itself. Use `dotnet tool restore` and `dotnet ef dbcontext info --project src/ChowkBeram.Template.Persistence` for design-time inspection. See the migration procedure below. Never migrate at API startup.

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

Register the API and scopes with the external provider. Send an access token with sub, valid lifetime and signature as a Bearer header, never in a URL. Use external OAuth client credentials for service callers. No CORS is enabled by default. Only GET /health/live and /health/ready are public in production. Readiness returns 503 for database/schema failure. Development exposes /openapi/v1.json. GET /api/v1/status requires authentication. POST /api/v1/items with {"name":"Example"} requires items.write; follow Location with items.read. A 401 means invalid credentials; 403 indicates inadequate permissions. Check the exact issuer, audience, token type and clock. Do not log tokens.

To remove the example, replace the item controller, Service contract, Persistence mapping, policies, tests and schema probe together. Add a new reviewed migration for an existing database; never edit applied SQL.

## Migration procedure

Use the Persistence project as both target and startup project. Its internal factory reads ConnectionStrings__DefaultConnection without starting the web host or requiring OIDC. Use a separate migration role. From the generated root:

```sh
dotnet tool restore
p=src/ChowkBeram.Template.Persistence
dotnet ef migrations add DescribeChange -p "$p" -s "$p"
dotnet ef migrations script PreviousMigration DescribeChange --no-transactions -p "$p" -s "$p"
dotnet ef migrations bundle -p "$p" -s "$p" -o artifacts/efbundle
# Disposable development databases only:
dotnet ef database update -p "$p" -s "$p"
```

For Oracle and Compose, review the script (including its EF history insert) and save it as the next numbered SQL file under Persistence/Migrations/db. The original 001 script is immutable; 002 records its EF baseline. Do not run the bundle and SQL release on the same database. Oracle retains its checksum ledger and transactional runner. Rollback switches images, not data. See [architecture](ARCHITECTURE.md) for required branch rules.
