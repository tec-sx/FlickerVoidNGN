#!/usr/bin/env bash
# Builds the engine's solution from the command line: ./build.sh [--debug | --release] (Debug when neither is given).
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

root="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
dotnet build "$root/FlickerVoidNGN.slnx" --configuration "$configuration" --nologo --verbosity minimal
