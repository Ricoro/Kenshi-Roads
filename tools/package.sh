#!/usr/bin/env bash
# Builds the mod and packs its folder: dist/BuildableRoads-<version>.zip, to unpack in the game's mods folder. Needs the .NET 11 SDK and zip.
set -euo pipefail
cd "$(dirname "$0")/.."

version=$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' mod/BuildableRoads/meitou.json)
folder=dist/BuildableRoads
archive=BuildableRoads-$version.zip

dotnet build src/BuildableRoads -c Release -v quiet
mkdir -p "$folder"
cp mod/BuildableRoads/meitou.json mod/BuildableRoads/BuildableRoads.mod LICENSE src/BuildableRoads/bin/Release/net11.0/BuildableRoads.dll "$folder/"
# The licence asks for the source to go with the DLL.
rm -f "$folder/source.zip" "dist/$archive"
git archive --format=zip -o "$folder/source.zip" HEAD
(cd dist && zip -qrX "$archive" BuildableRoads)
echo "dist/$archive"
