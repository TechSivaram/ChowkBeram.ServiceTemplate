#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if grep -rEl --exclude-dir={.git,obj,bin,artifacts,TestResults} \
  'gh[pousr]_[[:alnum:]]{30,}|github_pat_[[:alnum:]_]{40,}|BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY|<packageSource[C]redentials>|<ClearText[P]assword' .; then
  echo "Potential credential detected" >&2
  exit 1
fi
for project in src/*/*.csproj tests/*/*.csproj; do
  while read -r ref; do
    target=$(realpath -e "$(dirname "$project")/$ref")
    [[ $target == "$PWD"/src/* && $target != *ChowkBeram.Common* ]] || exit 1
  done < <(sed -n 's/.*<ProjectReference Include="\([^"]*\)".*/\1/p' "$project")
done
