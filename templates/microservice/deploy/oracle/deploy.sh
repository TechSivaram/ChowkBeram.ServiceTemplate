#!/usr/bin/env bash
set -euo pipefail
umask 077
cd "$(dirname "$0")"
exec 9>.deployment.lock
flock -n 9 || exit 1
test -r runtime.env && test -r .env || exit 1
port=$(sed -n 's/^HOST_PORT=//p' .env)
port=${port:-5101}
[[ $port =~ ^[1-9][0-9]{3,4}$ ]] && ((port >= 1024 && port <= 65535)) || exit 2
previous=$(cat current.digest 2>/dev/null || true)
candidate=${1:?provide digest or rollback}
if [[ $candidate == rollback ]]; then
  candidate=$(cat previous.digest)
fi
validate() { [[ $1 =~ ^ghcr.io/[a-z0-9._/-]+@sha256:[a-f0-9]{64}$ ]]; }
validate "$candidate" || exit 2
if [[ -n $previous ]]; then validate "$previous" || exit 2; fi
export IMAGE=$candidate
docker compose pull api
if [[ $1 != rollback ]]; then
  # Service-specific libpq credentials live outside the release.
  export PGSERVICE=cb-template-migration
  for file in db/[0-9]*.sql; do
    version=$(basename "$file")
    [[ $version =~ ^[0-9]+_[a-z0-9_]+\.sql$ ]] || exit 2
    checksum=$(sha256sum "$file" | cut -d' ' -f1)
    psql -X -1 -v ON_ERROR_STOP=1 -v version="$version" -v checksum="$checksum" <<SQL
SELECT pg_advisory_xact_lock(718229);
CREATE TABLE IF NOT EXISTS service_migrations(version text PRIMARY KEY, checksum text NOT NULL);
SELECT EXISTS(SELECT FROM service_migrations WHERE version=:'version' AND checksum=:'checksum') AS applied \gset
\if :applied
\else
INSERT INTO service_migrations VALUES (:'version', :'checksum');
\i $file
\endif
SQL
  done
fi
start_and_check() {
  docker compose up -d --wait --wait-timeout 90 api || return 1
  curl -fsS --max-time 6 --retry 8 --retry-connrefused --retry-delay 2 \
    "http://127.0.0.1:$port/cb-template/health/ready" >/dev/null
}
if ! start_and_check; then
  if [[ -n $previous ]]; then
    export IMAGE=$previous
    start_and_check || { echo "Rollback failed; operator intervention required" >&2; exit 2; }
  else
    docker compose stop api
  fi
  exit 1
fi
if [[ -n $previous && $previous != "$candidate" ]]; then printf '%s\n' "$previous" >previous.digest; fi
printf '%s\n' "$candidate" >current.tmp
mv current.tmp current.digest
