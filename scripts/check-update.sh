#!/usr/bin/env bash
# After a game update: do the mods still work, or do they need changes? Checks the installed game without starting
# it (tools/CompatCheck). When compatible, records the build as checked, for the release notes.
# Usage: scripts/check-update.sh [plugin.dll]...   (default: fresh builds of every mod in this repo; pass released DLLs
#        to find out whether players need a new version at all)
set -euo pipefail
. "$(dirname "$0")/game-env.sh"
. "$REPO_DIR/scripts/mod.sh"
require_fresh_interop

steam_build_line
dlls=("$@")
dotnet build "$REPO_DIR/tools/CompatCheck" -c Release -v q --nologo & tool=$!
if [ $# -eq 0 ]; then
  for mod in "${MODS[@]}"; do
    use_mod "$mod"
    dlls+=("$REPO_DIR/src/$MOD_PROJECT/bin/Release/$MOD_PROJECT.dll")
    # GameDir=none: check first, without replacing the plugin in the local game.
    dotnet build "$REPO_DIR/src/$MOD_PROJECT" -c Release -v q --nologo -p:GameDir=none || { wait "$tool"; exit 1; }
  done
fi
wait "$tool"
for dll in "${dlls[@]}"; do
  echo "== $(basename "$dll")"
  dotnet "$REPO_DIR/tools/CompatCheck/bin/Release/CompatCheck.dll" \
    "$GAME_DIR/BepInEx/interop" "$GAME_DIR/BepInEx/core" "$dll" "$GAME_DIR/HeroesOldenEra_Data/StreamingAssets/Core.zip"
done

steam_build_line > "$REPO_DIR/packaging/checked-build.txt"
