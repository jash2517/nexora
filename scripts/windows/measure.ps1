param(
    [string]$ExecutablePath = "",
    [int]$Runs = 5,
    [string]$OutFile = ""
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path "$PSScriptRoot\..\..").Path
if ([string]::IsNullOrWhiteSpace($OutFile)) {
    $OutFile = Join-Path $RepoRoot "artifacts\release\windows-perf-baseline.json"
}

$outDir = Split-Path -Parent $OutFile
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

if ([string]::IsNullOrWhiteSpace($ExecutablePath)) {
    $DesktopProj = Join-Path $RepoRoot "src\windows\Nexora.Desktop\Nexora.Desktop.csproj"
    $samples = @()
    for ($i = 1; $i -le $Runs; $i++) {
        $tmpData = Join-Path $outDir "perf-data-$i"
        New-Item -ItemType Directory -Force -Path $tmpData | Out-Null
        $raw = dotnet run --project $DesktopProj -c Release --no-build -- --data-dir "$tmpData" --instance-id "perf-$i" --measure
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        $samples += ($raw | Out-String | ConvertFrom-Json)
        Remove-Item -Recurse -Force $tmpData -ErrorAction SilentlyContinue
    }
} else {
    $samples = @()
    for ($i = 1; $i -le $Runs; $i++) {
        $tmpData = Join-Path $outDir "perf-data-$i"
        New-Item -ItemType Directory -Force -Path $tmpData | Out-Null
        $psi = New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName = $ExecutablePath
        $psi.Arguments = "--data-dir `"$tmpData`" --instance-id `"perf-$i`" --measure"
        $psi.RedirectStandardOutput = $true
        $psi.UseShellExecute = $false
        $proc = [System.Diagnostics.Process]::Start($psi)
        $raw = $proc.StandardOutput.ReadToEnd()
        $proc.WaitForExit()
        if ($proc.ExitCode -ne 0) { exit $proc.ExitCode }
        $samples += ($raw | ConvertFrom-Json)
        Remove-Item -Recurse -Force $tmpData -ErrorAction SilentlyContinue
    }
}

$sortedStartup = $samples | Sort-Object startupMs
$medianStartup = $sortedStartup[[int]($samples.Count / 2)].startupMs
$maxPrivateMb = ($samples | Measure-Object -Property privateWorkingSetMb -Maximum).Maximum
$avgPrivateMb = [Math]::Round((($samples | Measure-Object -Property privateWorkingSetMb -Average).Average), 2)

$report = [ordered]@{
    platform = "windows"
    runs = $Runs
    medianStartupMs = $medianStartup
    avgPrivateWorkingSetMb = $avgPrivateMb
    maxPrivateWorkingSetMb = $maxPrivateMb
    samples = $samples
    measuredAtUtc = (Get-Date).ToUniversalTime().ToString("o")
}

$report | ConvertTo-Json -Depth 6 | Set-Content -Path $OutFile -Encoding UTF8
Write-Host "Windows perf baseline saved to $OutFile (medianStartupMs=$medianStartup, avgPrivateWorkingSetMb=$avgPrivateMb)"
