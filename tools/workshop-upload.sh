#!/usr/bin/env bash
# Uploads dist/BuildableRoads to the Steam Workshop with SteamCMD.
# Usage: tools/workshop-upload.sh create | update
#   create  makes a new, private item and prints its number
#   update  replaces the files, picture and description of item WORKSHOP_ID; its title and visibility are left as they are
# The description is workshop/description.txt, the change note workshop/change-note.txt, whose first line must name the version.
# Environment: STEAM_USERNAME; WORKSHOP_ID (update); STEAMCMD (default steamcmd). SteamCMD must be signed in already: it is never
# given a password here and fails instead of asking for one.
set -euo pipefail
cd "$(dirname "$0")/.."

mode=${1:?usage: workshop-upload.sh create|update}
: "${STEAM_USERNAME:?is not set}"
case $mode in
  create) item=0 ;;
  update) item=${WORKSHOP_ID:?is not set}
          [[ $item =~ ^[1-9][0-9]+$ ]] || { echo "WORKSHOP_ID must be the number at the end of the item's address, not '$item'." >&2; exit 2; } ;;
  *) echo "Unknown mode '$mode'." >&2; exit 2 ;;
esac
[ -f dist/BuildableRoads/BuildableRoads.dll ] || { echo "Run tools/package.sh first." >&2; exit 2; }
version=$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' dist/BuildableRoads/meitou.json)
[ "$(head -n 1 workshop/change-note.txt)" = "Version $version" ] || { echo "workshop/change-note.txt is not about version $version." >&2; exit 2; }

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
python3 -I - "$mode" "$item" "$PWD" > "$work/item.vdf" <<'PY'
import pathlib, sys
mode, item, root = sys.argv[1:]
text = lambda name: pathlib.Path(root, "workshop", name).read_text(encoding="utf-8").strip()
fields = {"appid": "233860", "publishedfileid": item, "contentfolder": f"{root}/dist/BuildableRoads",
          "previewfile": f"{root}/workshop/preview.png", "changenote": text("change-note.txt"),
          "description": text("description.txt")}
if mode == "create":
    fields |= {"visibility": "2", "title": "Buildable Roads (MeitouClient)"}
clean = lambda value: value.replace("\\", "/").replace('"', "'")
print('"workshopitem"\n{')
for key, value in fields.items(): print(f'  "{key}" "{clean(value)}"')
print("}")
PY
printf '%s\n' '@ShutdownOnFailedCommand 1' '@NoPromptForPassword 1' "login $STEAM_USERNAME" "workshop_build_item \"$work/item.vdf\"" quit > "$work/run.txt"

# SteamCMD's exit status does not always tell of a failed upload, so its words count too.
status=0
timeout 600 "${STEAMCMD:-steamcmd}" +runscript "$work/run.txt" < /dev/null 2>&1 | tee "$work/log" || status=$?
if [ "$status" -ne 0 ] || grep -q 'ERROR!' "$work/log" || ! grep -q 'Success' "$work/log"; then
  echo "The upload failed (SteamCMD status $status). If it is about the login, renew STEAM_CONFIG_VDF: see workshop/README.md." >&2
  exit 1
fi

# SteamCMD writes a new item's number into the file.
if [ "$mode" = create ]; then item=$(sed -nE 's/.*"publishedfileid"[[:space:]]+"([0-9]+)".*/\1/p' "$work/item.vdf"); fi
echo "item=$item"
if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "item=$item" >> "$GITHUB_OUTPUT"; fi
