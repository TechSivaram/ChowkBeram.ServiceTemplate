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
  [[ ${CI:-false} != true ]] || exit 2
  mkdir "$tmp/bootstrap-src"
  cp Directory.* NuGet.Config global.json *.slnx "$tmp/bootstrap-src/"
  tar --exclude=bin --exclude=obj -cf - src tests | tar -xf - -C "$tmp/bootstrap-src"
  (
    export NUGET_PACKAGES="$cache_root/bootstrap"
    cd "$tmp/bootstrap-src"
    dotnet restore --use-lock-file --no-http-cache --force-evaluate -warnaserror
    python3 "$OLDPWD/eng/verify-origin.py"
    dotnet restore --locked-mode --no-http-cache -warnaserror
  )
  for project in src/*/*.csproj tests/*/*.csproj; do
    lock="$(dirname "$project")/packages.lock.json"
    cp "$tmp/bootstrap-src/$lock" "$lock"
  done
fi
if [[ $(find src tests -name packages.lock.json | wc -l) -ne 5 ]]; then
  echo "Expected five reviewed locks. Use --bootstrap only for initial setup or a dependency change." >&2
  exit 1
fi
for project in src/*/*.csproj tests/*/*.csproj; do
  lock="$(dirname "$project")/packages.lock.json"
  test -s "$lock"
  jq -e '.dependencies["net10.0"] | length > 0' "$lock" >/dev/null
done
dotnet restore --locked-mode --no-http-cache -warnaserror
python3 eng/verify-origin.py
dotnet list package --include-transitive --no-restore
dotnet build -c Release --no-restore -warnaserror
bash eng/architecture.sh
dotnet test -c Release --no-build --logger trx --collect:"XPlat Code Coverage" --results-directory "$PWD/TestResults"
dotnet list package --vulnerable --include-transitive --no-restore --format json >"$tmp/audit.json"
jq -e '[.. | objects | .vulnerabilities? // empty | .[]] | length == 0' "$tmp/audit.json"
dotnet tool restore
bash eng/release-sql.sh
bash eng/runtime.sh
