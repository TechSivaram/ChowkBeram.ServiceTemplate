# Deployment

Follow the [generated Oracle runbook](../templates/microservice/deploy/README.md). For Catalog use /catalog/ and 127.0.0.1:5101; for Seller use /seller/ with another port such as 5102. The [Apache example](../templates/microservice/deploy/oracle/apache.conf) is transformed at generation. Production depends on an external PostgreSQL service and external HTTPS OIDC; local Compose is not the production topology.
