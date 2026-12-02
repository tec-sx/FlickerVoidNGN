#!/usr/bin/env bash
# Builds the project, and the engine it uses, from the command line: ./build.sh [--debug | --release] (Debug when neither is given).
set -euo pipefail

configuration=Debug
for argument in "$@"; do
    case "${argument,,}" in
        --debug | -debug) configuration=Debug ;;
        --release | -release) configuration=Release ;;
        *)
            echo "Usage: ./build.sh [--debug | --release]" >&2
            exit 2
            ;;
    esac
done

if [ -z "${FLICKERVOID_ENGINE:-}" ]; then
    echo "Set FLICKERVOID_ENGINE to the engine's folder (the FlickerVoidNGN clone) first." >&2
    exit 1
fi

root="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
solution="$(find "$root" -maxdepth 1 -name '*.slnx' ! -name '*.Local.slnx' | head -n 1)"
dotnet build "$solution" --configuration "$configuration" --nologo --verbosity minimal
