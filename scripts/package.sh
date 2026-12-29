#!/usr/bin/env bash
# Builds a mod's distributable zip: BepInEx (IL2CPP) + Unity base libraries + the plugin, its shipped
# settings (if any) and install notes, laid out to be extracted into the game folder.
# Usage: scripts/package.sh <mod> <version> [plugin.dll]   e.g. package.sh h3raldry 0.13.0 → dist/H3raldry-0.13.0.zip
set -euo pipefail

MOD="${1:?usage: package.sh <mod> <version> [plugin.dll]}"
VERSION="${2:?usage: package.sh <mod> <version> [plugin.dll]}"
REPO_DIR="$(cd "$(dirname "$0")/.." && pwd)"
. "$REPO_DIR/scripts/mod.sh"
use_mod "$MOD"
PLUGIN_DLL="${3:-$REPO_DIR/src/$MOD_PROJECT/bin/Release/$MOD_PROJECT.dll}"

BEPINEX_BUILD="${BEPINEX_BUILD:-788}"
BEPINEX_URL="${BEPINEX_URL:-https://builds.bepinex.dev/projects/bepinex_be/$BEPINEX_BUILD/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.$BEPINEX_BUILD%2B5b766a3.zip}"
UNITY_VERSION="${UNITY_VERSION:-6000.0.66}"
UNITY_LIBS_URL="https://unity.bepinex.dev/libraries/$UNITY_VERSION.zip"

[ -f "$PLUGIN_DLL" ] || { echo "Plugin not built: $PLUGIN_DLL" >&2; exit 1; }

WORK="$(mktemp -d "${TMPDIR:-/tmp}/oe-package.XXXXXXXX")"
trap 'rm -rf "$WORK"' EXIT
STAGE="$WORK/stage"
mkdir -p "$STAGE"

curl -sSfL -o "$WORK/bepinex.zip" "$BEPINEX_URL"
unzip -q "$WORK/bepinex.zip" -d "$STAGE"

mkdir -p "$STAGE/BepInEx/unity-libs" "$STAGE/BepInEx/plugins/$MOD_PROJECT" "$STAGE/BepInEx/config"
curl -sSfL -o "$STAGE/BepInEx/unity-libs/$UNITY_VERSION.zip" "$UNITY_LIBS_URL"
cp "$PLUGIN_DLL" "$STAGE/BepInEx/plugins/$MOD_PROJECT/"
for settings in "$REPO_DIR/packaging/$MOD/"*.cfg; do [ ! -f "$settings" ] || cp "$settings" "$STAGE/BepInEx/config/"; done
cp "$REPO_DIR/packaging/$MOD/INSTALL.txt" "$STAGE/$MOD_PROJECT-INSTALL.txt"

mkdir -p "$REPO_DIR/dist"
OUT="$REPO_DIR/dist/$MOD_PROJECT-$VERSION.zip"
rm -f "$OUT"
(cd "$STAGE" && zip -qr "$OUT" .)
echo "$OUT"
