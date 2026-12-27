#!/usr/bin/env bash
# Run from the service root on a disposable CI runner with Docker.
set -euo pipefail
cache="$(mktemp -d /tmp/cb-restore-XXXXXXXX)"
readonly cache
export NUGET_PACKAGES="$cache"
export POSTGRES_PASSWORD="$(openssl rand -hex 24)"
db="cb-test-$(openssl rand -hex 8)"
cleanup() {
  docker rm -fv "$db" >/dev/null 2>&1 || true
  if [[ "$cache" == /tmp/cb-restore-???????? ]]; then rm -rf -- "$cache"; fi
}
trap cleanup EXIT
if [[ "${1:-}" == "--bootstrap" ]]; then
  dotnet restore --no-http-cache --force-evaluate -warnaserror
fi
for project in src/*/*.csproj tests/*/*.csproj; do
  test -s "$(dirname "$project")/packages.lock.json" || { echo "Missing lock for $project. Bootstrap and commit locks."; exit 1; }
done
dotnet restore --no-http-cache --locked-mode -warnaserror
unset NuGetPackageSourceCredentials_ChowkBeram
python3 eng/verify-origin.py
dotnet build -c Release --no-restore -warnaserror
dotnet format --verify-no-changes --no-restore
mkdir -p artifacts
dotnet package list --include-transitive --vulnerable --no-restore --format json > artifacts/audit.json
jq -e '(.projects | length > 0) and ([.. | objects | .vulnerabilities? // empty | .[]] | length == 0)' artifacts/audit.json

docker run -d --name "$db" -e POSTGRES_PASSWORD -p 127.0.0.1::5432 postgres:18
port="$(docker port "$db" 5432/tcp | head -1 | cut -d: -f2)"
for i in {1..45}; do
  if docker exec "$db" pg_isready -h 127.0.0.1 -U postgres >/dev/null; then break; fi
  sleep 1
done
docker exec -i "$db" psql -v ON_ERROR_STOP=1 -U postgres < db/001_items.sql
export ConnectionStrings__TestPostgres="Host=127.0.0.1;Port=$port;Database=postgres;Username=postgres;Password=$POSTGRES_PASSWORD"
dotnet test -c Release --no-build --no-restore --logger trx --collect:"XPlat Code Coverage" --results-directory "$(mktemp -d artifacts/results-XXXXXXXX)"
dotnet publish src/ServiceSeed.Api -c Release --no-build --no-restore -p:UseAppHost=false -o artifacts/publish
docker build --platform "${IMAGE_PLATFORM:-linux/amd64}" -t "cb-service:${GITHUB_SHA:-local}" .
