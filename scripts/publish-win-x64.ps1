param(
    [string]$Version = "1.3.0",
    [switch]$SelfContained = $true
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$PublishDir = Join-Path $RepoRoot "publish\win-x64"
$ArtifactDir = Join-Path $RepoRoot "artifacts"

if (Test-Path $PublishDir) { Remove-Item -Recurse -Force $PublishDir }
New-Item -ItemType Directory -Force -Path $PublishDir | Out-Null
New-Item -ItemType Directory -Force -Path $ArtifactDir | Out-Null

$scFlag = if ($SelfContained) { "true" } else { "false" }

Write-Host "==> 1. Publishing QASoft.WinForms (QASoft.Ultrasound.exe) for win-x64..." -ForegroundColor Cyan
dotnet publish "$RepoRoot\src\QASoft.WinForms\QASoft.WinForms.csproj" `
    -c Release -r win-x64 --self-contained $scFlag `
    -p:Version=$Version `
    -o $PublishDir

Write-Host "==> 2. Publishing QASoft.Updater.exe into same installation directory..." -ForegroundColor Cyan
dotnet publish "$RepoRoot\src\QASoft.Updater\QASoft.Updater.csproj" `
    -c Release -r win-x64 --self-contained $scFlag `
    -p:Version=$Version `
    -o $PublishDir

$ZipPath = Join-Path $ArtifactDir "QASoft_Update_v$Version.zip"
if (Test-Path $ZipPath) { Remove-Item -Force $ZipPath }
Compress-Archive -Path "$PublishDir\*" -DestinationPath $ZipPath

$Hash = (Get-FileHash -Algorithm SHA256 $ZipPath).Hash
Write-Host "==> 3. Đã đóng gói bản cập nhật Auto-Update ZIP: $ZipPath" -ForegroundColor Green
Write-Host "    SHA-256 Checksum: $Hash" -ForegroundColor Yellow
