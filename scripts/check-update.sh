#!/usr/bin/env bash
# After a game update: does the mod still work, or does it need changes? Checks the installed game without starting
# it (tools/CompatCheck). When compatible, records the build as checked, for the release notes.
# Usage: scripts/check-update.sh [SpicyWeeks.dll]   (default: a fresh build of this repo; pass a released DLL to
#        find out whether players need a new version at all)
set -euo pipefail
. "$(dirname "$0")/game-env.sh"
require_fresh_interop

steam_build_line
dll="${1:-}"
dotnet build "$REPO_DIR/tools/CompatCheck" -c Release -v q --nologo & tool=$!
if [ -z "$dll" ]; then
  dll="$REPO_DIR/src/SpicyWeeks/bin/Release/SpicyWeeks.dll"
  # GameDir=none: check first, without replacing the plugin in the local game.
  dotnet build "$REPO_DIR/src/SpicyWeeks" -c Release -v q --nologo -p:GameDir=none || { wait "$tool"; exit 1; }
fi
wait "$tool"
dotnet "$REPO_DIR/tools/CompatCheck/bin/Release/CompatCheck.dll" \
  "$GAME_DIR/BepInEx/interop" "$GAME_DIR/BepInEx/core" "$dll" "$GAME_DIR/HeroesOldenEra_Data/StreamingAssets/Core.zip"

steam_build_line > "$REPO_DIR/packaging/checked-build.txt"
