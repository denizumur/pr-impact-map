$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $PSScriptRoot
$databaseName = 'run-demo.rl'
$databasePath = Join-Path $projectRoot $databaseName
$seedPath = Join-Path $projectRoot 'graph\seed.cypher'
$apiProject = Join-Path $projectRoot 'src\PrImpactMap.Api'
$previousCredentialFile = $env:Relate__CredentialFile
$relateProcess = $null

Push-Location $projectRoot

try {
    if (-not (Test-Path -LiteralPath $databasePath)) {
        Write-Host 'Creating the demo graph...'
        Get-Content -LiteralPath $seedPath -Raw |
            relate query --database $databasePath

        if ($LASTEXITCODE -ne 0) {
            throw 'Relate could not load graph\seed.cypher.'
        }
    }

    Write-Host 'Starting Relate on port 7474...'
    $relateProcess = Start-Process -FilePath 'relate.exe' `
        -ArgumentList @('serve', '--database', $databaseName, '--http', '7474', '--read-only') `
        -WorkingDirectory $projectRoot `
        -PassThru

    $ready = $false

    for ($attempt = 0; $attempt -lt 20; $attempt++) {
        if ($relateProcess.HasExited) {
            throw 'Relate exited during startup. Check its console output.'
        }

        try {
            $null = Invoke-WebRequest -UseBasicParsing `
                -Uri 'http://127.0.0.1:7474/' -TimeoutSec 1
            $ready = $true
            break
        }
        catch {
            Start-Sleep -Milliseconds 250
        }
    }

    if (-not $ready) {
        throw 'Relate did not become ready on port 7474.'
    }

    $credentialPath = "$databasePath.auth-token"
    if (-not (Test-Path -LiteralPath $credentialPath)) {
        throw 'Relate did not create its credential file.'
    }

    $env:Relate__CredentialFile = $credentialPath

    Write-Host 'Starting PR Impact Map API on port 5080...'
    dotnet run --project $apiProject --no-launch-profile -- --urls http://127.0.0.1:5080
}
finally {
    if ($null -ne $relateProcess -and -not $relateProcess.HasExited) {
        Stop-Process -Id $relateProcess.Id
    }

    $env:Relate__CredentialFile = $previousCredentialFile
    Pop-Location
}