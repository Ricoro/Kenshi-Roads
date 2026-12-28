#!/usr/bin/env bash
# Installs the .NET 11 SDK into <dir> from Microsoft's own SDK container image, for machines that cannot reach builds.dotnet.microsoft.com.
# Usage: tools/get-dotnet.sh <dir>
set -euo pipefail
dir=${1:?usage: get-dotnet.sh <dir>}
tag=11.0.100
if [ -x "$dir/dotnet" ]; then "$dir/dotnet" --version; exit 0; fi
registry=https://mcr.microsoft.com/v2/dotnet/sdk
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
index='application/vnd.docker.distribution.manifest.list.v2+json,application/vnd.oci.image.index.v1+json'
manifest='application/vnd.docker.distribution.manifest.v2+json,application/vnd.oci.image.manifest.v1+json'
digest=$(curl -fsSL -H "Accept: $index" "$registry/manifests/$tag" | python3 -Ic '
import json, sys
print(next(m["digest"] for m in json.load(sys.stdin)["manifests"]
           if m["platform"]["os"] == "linux" and m["platform"]["architecture"] == "amd64"))')
curl -fsSL -H "Accept: $manifest" "$registry/manifests/$digest" -o "$work/manifest.json"
echo "${digest#sha256:}  $work/manifest.json" | sha256sum -c --quiet
mkdir -p "$dir"
mapfile -t layers < <(python3 -Ic 'import json, sys
for l in json.load(open(sys.argv[1]))["layers"]: print(l["digest"])' "$work/manifest.json")
pids=()
for layer in "${layers[@]}"; do
  curl -fsSL "$registry/blobs/$layer" -o "$work/${layer#sha256:}" & pids+=($!)
done
for pid in "${pids[@]}"; do wait "$pid"; done
for layer in "${layers[@]}"; do
  file="$work/${layer#sha256:}"
  echo "${layer#sha256:}  $file" | sha256sum -c --quiet
  # Not grep -q: it would close the pipe early, which pipefail counts as a failure.
  if [ "$(tar -tzf "$file" | grep -cE '^(\./)?usr/share/dotnet/.')" -gt 0 ]; then
    tar -xzf "$file" -C "$dir" --strip-components=3 --wildcards '*usr/share/dotnet/*'
  fi
done
"$dir/dotnet" --version
