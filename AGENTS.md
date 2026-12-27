# Codex implementation instructions

1. Read ARCHITECTURE.md and template/README.md. Work in template/ for generated files. Keep the source token ServiceSeed consistent across paths, namespaces, assembly names, solution references, Docker and lock files.
2. Start with a BL use case and its unit tests. Define only the persistence operations it needs. Implement them in DL with async EF Core and cancellation tokens. Keep PostgreSQL schema changes in ordered db scripts. Expose the operation through API with an explicit policy.
3. Use Common packages through central versions and a private NuGet source. No Common project references or copied infrastructure. Never add a production authentication bypass, issuer, private signing material, secrets or tokens.
4. Generate a new service in an empty folder. Use a name other than ServiceSeed. Verify locked restore with an empty cache and the GitHub Packages origin check. Regenerate lock files only for intentional dependency changes. Run the generated verification script with disposable PostgreSQL and build its image.
5. Keep CI and deployment approval separate. Do not provision, push, publish, tag or deploy without authorization. Report any verification that could not run.
