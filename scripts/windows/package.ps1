param(
    [string]$Version = "1.0.0",
    [string]$OutDir = "",
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path "$PSScriptRoot\..\..").Path
$WinRoot = Join-Path $RepoRoot "src\windows"
$DesktopProj = Join-Path $WinRoot "Nexora.Desktop\Nexora.Desktop.csproj"
$PublishDir = Join-Path $RepoRoot "artifacts\publish\win-x64"
if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $RepoRoot "artifacts\release"
}
$OutDir = [System.IO.Path]::GetFullPath($OutDir)
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# Ensure icon asset exists
if (-not (Test-Path (Join-Path $RepoRoot "installer\assets\nexora.ico"))) {
    powershell -ExecutionPolicy Bypass -File (Join-Path $RepoRoot "scripts\generate-icons.ps1")
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

if (-not $SkipTests) {
    Write-Host "Running Release build and unit tests..."
    powershell -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot "build.ps1") -Configuration Release
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    powershell -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot "test.ps1") -Configuration Release
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

if (Test-Path $PublishDir) {
    Remove-Item -Recurse -Force $PublishDir
}

Write-Host "Publishing self-contained win-x64 binary..."
dotnet publish $DesktopProj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:Version=$Version -o $PublishDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Copy-Item (Join-Path $RepoRoot "LICENSE") -Destination $PublishDir -Force
Copy-Item (Join-Path $RepoRoot "THIRD_PARTY_NOTICES.md") -Destination $PublishDir -Force

# Stage Portable ZIP
$PortableStage = Join-Path $RepoRoot "artifacts\publish\portable-stage"
if (Test-Path $PortableStage) { Remove-Item -Recurse -Force $PortableStage }
New-Item -ItemType Directory -Force -Path $PortableStage | Out-Null
Copy-Item "$PublishDir\*" -Destination $PortableStage -Recurse -Force

$PortableReadme = @"
Nexora $Version (Portable for Windows x64)
============================================
Run Nexora.exe directly — no installation or admin rights required.
Settings and Quick Notes are saved locally in %APPDATA%\Nexora.
To run an isolated portable folder instead, pass:
  Nexora.exe --data-dir .\data
"@
Set-Content -Path (Join-Path $PortableStage "README-PORTABLE.txt") -Value $PortableReadme -Encoding UTF8

$PortableZip = Join-Path $OutDir "Nexora-Portable-x64.zip"
if (Test-Path $PortableZip) { Remove-Item -Force $PortableZip }
Compress-Archive -Path "$PortableStage\*" -DestinationPath $PortableZip -CompressionLevel Optimal -Force
Write-Host "Created portable package: $PortableZip"

# Locate Inno Setup compiler
$Iscc = (Get-Command "ISCC.exe" -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source)
if (-not $Iscc) {
    $Candidates = @(
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )
    $Iscc = $Candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}

if (-not $Iscc) {
    throw "Inno Setup compiler (ISCC.exe) not found. Install JRSoftware.InnoSetup to build Nexora-Setup-x64.exe."
}

$IssPath = Join-Path $RepoRoot "installer\windows\nexora.iss"
Write-Host "Compiling Windows installer with ISCC ($Iscc)..."
& $Iscc "/DMyAppVersion=$Version" "/O$OutDir" $IssPath
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# Generate SHA256SUMS.txt
$ChecksumsPath = Join-Path $OutDir "SHA256SUMS.txt"
$Lines = New-Object System.Collections.Generic.List[string]
Get-ChildItem -Path $OutDir -File | Where-Object { $_.Extension -in ".exe", ".zip" } | Sort-Object Name | ForEach-Object {
    $hash = (Get-FileHash -Path $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $Lines.Add("$hash  $($_.Name)")
}
Set-Content -Path $ChecksumsPath -Value $Lines -Encoding UTF8
Write-Host "Updated checksums manifest: $ChecksumsPath"
