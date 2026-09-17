param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot "PIXINIT.SsdUtility\PIXINIT.SsdUtility.csproj"
$publishDir = Join-Path $repoRoot "artifacts\publish\PIXINIT.SsdUtility\$Runtime"
$installerScript = Join-Path $repoRoot "Installer\PIXINIT.SsdUtility.iss"
$installerDir = Join-Path $repoRoot "artifacts\installer"

New-Item -ItemType Directory -Force -Path $publishDir, $installerDir | Out-Null

dotnet build (Join-Path $repoRoot "PIXINIT.SsdUtility.slnx") -c $Configuration
dotnet publish $project -c $Configuration -r $Runtime --self-contained true -o $publishDir

$isccCommand = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
$isccPath = if ($isccCommand) { $isccCommand.Source } else { $null }

if (-not $isccPath) {
    $knownPaths = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles}\Inno Setup 6\ISCC.exe"
    )

    foreach ($path in $knownPaths) {
        if (Test-Path -LiteralPath $path) {
            $isccPath = $path
            break
        }
    }
}

if (-not $isccPath) {
    throw "Inno Setup compiler (ISCC.exe) was not found. Install Inno Setup 6, then rerun this script."
}

& $isccPath `
    "/DSourceDir=$publishDir" `
    "/DTargetRuntime=$Runtime" `
    $installerScript

$installer = Get-ChildItem -LiteralPath $installerDir -Filter "PIXINIT-SSD-Utility-Setup-*.exe" |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1

if (-not $installer) {
    throw "Installer build completed without producing the expected setup executable."
}

Write-Host "Publish output: $publishDir"
Write-Host "Installer output: $($installer.FullName)"
