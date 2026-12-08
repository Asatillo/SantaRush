#!/usr/bin/env bash
# Populate the Unity reference cache used by compile_check.py / run_tests.sh.
# Sources (first that works): local unityci/editor docker image, else Unity's public
# Linux editor tarball (streamed; only reference assemblies + needed packages are kept).
# No Unity license is required: nothing here runs the editor.
set -euo pipefail
VERSION="6000.3.30f1"
REVISION="2fdaaa454674"
INPUTSYSTEM_VERSION="$(python3 -c "import json;print(json.load(open('$(dirname "$0")/../../Packages/manifest.json'))['dependencies']['com.unity.inputsystem'])")"
CACHE="${SANTARUSH_UNITY_CACHE:-$HOME/.cache/santarush-unity/$VERSION}"
IMAGE="unityci/editor:ubuntu-${VERSION}-base-4"
PKGS=(com.unity.ugui com.unity.test-framework com.unity.ext.nunit)
FETCH_FROM="${SANTARUSH_FETCH_FROM:-auto}"

if [[ "$FETCH_FROM" != "auto" && "$FETCH_FROM" != "docker" && "$FETCH_FROM" != "tarball" ]]; then
  echo "SANTARUSH_FETCH_FROM must be auto, docker, or tarball" >&2
  exit 2
fi

if [[ -f "$CACHE/.complete" ]]; then echo "Unity reference cache ready: $CACHE"; exit 0; fi
# Only remove what this script creates; SANTARUSH_UNITY_CACHE may point at a shared folder.
rm -rf "$CACHE/Managed" "$CACHE/NetStandard" "$CACHE/BuiltInPackages" "$CACHE/packages" "$CACHE/.extract"
mkdir -p "$CACHE/BuiltInPackages" "$CACHE/packages"

if [[ "$FETCH_FROM" != "tarball" ]] && command -v docker >/dev/null && docker image inspect "$IMAGE" >/dev/null 2>&1; then
  echo "Extracting from docker image $IMAGE"
  cid=$(docker create "$IMAGE")
  trap 'docker rm -f "$cid" >/dev/null' EXIT
  D=/opt/unity/Editor/Data
  docker cp "$cid:$D/Managed" "$CACHE/Managed"
  docker cp "$cid:$D/NetStandard" "$CACHE/NetStandard"
  for p in "${PKGS[@]}"; do docker cp "$cid:$D/Resources/PackageManager/BuiltInPackages/$p" "$CACHE/BuiltInPackages/$p"; done
else
  if [[ "$FETCH_FROM" == "docker" ]]; then
    echo "Docker image unavailable: $IMAGE" >&2
    exit 1
  fi
  URL="https://download.unity3d.com/download_unity/${REVISION}/LinuxEditorInstaller/Unity-${VERSION}.tar.xz"
  echo "Streaming $URL (≈4.5 GB download, only reference assemblies are kept)"
  pats=("Editor/Data/Managed/*" "Editor/Data/NetStandard/*")
  for p in "${PKGS[@]}"; do pats+=("Editor/Data/Resources/PackageManager/BuiltInPackages/$p/*"); done
  wild=()
  if tar --version 2>/dev/null | grep -q "GNU tar"; then wild=(--wildcards); fi  # bsdtar (macOS) matches globs by default
  tmp="$CACHE/.extract" && mkdir -p "$tmp"
  curl -fsSL --retry 3 "$URL" | tar -xJ -C "$tmp" ${wild[@]+"${wild[@]}"} "${pats[@]}" --exclude='*.pdb' --exclude='*.xml'
  mv "$tmp/Editor/Data/Managed" "$CACHE/Managed"
  mv "$tmp/Editor/Data/NetStandard" "$CACHE/NetStandard"
  for p in "${PKGS[@]}"; do mv "$tmp/Editor/Data/Resources/PackageManager/BuiltInPackages/$p" "$CACHE/BuiltInPackages/$p"; done
  rm -rf "$tmp"
fi

echo "Downloading com.unity.inputsystem@$INPUTSYSTEM_VERSION from the Unity package registry"
mkdir -p "$CACHE/packages/com.unity.inputsystem"
curl -fsSL --retry 3 "https://download.packages.unity.com/com.unity.inputsystem/-/com.unity.inputsystem-${INPUTSYSTEM_VERSION}.tgz" \
  | tar -xz -C "$CACHE/packages/com.unity.inputsystem" --strip-components=1
touch "$CACHE/.complete"
echo "Unity reference cache ready: $CACHE"
