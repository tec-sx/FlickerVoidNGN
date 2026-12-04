#!/usr/bin/env bash
# Builds meshoptimizer (github.com/zeux/meshoptimizer, MIT), whose simplifier the builder makes characters' levels of detail with,
# for Linux into artifacts/native/linux-x64, where the builder and its tests find it. Fetches its source into artifacts/native
# first; needs git, CMake and a C++ compiler. Its C interface (meshoptimizer.h) is all the builder calls.
set -euo pipefail

meshoptimizer_version=v1.2

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd "$here/../../.." && pwd)"
native="$root/artifacts/native"
source="$native/meshoptimizer-$meshoptimizer_version"
build="$native/build-meshoptimizer-linux-x64"
output="$native/linux-x64"

if [ ! -d "$source" ]; then
  git clone --depth 1 --branch "$meshoptimizer_version" https://github.com/zeux/meshoptimizer.git "$source"
fi

cmake -S "$source" -B "$build" -DCMAKE_BUILD_TYPE=Release -DMESHOPT_BUILD_SHARED_LIBS=ON
cmake --build "$build" --config Release --target meshoptimizer --parallel
mkdir -p "$output"
find "$build" -maxdepth 1 -name 'libmeshoptimizer.so*' -exec cp -P {} "$output/" \;
echo "Built meshoptimizer into $output."
