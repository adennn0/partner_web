$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$envPath = Join-Path $repoRoot '.env'
if (-not (Test-Path $envPath)) { throw 'Run scripts/setup-local-db.ps1 first to create the local .env settings.' }
$connectionLine = Get-Content -LiteralPath $envPath | Where-Object { $_ -like 'ConnectionStrings__Partner=*' } | Select-Object -First 1
if (-not $connectionLine) { throw 'ConnectionStrings__Partner is missing from .env.' }
$env:ConnectionStrings__Partner = $connectionLine.Substring('ConnectionStrings__Partner='.Length)
Push-Location $repoRoot
try { dotnet run --project src/Partner.Api/Partner.Api.csproj --launch-profile http }
finally { Pop-Location }
