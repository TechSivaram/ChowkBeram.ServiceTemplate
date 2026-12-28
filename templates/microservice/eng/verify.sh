#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
cache_root=$tmp
if command -v cygpath >/dev/null; then cache_root=$(cygpath -m "$tmp"); fi
export NUGET_PACKAGES="$cache_root/packages"
export NUGET_HTTP_CACHE_PATH="$cache_root/http"
export NUGET_FALLBACK_PACKAGES=
if [[ ${1:-} == --bootstrap ]]; then
  NUGET_PACKAGES="$cache_root/bootstrap" dotnet restore --use-lock-file --no-http-cache --force-evaluate -warnaserror
  NUGET_PACKAGES="$cache_root/bootstrap" python3 eng/verify-origin.py
fi
if [[ $(find src tests -name packages.lock.json | wc -l) -ne 5 ]]; then
  echo "Expected five reviewed locks. Use --bootstrap only for initial setup or a dependency change." >&2
  exit 1
fi
dotnet restore --locked-mode --no-http-cache -warnaserror
python3 eng/verify-origin.py
dotnet list package --include-transitive --no-restore
dotnet build -c Release --no-restore -warnaserror
bash eng/architecture.sh
dotnet test -c Release --no-build --logger trx --collect:"XPlat Code Coverage" --results-directory "$PWD/TestResults"
dotnet list package --vulnerable --include-transitive --no-restore --format json >"$tmp/audit.json"
jq -e '[.. | objects | .vulnerabilities? // empty | .[]] | length == 0' "$tmp/audit.json"
docker build --iidfile "$tmp/image" --secret id=github,env=NuGetPackageSourceCredentials_github .
container=$(docker run -d -e ConnectionStrings__DefaultConnection=Host=localhost \
  -e Security__Jwt__Authority=https://issuer.invalid -e Security__Jwt__Audience=verify "$(cat "$tmp/image")")
trap 'docker rm -f "$container" >/dev/null; rm -rf "$tmp"' EXIT
docker exec "$container" curl --retry 15 --retry-delay 1 --retry-connrefused -fsS http://127.0.0.1:8080/health/live
