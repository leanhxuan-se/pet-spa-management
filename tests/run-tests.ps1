param([switch]$Quick)

$ErrorActionPreference = 'Stop'
$buildOutput = 'bin/Release/net10.0'

function Invoke-Dotnet {
    dotnet @args
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($args -join ' ') failed with exit code $LASTEXITCODE."
    }
}

if (-not $Quick -and [string]::IsNullOrWhiteSpace($env:PETSPA_TEST_CONNECTION)) {
    throw 'Set PETSPA_TEST_CONNECTION to a fresh PostgreSQL test database, or use -Quick.'
}

Push-Location (Join-Path $PSScriptRoot '..')
try {
    Invoke-Dotnet build PetSpa.slnx --configuration Release --disable-build-servers '-m:1'
    Invoke-Dotnet "tests/PetSpa.UnitTests/$buildOutput/PetSpa.UnitTests.dll"
    Invoke-Dotnet "tests/PetSpa.ArchitectureTests/$buildOutput/PetSpa.ArchitectureTests.dll" "src/PetSpa.Api/$buildOutput"
    if (-not $Quick) {
        Invoke-Dotnet "tests/PetSpa.ServerTests/$buildOutput/PetSpa.ServerTests.dll"
    }
}
finally {
    Pop-Location
}
