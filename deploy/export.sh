#!/usr/bin/env bash
# Builds release packages into export/: the clients for Windows, macOS and Linux and the Linux dedicated
# server. Release builds have no debug overlay. Used by CI too.
# Needs godot-mono 4.8 (or GODOT=path) and its export templates; VERSION overrides `git describe`.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
out="$root/export"
godot="${GODOT:-godot-mono}"
version="${VERSION:-$(git -C "$root" describe --tags --always --dirty)}"

rm -rf "$out"
mkdir -p "$out/windows" "$out/macos" "$out/linux" "$out/server"

export_preset() {
    "$godot" --headless --path "$root/game" --export-release "$1" "$2"
    if [[ ! -e "$2" ]]; then
        echo "export of $1 made no $2" >&2
        exit 1
    fi
}

export_preset "Windows Client" "$out/windows/gigagame.exe"
export_preset "macOS Client" "$out/macos/gigagame.zip"
export_preset "Linux Client" "$out/linux/gigagame.x86_64"
export_preset "Linux Server" "$out/server/gigagame-server.x86_64"

# tar for Linux keeps the executable bit; the macOS zip is Godot's own, with the signed .app inside.
(cd "$out/windows" && zip -qr "$out/gigagame-windows-$version.zip" .)
mv "$out/macos/gigagame.zip" "$out/gigagame-macos-$version.zip"
tar -C "$out/linux" -czf "$out/gigagame-linux-$version.tar.gz" .
tar -C "$out/server" -czf "$out/gigagame-server-linux-$version.tar.gz" .
ls -1 "$out"/gigagame-*
