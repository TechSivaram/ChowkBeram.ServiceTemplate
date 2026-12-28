#!/usr/bin/env bash
set -Eeuo pipefail
trap 'printf "%s:%d: verification failed (exit %d)\n" "$0" "$LINENO" "$?" >&2' ERR
cd "$(dirname "$0")/.."
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
cache_root=$tmp
if command -v cygpath >/dev/null; then cache_root=$(cygpath -m "$tmp"); fi
export NUGET_PACKAGES="$cache_root/packages"
export NUGET_HTTP_CACHE_PATH="$cache_root/http"
export NUGET_FALLBACK_PACKAGES=
echo "==> Verify project locks and restore from clean caches"
if [[ ${1:-} == --bootstrap ]]; then
  [[ ${CI:-false} != true ]] || { echo "$0:$LINENO: bootstrap prohibited in CI (exit 2)" >&2; exit 2; }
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
locks=$(find src tests -mindepth 2 -maxdepth 2 -type f -name packages.lock.json -printf . | wc -c)
if (( locks != 5 )); then
  echo "Expected five reviewed locks, found $locks. Use --bootstrap only for initial setup or a dependency change." >&2
  false
fi
for project in src/*/*.csproj tests/*/*.csproj; do
  lock="$(dirname "$project")/packages.lock.json"
  test -s "$lock"
  jq -e '.dependencies["net10.0"] | length > 0' "$lock" >/dev/null
done
dotnet restore --locked-mode --no-http-cache -warnaserror
python3 eng/verify-origin.py
dotnet list package --include-transitive --no-restore
echo "==> Architecture checks before compilation"
bash eng/architecture.sh --graph-only
echo "==> Release build"
dotnet build -c Release --no-restore -warnaserror
echo "==> Architecture checks after Release build"
bash eng/architecture.sh
for suite in UnitTests IntegrationTests; do
  echo "==> Running $suite"
  dotnet test "tests/ChowkBeram.Template.$suite" -c Release --no-build --logger trx \
    --collect:"XPlat Code Coverage" --results-directory "$PWD/TestResults/$suite"
done
echo "==> Audit direct and transitive NuGet dependencies for vulnerabilities"
dotnet list package --vulnerable --include-transitive --no-restore --format json >"$tmp/audit.json"
jq -e '[.. | objects | .vulnerabilities? // empty | .[]] | length == 0' "$tmp/audit.json"
echo "==> Generate migration release SQL"
dotnet tool restore
bash eng/release-sql.sh
echo "==> Docker build and runtime verification"
bash eng/runtime.sh
