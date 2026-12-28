#!/usr/bin/env bash
set -Eeuo pipefail
trap 'printf "%s:%d: verification failed (exit %d)\n" "$0" "$LINENO" "$?" >&2' ERR
cd "$(dirname "$0")/.."
umask 077
tmp=$(mktemp -d)
net=verify-$(openssl rand -hex 8)
cleanup() {
  docker rm -fv "$net-api" "$net-db" "$net-issuer" >/dev/null 2>&1 || true
  docker network rm "$net" >/dev/null 2>&1 || true
  rm -rf "$tmp"
}
trap cleanup EXIT
docker build --iidfile "$tmp/image" --secret id=github,env=NuGetPackageSourceCredentials_github .
image=$(cat "$tmp/image")
# Inspect image metadata and every saved layer, not just the running environment.
echo "==> Docker: inspect runtime image for leaked credentials"
docker image save "$image" -o "$tmp/layers.tar"
docker image inspect "$image" > "$tmp/config"
docker history --no-trunc "$image" >> "$tmp/config"
password=${NuGetPackageSourceCredentials_github#*Password=}
password=${password%%;*}
test -n "$password"
printf '%s\n' "$password" > "$tmp/needle"
scan() {
  if LC_ALL=C grep -aF -f "$tmp/needle" > /dev/null; then
    echo 'Credential found in image' >&2; return 1
  else
    [[ $? == 1 ]] || return 1
  fi
}
scan < "$tmp/config"
# Docker may save compressed OCI blobs. Inspect the decompressed layer contents.
tar -xOf "$tmp/layers.tar" manifest.json | jq -er '.[].Layers[]' > "$tmp/layers"
while IFS= read -r layer; do
  tar -xOf "$tmp/layers.tar" "$layer" > "$tmp/layer"
  tar -xOf "$tmp/layer" | scan
done < "$tmp/layers"
rm "$tmp/layers.tar" "$tmp/layer"
echo "==> Docker: start disposable PostgreSQL 18"
docker network create --internal "$net" >/dev/null
admin=$(openssl rand -hex 24)
runtime=$(openssl rand -hex 24)
docker run -d --name "$net-db" --network "$net" --network-alias db \
  -e POSTGRES_PASSWORD="$admin" postgres:18 >/dev/null
db() { docker exec -i "$net-db" psql -X -U postgres -v ON_ERROR_STOP=1 "$@"; }
for attempt in {1..60}; do
  if docker exec "$net-db" pg_isready -h 127.0.0.1 -U postgres >/dev/null; then break; fi
  sleep 1
done
docker exec "$net-db" pg_isready -h 127.0.0.1 -U postgres
echo "==> PostgreSQL: verify migration rollback, repeatability and legacy upgrade"
release() { db -1 -f - "$@" < artifacts/release.sql; }
# Inject an error after all DDL and require the transaction to roll back.
if { cat artifacts/release.sql; echo; echo 'SELECT 1/0;'; } | db -1 -f - 2>"$tmp/failure"; then
  echo "Migration unexpectedly succeeded despite an injected SQL error" >&2
  false
fi
if ! grep -q 'division by zero' "$tmp/failure"; then
  echo "Migration rollback probe did not reach the injected division-by-zero error" >&2
  false
fi
[[ $(db -Atc "SELECT to_regclass('\"__EFMigrationsHistory\"') IS NULL") == t ]]
release
history='SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY 1'
before=$(db -Atc "$history")
test -n "$before"
release
[[ $(db -Atc "$history") == "$before" ]]
# Upgrade the original checksum-ledger deployment, without recreating its schema.
legacy=src/ChowkBeram.Template.Persistence/Migrations/db/001_items.sql
db -c 'CREATE DATABASE legacy'
db -d legacy -f - < "$legacy"
db -d legacy -c "CREATE TABLE service_migrations(version text PRIMARY KEY, checksum text NOT NULL);
  INSERT INTO service_migrations VALUES ('001_items.sql','$(sha256sum "$legacy" | cut -d' ' -f1)')"
release -d legacy
release -d legacy
[[ $(db -d legacy -Atc "$history") == "$before" ]]
db <<SQL
CREATE ROLE app_runtime LOGIN PASSWORD '$runtime';
GRANT USAGE ON SCHEMA public TO app_runtime;
GRANT SELECT, INSERT ON ALL TABLES IN SCHEMA public TO app_runtime;
REVOKE ALL ON "__EFMigrationsHistory" FROM app_runtime;
SQL
echo "==> Docker: start test issuer and non-root API"
mkdir "$tmp/tls"
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj /CN=issuer -addext subjectAltName=DNS:issuer \
  -keyout "$tmp/tls/key" -out "$tmp/tls/cert" 2>/dev/null
chmod 644 "$tmp/tls/cert"
docker run -d --name "$net-issuer" --network "$net" --network-alias issuer \
  -v "$tmp/tls:/tls:ro" -v "$PWD/eng/test-issuer.cjs:/issuer.cjs:ro" node:22-alpine node /issuer.cjs >/dev/null
docker run -d --name "$net-api" --network "$net" -v "$tmp/tls/cert:/issuer.crt:ro" \
  -e SSL_CERT_FILE=/issuer.crt -e Security__Jwt__Authority=https://issuer:8443 -e Security__Jwt__Audience=smoke \
  -e "ConnectionStrings__DefaultConnection=Host=db;Database=postgres;Username=app_runtime;Password=$runtime" "$image" >/dev/null
api() { docker exec "$net-api" "$@"; }
uid=$(api id -u)
[[ $uid =~ ^[1-9][0-9]*$ ]]
for dll in ChowkBeram.Template.Persistence ChowkBeram.Template.Service ChowkBeram.Common.Data Microsoft.EntityFrameworkCore Microsoft.EntityFrameworkCore.Relational Npgsql Npgsql.EntityFrameworkCore.PostgreSQL; do
  api test -s "/app/$dll.dll"
done
echo "==> Docker: check liveness, readiness and authenticated API operations"
base=http://127.0.0.1:8080
for path in live ready; do
  api curl --retry 20 --retry-delay 1 --retry-connrefused --max-time 5 -fsS "$base/health/$path"
done
for attempt in {1..30}; do
  if docker exec "$net-issuer" test -s /tmp/token; then break; fi
  sleep 1
done
token=$(docker exec "$net-issuer" cat /tmp/token)
request() { api curl -fsS -H "Authorization: Bearer $token" "$@"; }
request "$base/api/v1/status" >/dev/null
if [[ -f src/ChowkBeram.Template.API/Controllers/ItemsController.cs ]]; then
  id=$(request -H 'Content-Type: application/json' -d '{"name":"smoke"}' "$base/api/v1/items" | jq -er .id)
  request "$base/api/v1/items/$id" | jq -e --arg id "$id" '.id == $id and .name == "smoke"'
fi
