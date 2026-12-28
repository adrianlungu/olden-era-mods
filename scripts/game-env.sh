# Sourced by the other scripts: where the local game is, and which Steam build it is.
GAME_DIR="${GAME_DIR:-$HOME/Library/Containers/com.adrianlungu.rum/Bottles/EDE0E85D-87F5-459D-B5AD-C926B0714506/drive_c/Program Files (x86)/Steam/steamapps/common/Heroes of Might and Magic Olden Era}"
REPO_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

# "Steam build: 27570980 (branch public, updated 2026-12-28)", from Steam's app manifest.
steam_build_line() {
  local manifest="$GAME_DIR/../../appmanifest_3105440.acf" build branch updated
  build="$(awk -F'"' '$2 == "buildid" { print $4; exit }' "$manifest" 2>/dev/null)"
  branch="$(awk -F'"' '$2 == "BetaKey" { print $4; exit }' "$manifest" 2>/dev/null)"
  updated="$(awk -F'"' '$2 == "LastUpdated" { print $4; exit }' "$manifest" 2>/dev/null)"
  [ -n "$updated" ] && updated="$(date -u -r "$updated" +%Y-%m-%d 2>/dev/null || date -u -d "@$updated" +%Y-%m-%d)"
  echo "Steam build: ${build:-unknown} (branch ${branch:-public}, updated ${updated:-unknown})"
}

# BepInEx regenerates its interop assemblies on the first start after a game update; before that they are the old game's.
require_fresh_interop() {
  [ -f "$GAME_DIR/BepInEx/interop/Hex.dll" ] || { echo "No BepInEx/interop in $GAME_DIR (start the game once with BepInEx)" >&2; exit 1; }
  if [ "$GAME_DIR/GameAssembly.dll" -nt "$GAME_DIR/BepInEx/interop/Hex.dll" ]; then
    echo "The game was updated after BepInEx last read it: start the game once, then run this again." >&2
    exit 1
  fi
}
