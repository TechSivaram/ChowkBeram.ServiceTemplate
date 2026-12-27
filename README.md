# ChowkBeram.ServiceTemplate

A .NET 10 template for one independently deployed API. Start with [architecture and requirements](ARCHITECTURE.md) and [Codex instructions](AGENTS.md).

Install this directory's template once from a trusted checkout:

```sh
dotnet new install ./template
dotnet new cb-service -n ChowkBeram.Catalog -o ../ChowkBeram.Catalog
```

Use a valid dotted C# identifier with ASCII letters, digits and underscores. The second command creates an independent service including CI and deployment files. Generation performs no network calls. Run the commands in the generated README from its root. Use a separate private repository per service.

The template is source-installed. After updating it, run `dotnet new install ./template --force`. To remove it use `dotnet new uninstall` to find the exact installed path and uninstall that path. No package publication is required.

See [the generated service guide](template/README.md) for GitHub Packages credentials, configuration, PostgreSQL setup, verification and deployment. The template's own workflow generates a sample and runs its verification script from an empty package cache. Grant this repository and every generated repository read access to the required packages.
