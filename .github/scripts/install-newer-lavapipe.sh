#!/usr/bin/env bash
# Puts lavapipe from a pinned Mesa build (pal1000/mesa-dist-win) in place of the one the Vulkan SDK action installs on
# Windows. On the action's Mesa 25.2.5 a ray traced shadow test (SoftensLampShadowsByTheSizeOfTheirSource) sometimes never
# ends, with lavapipe's compute threads looping, after other tests ran in the same process: about one Rendering test run in
# ten hung CI for six hours. On 26.3.1 it never did in 181 runs of the scene renderer tests, nor on Linux's 25.2.8.
set -euo pipefail
version="26.3.1"
expected="64e84cf13d67dd354640bf443ed0445e6a83afd06a5729f0750b3744d633b3f1"
url="https://github.com/pal1000/mesa-dist-win/releases/download/$version/mesa3d-$version-release-msvc.7z"
archive="$RUNNER_TEMP/mesa.7z"
curl -sSfL "$url" -o "$archive"
actual=$(sha256sum "$archive" | cut -d' ' -f1 | tr -d '\\')
echo "Mesa $version: $actual"
if [ "$actual" != "$expected" ]; then
  echo "::error::Mesa $version's archive changed: $actual, expected $expected"
  exit 1
fi

7z x -y -o"$RUNNER_TEMP/mesa" "$archive" x64/vulkan_lvp.dll > /dev/null
for bin in /c/hostedtoolcache/windows/lavapipe/*/x64/bin; do
  cp -f "$RUNNER_TEMP/mesa/x64/vulkan_lvp.dll" "$bin/vulkan_lvp.dll"
done
