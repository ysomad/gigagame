#!/usr/bin/env bash
# Builds release packages into export/: the Windows client and the Windows and macOS dedicated servers (the
# macOS client and the Linux builds are off for now; their presets stay). Release builds have no debug overlay.
# Used by CI too.
# Needs godot-mono 4.8 (or GODOT=path) and its export templates; RELEASE_TAG overrides `git describe`.
# Not VERSION: MSBuild reads env vars as properties, and a tag like v0.1.0-alpha is no valid $(Version).
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
out="$root/export"
godot="${GODOT:-godot-mono}"
unset VERSION
version="${RELEASE_TAG:-$(git -C "$root" describe --tags --always --dirty)}"

rm -rf "$out"
mkdir -p "$out/windows" "$out/server-windows" "$out/server-macos"

export_preset() {
    "$godot" --headless --path "$root/game" --export-release "$1" "$2"
    if [[ ! -e "$2" ]]; then
        echo "export of $1 made no $2" >&2
        exit 1
    fi
    # Godot exits 0 even when its dotnet publish fails; the package then has no .NET assemblies.
    local assemblies
    if [[ "$2" == *.zip ]]; then
        assemblies="$(unzip -Z1 "$2" | grep -c '/data_gigafrag_' || true)"
    else
        assemblies="$(find "$(dirname "$2")" -maxdepth 1 -type d -name 'data_gigafrag_*' | wc -l)"
    fi
    if (( assemblies == 0 )); then
        echo "export of $1 has no .NET assemblies: dotnet publish failed" >&2
        exit 1
    fi
}

# A Debug build bakes the weapon icons from the models (game/gigafrag.csproj); the exports pack them.
dotnet build "$root/game/gigafrag.csproj" -p:GodotBin="$godot"

export_preset "Windows Client" "$out/windows/gigafrag.exe"
export_preset "Windows Server" "$out/server-windows/gigafrag-server.exe"
export_preset "macOS Server" "$out/server-macos/gigafrag-server.zip"

# The macOS zip is Godot's own, with the signed .app inside.
(cd "$out/windows" && zip -qr "$out/gigafrag-windows-$version.zip" .)
(cd "$out/server-windows" && zip -qr "$out/gigafrag-server-windows-$version.zip" .)
mv "$out/server-macos/gigafrag-server.zip" "$out/gigafrag-server-macos-$version.zip"
ls -1 "$out"/gigafrag-*
