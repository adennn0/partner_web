$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$dataPath = Join-Path $repoRoot '.local/postgresql-data'
$pgCtl = 'C:\Program Files\PostgreSQL\19\bin\pg_ctl.exe'
if (-not (Test-Path (Join-Path $dataPath 'PG_VERSION'))) { Write-Host 'Partner local PostgreSQL cluster is not initialized.'; exit 0 }
& $pgCtl -D $dataPath stop -m fast
if ($LASTEXITCODE -ne 0) { throw 'Could not stop the local PostgreSQL process.' }
