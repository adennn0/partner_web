$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$postgresBin = 'C:\Program Files\PostgreSQL\19\bin'
$dataPath = Join-Path $repoRoot '.local/postgresql-data'
$envPath = Join-Path $repoRoot '.env'
$passwordPath = Join-Path $repoRoot '.local/initdb-password.tmp'
$logPath = Join-Path $repoRoot '.local/postgresql.log'

if (-not (Test-Path (Join-Path $postgresBin 'initdb.exe'))) {
    throw "PostgreSQL 19 command-line tools were not found at $postgresBin. Update `$postgresBin in this script to your installed version."
}

New-Item -ItemType Directory -Force (Split-Path -Parent $dataPath) | Out-Null
$envText = if (Test-Path $envPath) { Get-Content -LiteralPath $envPath -Raw } else { '' }
$passwordMatch = [regex]::Match($envText, '(?m)^PARTNER_DB_PASSWORD=(.+)$')
$partnerDbPassword = if ($passwordMatch.Success -and $passwordMatch.Groups[1].Value.Trim() -ne 'change-this-local-password') { $passwordMatch.Groups[1].Value.Trim() } else {
    if (Test-Path (Join-Path $dataPath 'PG_VERSION')) {
        throw 'The local database cluster exists, but its password is missing from .env. Restore the password before running setup.'
    }
    $randomBytes = New-Object byte[] 36
    [System.Security.Cryptography.RandomNumberGenerator]::Fill($randomBytes)
    [Convert]::ToBase64String($randomBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

$connectionMatch = [regex]::Match($envText, '(?m)^ConnectionStrings__Partner=(.+)$')
$connectionString = if ($connectionMatch.Success) { $connectionMatch.Groups[1].Value.Trim() } else {
    "Host=localhost;Port=5432;Database=partner_dev;Username=partner_dev;Password=$partnerDbPassword"
}
$envLines = [System.Collections.Generic.List[string]]::new()
if (Test-Path $envPath) {
    foreach ($line in Get-Content -LiteralPath $envPath) {
        if ($line -notmatch '^(PARTNER_DB_PASSWORD|ConnectionStrings__Partner)=') { $envLines.Add($line) }
    }
}
$envLines.Add("PARTNER_DB_PASSWORD=$partnerDbPassword")
$envLines.Add("ConnectionStrings__Partner=$connectionString")
$envLines | Set-Content -LiteralPath $envPath -Encoding ascii

$env:PGPASSWORD = $partnerDbPassword
$env:ConnectionStrings__Partner = $connectionString

if (-not (Test-Path (Join-Path $dataPath 'PG_VERSION'))) {
    Set-Content -LiteralPath $passwordPath -Value $partnerDbPassword -NoNewline -Encoding ascii
    & (Join-Path $postgresBin 'initdb.exe') "--username=partner_dev" "--auth-local=scram-sha-256" "--auth-host=scram-sha-256" "--locale=C" "--pwfile=$passwordPath" "--pgdata=$dataPath"
    Remove-Item -LiteralPath $passwordPath -Force -ErrorAction SilentlyContinue
    if ($LASTEXITCODE -ne 0) { throw "initdb failed with exit code $LASTEXITCODE." }
}

$ready = & (Join-Path $postgresBin 'pg_isready.exe') -h localhost -p 5432 2>$null
if ($LASTEXITCODE -ne 0) {
    & (Join-Path $postgresBin 'pg_ctl.exe') -D $dataPath -l $logPath -o '-h 127.0.0.1 -p 5432' start
    if ($LASTEXITCODE -ne 0) {
        & (Join-Path $postgresBin 'pg_ctl.exe') -D $dataPath status
        if ($LASTEXITCODE -ne 0) { throw "PostgreSQL did not start. See $logPath." }
    }
}

& (Join-Path $postgresBin 'pg_isready.exe') -h localhost -p 5432
if ($LASTEXITCODE -ne 0) { throw 'PostgreSQL is not accepting connections on localhost:5432.' }

$databaseExists = & (Join-Path $postgresBin 'psql.exe') -h localhost -U partner_dev -d postgres -Atc "SELECT 1 FROM pg_database WHERE datname = 'partner_dev'"
if ($LASTEXITCODE -ne 0) { throw 'Could not inspect the local PostgreSQL databases.' }
if ($databaseExists.Trim() -ne '1') {
    & (Join-Path $postgresBin 'createdb.exe') -h localhost -U partner_dev partner_dev
    if ($LASTEXITCODE -ne 0) { throw 'Could not create the partner_dev database.' }
}

Push-Location $repoRoot
try {
    dotnet ef database update --project src/Partner.Infrastructure/Partner.Infrastructure.csproj --startup-project src/Partner.Api/Partner.Api.csproj
    if ($LASTEXITCODE -ne 0) { throw 'Applying EF Core migrations failed.' }
}
finally { Pop-Location }

Write-Host 'Local PostgreSQL is running and the Partner development migrations are applied.'
Write-Host 'Connection details are stored in the ignored .env file; do not commit it.'
