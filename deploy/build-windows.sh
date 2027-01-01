#!/usr/bin/env bash
# Exports the release Windows client into export/run/windows/ and zips it as export/run/gigafrag-windows.zip
# to hand to friends with the same build as deploy/build-macos.sh.
# Needs godot-mono 4.8 (or GODOT=path) and its export templates.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
godot="${GODOT:-godot-mono}"
out="$root/export/run/windows"
zip="$root/export/run/gigafrag-windows.zip"
unset VERSION

rm -rf "$out" "$zip"
mkdir -p "$out"
# A Debug build bakes the weapon icons from the models (game/gigafrag.csproj).
dotnet build "$root/game/gigafrag.csproj" -p:GodotBin="$godot" -v quiet
"$godot" --headless --path "$root/game" --export-release "Windows Client" "$out/gigafrag.exe"

# Godot exits 0 even when its dotnet publish fails; the package then has no .NET assemblies.
if [[ -z "$(find "$out" -maxdepth 1 -type d -name 'data_gigafrag_*')" ]]; then
    echo "export of Windows Client has no .NET assemblies: dotnet publish failed" >&2
    exit 1
fi
(cd "$out" && zip -qr "$zip" .)
echo "$zip"
