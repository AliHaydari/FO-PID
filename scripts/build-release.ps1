#requires -Version 5.1
[CmdletBinding()]
param(
    [string]$Version,
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"
$RepoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
Set-Location $RepoRoot

function Get-DefaultVersion {
    $props = Join-Path $RepoRoot "Directory.Build.props"
    if (-not (Test-Path $props)) { return "1.0.0" }
    $match = Select-String -Path $props -Pattern "<Version>([^<]+)</Version>" | Select-Object -First 1
    if ($null -eq $match) { return "1.0.0" }
    return $match.Matches[0].Groups[1].Value.Trim()
}

function Normalize-Version([string]$value) {
    $v = $value.Trim()
    if ($v.StartsWith("v") -or $v.StartsWith("V")) { $v = $v.Substring(1) }
    if ($v -notmatch '^\d+\.\d+\.\d+(\.\d+)?$') {
        throw "Invalid version '$value'. Expected like 1.0.0 or v1.0.0"
    }
    return $v
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = Get-DefaultVersion
}
$Version = Normalize-Version $Version

$PublishDir = Join-Path $RepoRoot "artifacts\publish\win-x64"
$ArtifactsDir = Join-Path $RepoRoot "artifacts"
$ZipPath = Join-Path $ArtifactsDir "FO-PID-$Version-win-x64.zip"
$SetupName = "FO-PID-Setup-$Version.exe"

Write-Host "FO-PID release build - version $Version" -ForegroundColor Cyan

if (Test-Path $ArtifactsDir) {
    Remove-Item -Recurse -Force $ArtifactsDir
}
New-Item -ItemType Directory -Path $PublishDir -Force | Out-Null

dotnet publish (Join-Path $RepoRoot "src\FoPid.App\FoPid.App.csproj") `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:Platform=x64 `
    -p:Version=$Version `
    -o $PublishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }

# CLI published into the same folder so it shares the app's .NET runtime files (~0.2 MB instead of a 70 MB single file).
dotnet publish (Join-Path $RepoRoot "src\FoPid.Cli\FoPid.Cli.csproj") `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:DebugType=none `
    -p:Version=$Version `
    -o $PublishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish (CLI) failed ($LASTEXITCODE)" }
if (-not (Test-Path (Join-Path $PublishDir "fopid-cli.exe"))) { throw "Publish output is missing fopid-cli.exe" }
$rt = "FoPid", "fopid-cli" | ForEach-Object { (Get-Content (Join-Path $PublishDir "$_.runtimeconfig.json") -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks[0].version }
if ($rt[0] -ne $rt[1]) { throw "App and CLI target different .NET runtimes ($($rt -join ' vs ')); they share one folder." }

# WinUI unpackaged apps need the PRI next to the exe. With EnableMsixTooling=true
# the compiled XAML is packaged inside FoPid.pri; without it, publish omits the PRI
# and the installed app crashes in Microsoft.UI.Xaml.dll (0xC000027B).
$priPath = Join-Path $PublishDir "FoPid.pri"
if (-not (Test-Path $priPath)) {
    throw "Publish output is missing FoPid.pri (app would crash on launch). Ensure EnableMsixTooling=true."
}

if (Test-Path $ZipPath) { Remove-Item -Force $ZipPath }
Compress-Archive -Path (Join-Path $PublishDir "*") -DestinationPath $ZipPath -Force
Write-Host "ZIP: $ZipPath"

if ($SkipInstaller) {
    Write-Host "Skipping installer (-SkipInstaller)."
    return
}

$iscc = Get-Command ISCC -ErrorAction SilentlyContinue
if (-not $iscc) {
    $fallback = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:LocalAppData\Programs\Inno Setup 6\ISCC.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
    if ($fallback) {
        $isccPath = $fallback
    } else {
        throw "ISCC not found. Install Inno Setup 6 and ensure ISCC is on PATH, or pass -SkipInstaller."
    }
} else {
    $isccPath = $iscc.Source
}

$iss = Join-Path $RepoRoot "installer\FoPid.iss"
& $isccPath $iss "/DAppVersion=$Version"
if ($LASTEXITCODE -ne 0) { throw "ISCC failed ($LASTEXITCODE)" }

$setupPath = Join-Path $ArtifactsDir $SetupName
if (-not (Test-Path $setupPath)) {
    throw "Expected setup output missing: $setupPath"
}
Write-Host "Setup: $setupPath"
Write-Host "Done." -ForegroundColor Green
