param(
    [string]$Configuration = "Debug"
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path "$PSScriptRoot\..\..").Path
$WinRoot = Join-Path $RepoRoot "src\windows"
$Solution = (Get-ChildItem -Path $WinRoot -Filter "Nexora.sln*" | Select-Object -First 1).FullName

if (-not $Solution) {
    throw "No Nexora solution file found in $WinRoot"
}

Write-Host "Restoring $Solution..."
dotnet restore $Solution
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Building $Solution ($Configuration)..."
dotnet build $Solution -c $Configuration --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
