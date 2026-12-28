#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
api=src/ChowkBeram.Template.API
persistence=src/ChowkBeram.Template.Persistence
[[ $(find src -name '*.csproj' | wc -l) == 3 ]]
[[ $(find tests -name '*.csproj' | wc -l) == 2 ]]
for suffix in API Service Persistence; do
  test -f "src/ChowkBeram.Template.$suffix/ChowkBeram.Template.$suffix.csproj"
done
for suffix in UnitTests IntegrationTests; do
  test -f "tests/ChowkBeram.Template.$suffix/ChowkBeram.Template.$suffix.csproj"
done
for project in src/*/*.csproj tests/*/*.csproj; do
  dotnet msbuild "$project" -nologo -t:ValidateArchitecture
done

# Never inject invalid code or references into the working tree.
cp -R .config "$tmp/"
cp Directory.* global.json NuGet.Config "$tmp/"
tar --exclude=bin --exclude=obj -cf - src | tar -xf - -C "$tmp"
cd "$tmp"
project=$api/ChowkBeram.Template.API.csproj
cp "$project" original
sed -i '/<ItemGroup>/a\    <ProjectReference Include="../ChowkBeram.Template.Persistence/ChowkBeram.Template.Persistence.csproj" />' "$project"
if dotnet msbuild "$project" -t:ValidateArchitecture >reference.log 2>&1; then exit 1; fi
grep -F 'Forbidden project reference' reference.log
mv original "$project"
if [[ ${1:-} == --graph-only ]]; then exit 0; fi

dotnet restore "$project" --locked-mode
dotnet build "$project" -c Release --no-restore
jq -r '.targets[] | to_entries[] | select(.key | test("EntityFrameworkCore|Npgsql|ChowkBeram.Common")) | [.key, (.value.compile // {} | keys), (.value.runtime // {} | keys)] | @json' "$api/obj/project.assets.json"
dotnet publish "$project" -c Release --no-build -o published
if find published -type f \( -iname '*Testcontainers*.dll' -o -iname 'Renci.SshNet.dll' \) -print -quit | grep -q .; then
  echo "Test-only dependencies found in API publish output" >&2
  exit 1
fi
jq -e '.libraries | keys | all(test("^(Testcontainers([.]|/)|SSH[.]NET/)"; "i") | not)' \
  published/ChowkBeram.Template.API.deps.json >/dev/null
for dll in ChowkBeram.Template.Persistence ChowkBeram.Template.Service ChowkBeram.Common.Data Microsoft.EntityFrameworkCore Microsoft.EntityFrameworkCore.Relational Npgsql Npgsql.EntityFrameworkCore.PostgreSQL; do
  test -s "published/$dll.dll"
done
# A synthetic entity keeps this test independent of any sample feature.
echo 'namespace ChowkBeram.Template.Persistence; internal sealed class IsolationEntity { }' > "$persistence/IsolationEntity.cs"
dotnet build "$project" -c Release --no-restore
for symbol in ChowkBeram.Template.Persistence.IsolationEntity ChowkBeram.Template.Persistence.Contexts.ServiceDbContext Microsoft.EntityFrameworkCore.DbContext Npgsql.NpgsqlConnection; do
  echo "internal sealed class Probe { public $symbol? Value { get; set; } }" > "$api/Probe.cs"
  if dotnet build "$project" -c Release --no-restore >compile.log 2>&1; then exit 1; fi
  grep -E 'Probe.cs.*error CS(0122|0234|0246)' compile.log
done

rm "$api/Probe.cs" "$persistence/IsolationEntity.cs"
dotnet tool restore --configfile NuGet.Config
export ConnectionStrings__DefaultConnection=Host=localhost
dotnet ef migrations has-pending-model-changes -p "$persistence" -s "$persistence" -c ServiceDbContext --configuration Release --no-build
dotnet ef migrations add ArchitectureProbe -p "$persistence" -s "$persistence" --configuration Release --no-build
test -n "$(find "$persistence/Migrations" -name '*_ArchitectureProbe.cs')"
