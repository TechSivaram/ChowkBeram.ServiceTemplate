#!/usr/bin/env bash
set -Eeuo pipefail
trap 'printf "%s:%d: verification failed (exit %d)\n" "$0" "$LINENO" "$?" >&2' ERR
cd "$(dirname "$0")/.."
p=src/ChowkBeram.Template.Persistence
mkdir -p artifacts
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
# Scripting is offline. No runtime or migration credentials are required.
ConnectionStrings__DefaultConnection=Host=localhost dotnet ef migrations script --idempotent --no-transactions \
  -p "$p" -s "$p" --configuration Release --no-build -o "$tmp/ef.sql"
if [[ ! -s "$tmp/ef.sql" ]]; then
  echo "EF Core produced no migration SQL for $p" >&2
  false
fi
# Older deployments may have applied only the immutable first SQL file.
first=$(sha256sum "$p/Migrations/db/001_items.sql" | cut -d' ' -f1)
second=$(sha256sum "$p/Migrations/db/002_ef_baseline.sql" | cut -d' ' -f1)
{
  echo 'SELECT pg_advisory_xact_lock(718229);'
  cat <<'SQL'
SELECT to_regclass('service_migrations') IS NOT NULL AS legacy \gset
\if :legacy
SQL
  echo "SELECT EXISTS(SELECT FROM service_migrations WHERE version='001_items.sql' AND checksum='$first') AS baseline, EXISTS(SELECT FROM service_migrations WHERE version='002_ef_baseline.sql' AND checksum='$second') AS recorded \\gset"
  cat <<'SQL'
\if :baseline
\if :recorded
\else
SQL
  cat "$p/Migrations/db/002_ef_baseline.sql"
  echo "INSERT INTO service_migrations VALUES ('002_ef_baseline.sql', '$second');"
  cat <<'SQL'
\endif
\else
DO $$ BEGIN RAISE EXCEPTION 'Unknown legacy migration checksum'; END $$;
\endif
\endif
SQL
  # EF writes a UTF-8 BOM. In the middle of the release it breaks PostgreSQL parsing.
  LC_ALL=C sed '1s/^\xEF\xBB\xBF//' "$tmp/ef.sql"
} > "$tmp/release.sql"
mv "$tmp/release.sql" artifacts/release.sql
