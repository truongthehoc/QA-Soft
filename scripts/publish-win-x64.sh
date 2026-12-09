#!/usr/bin/env bash
set -euo pipefail

VERSION="${1:-1.3.0}"
SELF_CONTAINED="${2:-false}"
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

echo "==> Hoàn tất xuất bản tệp .exe Windows tại: $PUBLISH_DIR"
ls -lh "$PUBLISH_DIR"/QASoft.*.exe "$PUBLISH_DIR"/Reports/*.rdl
