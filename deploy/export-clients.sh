#!/usr/bin/env bash
# Builds the release clients for playtests: export/gigagame-windows-<version>.zip and
# export/gigagame-macos-<version>.zip. Release builds have no debug overlay.
# Needs godot-mono 4.8 and its export templates.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
out="$root/export"
godot="${GODOT:-godot-mono}"
version="$(git -C "$root" describe --always --dirty)"

rm -rf "$out/windows" "$out/macos"
mkdir -p "$out/windows" "$out/macos"

"$godot" --headless --path "$root/game" --export-release "Windows Client" "$out/windows/gigagame.exe"
"$godot" --headless --path "$root/game" --export-release "macOS Client" "$out/macos/gigagame.zip"

windows_zip="$out/gigagame-windows-$version.zip"
macos_zip="$out/gigagame-macos-$version.zip"
rm -f "$windows_zip" "$macos_zip"
(cd "$out/windows" && zip -qr "$windows_zip" .)
mv "$out/macos/gigagame.zip" "$macos_zip"
echo "built $windows_zip"
echo "built $macos_zip"
