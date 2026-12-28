#!/usr/bin/env bash
# Packs dist/BuildableRoads-<version>-publisher.zip: the mod with a script for Windows that uploads it to the Workshop. Run tools/package.sh first.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' dist/BuildableRoads/meitou.json)
name=BuildableRoads-$version-publisher
rm -rf "dist/$name" "dist/$name.zip"
mkdir "dist/$name"
cp -r dist/BuildableRoads workshop/preview.png workshop/description.txt workshop/change-note.txt workshop/windows/Publish.cmd workshop/windows/Publish.ps1 "dist/$name/"
(cd dist && zip -qrX "$name.zip" "$name")
echo "dist/$name.zip"
