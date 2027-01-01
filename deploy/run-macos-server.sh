#!/usr/bin/env bash
# Runs the release macOS server from deploy/build-macos.sh with game/local.cfg (hosting); keeps the Mac awake.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
binary="$root/export/run/gigafrag-server.app/Contents/MacOS/gigafrag"

if [[ ! -x "$binary" ]]; then
    echo "no server build: run deploy/build-macos.sh server" >&2
    exit 1
fi
exec caffeinate -i "$binary" --headless -- --config "$root/game/local.cfg"
