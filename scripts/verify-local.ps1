$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    dotnet restore Partner.sln
    if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }
    dotnet build Partner.sln --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    dotnet test Partner.sln --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    Push-Location web
    try {
        npm run build
        if ($LASTEXITCODE -ne 0) { throw 'Web build failed.' }
    }
    finally { Pop-Location }
    node --experimental-strip-types --test tests/web/roomMessageSync.test.mjs
    if ($LASTEXITCODE -ne 0) { throw 'Chat history tests failed.' }
}
finally { Pop-Location }
