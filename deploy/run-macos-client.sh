#!/usr/bin/env bash
# Runs the release macOS client from deploy/build-macos.sh. Arguments go to the game:
# deploy/run-macos-client.sh --connect 127.0.0.1 --name Alex
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
binary="$root/export/run/gigagame.app/Contents/MacOS/gigagame"

if [[ ! -x "$binary" ]]; then
    echo "no client build: run deploy/build-macos.sh client" >&2
    exit 1
fi
exec "$binary" -- "$@"
