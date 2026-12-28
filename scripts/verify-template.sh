#!/usr/bin/env bash
set -Eeuo pipefail
trap 'printf "%s:%d: verification failed (exit %d)\n" "$0" "$LINENO" "$?" >&2' ERR
cd "$(dirname "$0")/.."
root=$PWD
# Keep diagnostics outside disposable generated workspaces.
export VERIFY_RESULTS_DIR="$root/TestResults/Reference"
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
export DOTNET_CLI_HOME="$tmp/home"
if command -v cygpath >/dev/null; then export DOTNET_CLI_HOME=$(cygpath -m "$tmp/home"); fi
version=0.1.0-preview.1
if [[ ${GITHUB_REF_TYPE:-} == tag ]]; then
  [[ $GITHUB_REF_NAME =~ ^v[0-9]+\.[0-9]+\.[0-9]+(-[a-zA-Z0-9.-]+)?$ ]] || {
    echo "$0:$LINENO: invalid template version tag (exit 2)" >&2
    exit 2
  }
  version=${GITHUB_REF_NAME#v}
fi
cd templates/microservice
echo "==> Verify reference microservice"
bash eng/check-source.sh
if [[ ${1:-} == --bootstrap ]]; then
  [[ ${CI:-false} != true ]] || { echo "$0:$LINENO: bootstrap prohibited in CI (exit 2)" >&2; exit 2; }
  bash eng/verify.sh --bootstrap
else
  bash eng/verify.sh
fi
cd "$root"
echo "==> Pack and install the verified template"
dotnet pack packaging -c Release -p:PackageVersion="$version" -o "$root/artifacts"
archive="$root/artifacts/ChowkBeram.ServiceTemplate.$version.nupkg"
[[ $(unzip -Z1 "$archive" | grep -c '/packages\.lock\.json$') == 5 ]]
for lock in templates/microservice/{src,tests}/*/packages.lock.json; do
  unzip -p "$archive" "content/${lock#templates/microservice/}" | cmp - "$lock"
done
dotnet new install "$root/artifacts/ChowkBeram.ServiceTemplate.$version.nupkg"
for name in Catalog Seller; do
  echo "==> Generate and verify ChowkBeram.$name"
  args=()
  if [[ $name == Catalog ]]; then args=(--service-slug catalog-api --host-port 5167); fi
  dotnet new chowkberam-service -n "ChowkBeram.$name" -o "$tmp/$name" "${args[@]}"
  (
    cd "$tmp/$name"
    export VERIFY_RESULTS_DIR="$root/TestResults/$name"
    test -f "ChowkBeram.$name.slnx"
    locks=$(find src tests -mindepth 2 -maxdepth 2 -type f -name packages.lock.json -printf . | wc -c)
    if (( locks != 5 )); then
      echo "Expected five locks in ChowkBeram.$name, found $locks." >&2
      false
    fi
    for path in .github/workflows/{ci,cd}.yml .gitignore .env.example .config/dotnet-tools.json deploy/oracle/.env.example; do test -f "$path"; done
    if grep -rilE 'ChowkBeram\.Template|ServiceSeed|cb-template' .; then
      echo "Unreplaced template identifiers in ChowkBeram.$name" >&2
      false
    fi
    if [[ $name == Catalog ]]; then
      grep -Fq "/catalog-api/" deploy/oracle/apache.conf
      grep -Fq "5167" deploy/oracle/apache.conf
    else
      grep -Fq "/seller/" deploy/oracle/apache.conf
    fi
    grep -Fq "ChowkBeram.$name.Service" src/*Persistence/*.csproj
    bash eng/check-source.sh
    bash eng/verify.sh
  )
done
