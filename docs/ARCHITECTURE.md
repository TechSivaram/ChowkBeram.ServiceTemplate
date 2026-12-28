# Solution and release boundaries

The template source is [the reference service](../templates/microservice/). Its [dependency rules](../templates/microservice/ARCHITECTURE.md) apply after generation. The packaging project places source under content/ with PackageType Template. The engine replaces ChowkBeram.Template and derives an independent lowercase deployment identity; no post-actions execute.

Reference CI verifies the service before packing. It installs the resulting archive into a temporary CLI home and repeats cold restore, package origin checks, audit, build, PostgreSQL integration and image verification outside the checkout for Catalog and Seller. Persistence owns EF migrations. Reviewed numbered SQL mirrors them for Compose and Oracle, including the EF history row. Integration tests apply EF migrations. Image publication, production approval and database administration are distinct from CI.

[Package verification](PACKAGE-CONSUMPTION.md) · [Operations](DEPLOYMENT.md)
