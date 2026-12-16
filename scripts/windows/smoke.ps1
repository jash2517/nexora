param(
    [string]$Configuration = "Debug",
    [string]$OutDir = ""
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path "$PSScriptRoot\..\..").Path
$WinRoot = Join-Path $RepoRoot "src\windows"
$DesktopProj = Join-Path $WinRoot "Nexora.Desktop\Nexora.Desktop.csproj"
$Stamp = Get-Date -Format "yyyyMMdd-HHmmss"

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $RepoRoot "artifacts\smoke-windows-$Stamp"
}
$DataDir = Join-Path $OutDir "data"
New-Item -ItemType Directory -Force -Path $OutDir, $DataDir | Out-Null

Write-Host "Running Windows native smoke test in isolated data root: $DataDir"
dotnet run --project $DesktopProj -c $Configuration --no-build -- --data-dir "$DataDir" --instance-id "smoke-$Stamp" --demo --smoke-test "$OutDir"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Capturing Windows native snapshots to: $OutDir"
dotnet run --project $DesktopProj -c $Configuration --no-build -- --data-dir "$DataDir" --instance-id "snap-$Stamp" --demo --snapshot "$OutDir"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Smoke and snapshots complete: $OutDir"
