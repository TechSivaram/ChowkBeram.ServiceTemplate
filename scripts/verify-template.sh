#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
export DOTNET_CLI_HOME="$tmp/home"
if command -v cygpath >/dev/null; then export DOTNET_CLI_HOME=$(cygpath -m "$tmp/home"); fi
version=0.1.0-preview.1
if [[ ${GITHUB_REF_TYPE:-} == tag ]]; then
  [[ $GITHUB_REF_NAME =~ ^v[0-9]+\.[0-9]+\.[0-9]+(-[a-zA-Z0-9.-]+)?$ ]] || exit 2
  version=${GITHUB_REF_NAME#v}
fi
cd templates/microservice
bash eng/check-source.sh
if [[ ${1:-} == --bootstrap ]]; then
  [[ ${CI:-false} != true ]] || exit 2
  bash eng/verify.sh --bootstrap
else
  bash eng/verify.sh
fi
cd "$root"
dotnet pack packaging -c Release -p:PackageVersion="$version" -o "$root/artifacts"
archive="$root/artifacts/ChowkBeram.ServiceTemplate.$version.nupkg"
[[ $(unzip -Z1 "$archive" | grep -c '/packages\.lock\.json$') == 5 ]]
for lock in templates/microservice/{src,tests}/*/packages.lock.json; do
  unzip -p "$archive" "content/${lock#templates/microservice/}" | cmp - "$lock"
done
dotnet new install "$root/artifacts/ChowkBeram.ServiceTemplate.$version.nupkg"
for name in Catalog Seller; do
  args=()
  if [[ $name == Catalog ]]; then args=(--service-slug catalog-api --host-port 5167); fi
  dotnet new chowkberam-service -n "ChowkBeram.$name" -o "$tmp/$name" "${args[@]}"
  (
    cd "$tmp/$name"
    test -f "ChowkBeram.$name.slnx"
    [[ $(find src tests -name packages.lock.json | wc -l) == 5 ]]
    for path in .github/workflows/{ci,cd}.yml .gitignore .env.example .config/dotnet-tools.json deploy/oracle/.env.example; do test -f "$path"; done
    if grep -rilE 'ChowkBeram\.Template|ServiceSeed|cb-template' .; then exit 1; fi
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
