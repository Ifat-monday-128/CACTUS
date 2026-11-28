param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$publishDirectory = Join-Path $repositoryRoot "artifacts\publish"
$installerDirectory = Join-Path $repositoryRoot "artifacts\installer"
$resolvedRepositoryRoot = [System.IO.Path]::GetFullPath($repositoryRoot).TrimEnd('\')
$resolvedPublishDirectory = [System.IO.Path]::GetFullPath($publishDirectory)
$resolvedInstallerDirectory = [System.IO.Path]::GetFullPath($installerDirectory)
if (-not $resolvedPublishDirectory.StartsWith(
    $resolvedRepositoryRoot + '\', [System.StringComparison]::OrdinalIgnoreCase) -or
    -not $resolvedInstallerDirectory.StartsWith(
    $resolvedRepositoryRoot + '\', [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "Refusing to clean an artifact path outside the repository."
}
if (Test-Path -LiteralPath $resolvedPublishDirectory) {
    Remove-Item -LiteralPath $resolvedPublishDirectory -Recurse -Force
}
if (Test-Path -LiteralPath $resolvedInstallerDirectory) {
    Remove-Item -LiteralPath $resolvedInstallerDirectory -Recurse -Force
}

dotnet publish (Join-Path $repositoryRoot "src\DownloadBackup.App\DownloadBackup.App.csproj") `
    --configuration $Configuration `
    --runtime $Runtime `
    --self-contained true `
    --output $publishDirectory
if ($LASTEXITCODE -ne 0) {
    throw "Application publishing failed with exit code $LASTEXITCODE."
}

New-Item -ItemType Directory -Force -Path $installerDirectory | Out-Null
dotnet tool run wix --version
if ($LASTEXITCODE -ne 0) {
    dotnet tool restore
}
if ($LASTEXITCODE -ne 0) {
    throw "WiX tool restore failed with exit code $LASTEXITCODE."
}

dotnet tool run wix extension add -g WixToolset.UI.wixext/5.0.2
if ($LASTEXITCODE -ne 0) {
    throw "WiX UI extension restore failed with exit code $LASTEXITCODE."
}

Push-Location $PSScriptRoot
try {
    dotnet tool run wix build "CACTUS_GAME_ISS.wxs" `
        -arch x64 `
        -ext WixToolset.UI.wixext/5.0.2 `
        -o (Join-Path $installerDirectory "CACTUS_GAME_ISS.msi")
    $wixExitCode = $LASTEXITCODE
}
finally {
    Pop-Location
}
if ($wixExitCode -ne 0) {
    throw "Installer compilation failed with exit code $wixExitCode."
}

Write-Host "Installer created at $installerDirectory\CACTUS_GAME_ISS.msi"
