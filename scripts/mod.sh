# Sourced by the release scripts: turns a mod's short name (also its tag prefix and packaging folder) into its project.
# Usage: . scripts/mod.sh; use_mod h3raldry   → MOD_PROJECT, MOD_TITLE
MODS=(spicy-weeks h3raldry)
use_mod() {
  case "$1" in
    spicy-weeks) MOD_PROJECT=SpicyWeeks MOD_TITLE="Spicy Weeks" ;;
    h3raldry) MOD_PROJECT=H3raldry MOD_TITLE="H3raldry" ;;
    *) echo "Unknown mod '$1' (known: ${MODS[*]})" >&2; return 1 ;;
  esac
}
