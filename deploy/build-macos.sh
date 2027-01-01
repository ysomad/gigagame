#!/usr/bin/env bash
# Exports the release macOS server and client into export/run/ for deploy/run-macos-server.sh and run-macos-client.sh.
# deploy/build-macos.sh [server|client], both by default.
# Needs godot-mono 4.8 (or GODOT=path) and its export templates.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
godot="${GODOT:-godot-mono}"
out="$root/export/run"
target="${1:-all}"
unset VERSION

case "$target" in
    server | client | all) ;;
    *)
        echo "usage: $0 [server|client]" >&2
        exit 1
        ;;
esac

mkdir -p "$out"
# A Debug build bakes the weapon icons from the models (game/gigafrag.csproj).
dotnet build "$root/game/gigafrag.csproj" -p:GodotBin="$godot" -v quiet
if [[ "$target" != client ]]; then
    "$godot" --headless --path "$root/game" --export-release "macOS Server" "$out/gigafrag-server.app"
fi
if [[ "$target" != server ]]; then
    "$godot" --headless --path "$root/game" --export-release "macOS Client" "$out/gigafrag.app"
fi
