#!/usr/bin/env bash
set -Eeuo pipefail
trap 'printf "%s:%d: verification failed (exit %d)\n" "$0" "$LINENO" "$?" >&2' ERR
cd "$(dirname "$0")/.."
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
api=src/ChowkBeram.Template.API
persistence=src/ChowkBeram.Template.Persistence
check_project_count() {
  local root=$1 expected=$2 actual
  actual=$(find "$root" -mindepth 2 -maxdepth 2 -type f -name '*.csproj' -printf . | wc -c)
  if (( actual != expected )); then
    printf 'Expected %d projects under %s, found %d (looking for %s/*/*.csproj).\n' \
      "$expected" "$root" "$actual" "$root" >&2
    return 1
  fi
}

echo "==> Architecture: validate project counts, names and references"
check_project_count src 3
check_project_count tests 2
for suffix in API Service Persistence; do
  path="src/ChowkBeram.Template.$suffix/ChowkBeram.Template.$suffix.csproj"
  [[ -f $path ]] || { echo "Missing production project: $path" >&2; false; }
done
for suffix in UnitTests IntegrationTests; do
  path="tests/ChowkBeram.Template.$suffix/ChowkBeram.Template.$suffix.csproj"
  [[ -f $path ]] || { echo "Missing test project: $path" >&2; false; }
done
for project in src/*/*.csproj tests/*/*.csproj; do
  dotnet msbuild "$project" -nologo -t:ValidateArchitecture
done

# Never inject invalid code or references into the working tree.
restore_ef="$PWD/eng/restore-ef.sh"
cp -R .config "$tmp/"
cp Directory.* global.json NuGet.Config "$tmp/"
tar --exclude=bin --exclude=obj -cf - src tests/*/*.csproj | tar -xf - -C "$tmp"
cd "$tmp"

# Reproduce the UnitTests graph output even on a clean checkout.
echo "==> Architecture: ignore copied projects in bin and obj"
for output in bin obj; do
  graph="tests/ChowkBeram.Template.UnitTests/$output/Release/net10.0/graph"
  mkdir -p "$graph" "$api/$output"
  cp src/*/*.csproj "$graph/"
  cp "$persistence"/*.csproj "$api/$output/"
done
check_project_count src 3
check_project_count tests 2

expect_failure() {
  local description=$1 pattern=$2 status=0
  shift 2
  # Neither negative check restores packages. Keep restore credentials out of its log.
  env -u NuGetPackageSourceCredentials_github "$@" >negative.log 2>&1 || status=$?
  if (( status == 0 )) || ! grep -Eq "$pattern" negative.log; then
    printf 'Expected %s to fail with /%s/; observed exit %d. Captured output:\n' \
      "$description" "$pattern" "$status" >&2
    cat negative.log >&2
    return 1
  fi
  echo "Confirmed rejection: $description"
}

project=$api/ChowkBeram.Template.API.csproj
cp "$project" original
sed -i '/<ItemGroup>/a\    <ProjectReference Include="../ChowkBeram.Template.Persistence/ChowkBeram.Template.Persistence.csproj" />' "$project"
expect_failure "API to Persistence project reference" 'Forbidden project reference' \
  dotnet msbuild "$project" -t:ValidateArchitecture
mv original "$project"
if [[ ${1:-} == --graph-only ]]; then exit 0; fi

echo "==> Architecture: locked API build and publish dependency checks"
dotnet restore "$project" --locked-mode
dotnet build "$project" -c Release --no-restore
jq -r '.targets[] | to_entries[] | select(.key | test("EntityFrameworkCore|Npgsql|ChowkBeram.Common")) | [.key, (.value.compile // {} | keys), (.value.runtime // {} | keys)] | @json' "$api/obj/project.assets.json"
dotnet publish "$project" -c Release --no-build -o published
if find published -type f \( -iname '*Testcontainers*.dll' -o -iname 'Renci.SshNet.dll' \) -print -quit | grep -q .; then
  echo "Test-only dependencies found in API publish output" >&2
  false
fi
jq -e '.libraries | keys | all(test("^(Testcontainers([.]|/)|SSH[.]NET/)"; "i") | not)' \
  published/ChowkBeram.Template.API.deps.json >/dev/null
for dll in ChowkBeram.Template.Persistence ChowkBeram.Template.Service ChowkBeram.Common.Data Microsoft.EntityFrameworkCore Microsoft.EntityFrameworkCore.Relational Npgsql Npgsql.EntityFrameworkCore.PostgreSQL; do
  test -s "published/$dll.dll"
done
# A synthetic entity keeps this test independent of any sample feature.
echo "==> Architecture: negative API compilation checks"
echo 'namespace ChowkBeram.Template.Persistence; internal sealed class IsolationEntity { }' > "$persistence/IsolationEntity.cs"
dotnet build "$project" -c Release --no-restore
for symbol in ChowkBeram.Template.Persistence.IsolationEntity ChowkBeram.Template.Persistence.Contexts.ServiceDbContext Microsoft.EntityFrameworkCore.DbContext Npgsql.NpgsqlConnection; do
  echo "internal sealed class Probe { public $symbol? Value { get; set; } }" > "$api/Probe.cs"
  expect_failure "API access to $symbol" 'Probe\.cs.*error CS(0122|0234|0246)' \
    dotnet build "$project" -c Release --no-restore
done

rm "$api/Probe.cs" "$persistence/IsolationEntity.cs"
echo "==> EF Core: check model and generate a temporary migration"
bash "$restore_ef"
export ConnectionStrings__DefaultConnection=Host=localhost
dotnet ef migrations has-pending-model-changes -p "$persistence" -s "$persistence" -c ServiceDbContext --configuration Release --no-build
dotnet ef migrations add ArchitectureProbe -p "$persistence" -s "$persistence" --configuration Release --no-build
test -n "$(find "$persistence/Migrations" -maxdepth 1 -type f -name '*_ArchitectureProbe.cs')"
