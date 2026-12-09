# Chạy bộ test xUnit của PetSpa bằng dotnet test (Microsoft.Testing.Platform, cấu hình trong global.json).
#   ./tests/run-tests.ps1 -Quick       Unit test và Architecture test, không cần database.
#   ./tests/run-tests.ps1              Thêm kịch bản server; cần PETSPA_TEST_CONNECTION trỏ tới database PostgreSQL trống.
#   ./tests/run-tests.ps1 -Coverage    Ghi báo cáo độ bao phủ Cobertura vào TestResults/.
param([switch]$Quick, [switch]$Coverage)

$ErrorActionPreference = 'Stop'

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

    $options = @('--configuration', 'Release', '--no-build')
    if ($Coverage) {
        $options += @('--coverlet', '--coverlet-output-format', 'cobertura', '--results-directory', 'TestResults')
    }

    if ($Quick) {
        # Chạy riêng hai project nhanh để không vô tình chạy kịch bản server khi biến kết nối đang được đặt.
        Invoke-Dotnet test --project tests/PetSpa.UnitTests @options
        Invoke-Dotnet test --project tests/PetSpa.ArchitectureTests @options
    }
    else {
        # Kịch bản server không được phép bị bỏ qua ở chế độ đầy đủ.
        Invoke-Dotnet test --solution PetSpa.slnx @options --fail-skips on
    }
}
finally {
    Pop-Location
}
