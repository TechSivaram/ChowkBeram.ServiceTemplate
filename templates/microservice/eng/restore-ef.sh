#!/usr/bin/env bash
set -Eeuo pipefail
trap 'printf "%s:%d: EF tool verification failed (exit %d)\n" "$0" "$LINENO" "$?" >&2' ERR
# Resolve from the caller's manifest, including the disposable architecture copy.
dotnet tool restore --configfile NuGet.Config
expected=$(jq -er '.tools["dotnet-ef"].version' .config/dotnet-tools.json | tr -d '\r')
actual=$(dotnet tool run dotnet-ef -- --version | tr -d '\r')
printf '%s\n' "$actual"
if [[ ${actual##*$'\n'} != "$expected" ]]; then
  echo "Expected local dotnet-ef $expected after restore; check the CLI home and package cache." >&2
  exit 1
fi
