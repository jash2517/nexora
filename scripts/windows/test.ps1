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

Write-Host "Running tests for $Solution ($Configuration)..."
dotnet test $Solution -c $Configuration --no-build --verbosity normal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
