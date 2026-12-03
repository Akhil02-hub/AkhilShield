# Akhil Shield — Build & Publish Script (Windows 11 x64)
param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
$PublishDir = Join-Path $Root "dist\publish"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Error ".NET 8 SDK is required. Install via: winget install Microsoft.DotNet.SDK.8"
}

Write-Host "Running unit tests..." -ForegroundColor Cyan
dotnet test (Join-Path $Root "native\AkhilShield.sln") -c $Configuration
if ($LASTEXITCODE -ne 0) {
    throw "Unit tests failed with exit code $LASTEXITCODE."
}

if (Test-Path $PublishDir) {
    Remove-Item -Recurse -Force $PublishDir
}

Write-Host "Publishing AkhilShield.Agent..." -ForegroundColor Cyan
dotnet publish (Join-Path $Root "native\AkhilShield.Agent\AkhilShield.Agent.csproj") `
    -c $Configuration -r win-x64 --self-contained false -o $PublishDir
if ($LASTEXITCODE -ne 0) {
    throw "Agent publish failed with exit code $LASTEXITCODE."
}

Write-Host "Publishing AkhilShield.Desktop..." -ForegroundColor Cyan
dotnet publish (Join-Path $Root "native\AkhilShield.Desktop\AkhilShield.Desktop.csproj") `
    -c $Configuration -r win-x64 --self-contained false -o $PublishDir
if ($LASTEXITCODE -ne 0) {
    throw "Desktop publish failed with exit code $LASTEXITCODE."
}

Write-Host "Copying frontend assets..." -ForegroundColor Cyan
Copy-Item -Recurse -Force (Join-Path $Root "frontend") (Join-Path $PublishDir "frontend")

Write-Host "Build complete: $PublishDir" -ForegroundColor Green
