#!/usr/bin/env bash
# Puts lavapipe from a pinned Mesa build (pal1000/mesa-dist-win) in place of the one the Vulkan SDK action installs on
# Windows. The action's Mesa 25.2.5 hangs the ray traced shadow tests about one Rendering test run in ten; Mesa 25.2.7 and
# later zero unwritten descriptors, and Linux, on 25.2.8, never hangs.
set -euo pipefail
version="26.3.1"
expected="${LAVAPIPE_SHA256:-}"
url="https://github.com/pal1000/mesa-dist-win/releases/download/$version/mesa3d-$version-release-msvc.7z"
archive="$RUNNER_TEMP/mesa.7z"
curl -sSfL "$url" -o "$archive"
actual=$(sha256sum "$archive" | cut -d' ' -f1)
echo "Mesa $version: $actual"
if [ -n "$expected" ] && [ "$actual" != "$expected" ]; then
  echo "::error::Mesa $version's archive changed: $actual, expected $expected"
  exit 1
fi

7z x -y -o"$RUNNER_TEMP/mesa" "$archive" x64/vulkan_lvp.dll > /dev/null
for bin in /c/hostedtoolcache/windows/lavapipe/*/x64/bin; do
  cp -f "$RUNNER_TEMP/mesa/x64/vulkan_lvp.dll" "$bin/vulkan_lvp.dll"
done
