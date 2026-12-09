#!/usr/bin/env bash
set -euo pipefail

VERSION="${1:-1.3.0}"
SELF_CONTAINED="${2:-true}"
REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PUBLISH_DIR="$REPO_ROOT/publish/win-x64"
ARTIFACT_DIR="$REPO_ROOT/artifacts"

rm -rf "$PUBLISH_DIR"
mkdir -p "$PUBLISH_DIR" "$ARTIFACT_DIR"

echo "==> 1. Cross-compiling QASoft.WinForms (QASoft.Ultrasound.exe) for win-x64..."
dotnet publish "$REPO_ROOT/src/QASoft.WinForms/QASoft.WinForms.csproj" \
  -c Release -r win-x64 --self-contained "$SELF_CONTAINED" \
  -p:Version="$VERSION" \
  -o "$PUBLISH_DIR"

echo "==> 2. Cross-compiling QASoft.Updater (QASoft.Updater.exe) for win-x64..."
dotnet publish "$REPO_ROOT/src/QASoft.Updater/QASoft.Updater.csproj" \
  -c Release -r win-x64 --self-contained "$SELF_CONTAINED" \
  -p:Version="$VERSION" \
  -o "$PUBLISH_DIR"

if command -v zip >/dev/null 2>&1; then
  echo "==> 3. Packaging Auto-Update ZIP..."
  (cd "$PUBLISH_DIR" && zip -rq "$ARTIFACT_DIR/QASoft_Update_v${VERSION}.zip" .)
fi

if command -v makensis >/dev/null 2>&1; then
  echo "==> 4. Compiling Windows Installer (.exe) via NSIS..."
  makensis "$REPO_ROOT/installer/QASoft_Setup.nsi"
fi

echo "==> Hoàn tất đóng gói tại: $ARTIFACT_DIR"
ls -lh "$ARTIFACT_DIR" || true
