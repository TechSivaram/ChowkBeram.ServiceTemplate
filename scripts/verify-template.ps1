[CmdletBinding()]
param([switch]$Bootstrap)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $bash = Join-Path $env:ProgramFiles 'Git/bin/bash.exe'
    if (-not (Test-Path $bash)) { $bash = 'bash' }
    $options = @()
    if ($Bootstrap) { $options += '--bootstrap' }
    & $bash scripts/verify-template.sh @options
    if ($LASTEXITCODE -ne 0) { throw "Verification failed ($LASTEXITCODE)" }
} finally { Pop-Location }
