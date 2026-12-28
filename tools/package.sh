#!/usr/bin/env bash
# Builds the mod and packs its folder: dist/OutpostRoads-<version>.zip, to unpack in the game's mods folder. Needs the .NET 11 SDK and zip.
set -euo pipefail
cd "$(dirname "$0")/.."

version=$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' mod/OutpostRoads/meitou.json)
folder=dist/OutpostRoads
archive=OutpostRoads-$version.zip

dotnet build src/OutpostRoads -c Release -v quiet
mkdir -p "$folder"
cp mod/OutpostRoads/meitou.json mod/OutpostRoads/OutpostRoads.mod LICENSE src/OutpostRoads/bin/Release/net11.0/OutpostRoads.dll "$folder/"
# The licence asks for the source to go with the DLL.
rm -f "$folder/source.zip" "dist/$archive"
git archive --format=zip -o "$folder/source.zip" HEAD
(cd dist && zip -qrX "$archive" OutpostRoads)
echo "dist/$archive"
