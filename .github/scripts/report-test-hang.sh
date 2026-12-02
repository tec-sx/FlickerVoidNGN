#!/usr/bin/env bash
# Prints what a stalled test run left: the tests xUnit reported as long running, then the stacks of every dump the
# hang dump extension wrote (managed stacks through dotnet-dump, native ones through cdb on Windows).
# Usage: report-test-hang.sh <diagnostic directory> <results directory>
diagnostics="$1"
results="$2"

echo "::group::Long running tests"
long=$(grep -h "Long Running Test" "$diagnostics"/*.diag 2>/dev/null | tail -n 40)
echo "${long:-None reported.}"
echo "::endgroup::"

mapfile -t dumps < <(find "$results" -name '*.dmp' 2>/dev/null)
if [ ${#dumps[@]} -eq 0 ]; then
  echo "No hang dumps."
  exit 0
fi

dotnet tool install --global dotnet-dump > /dev/null
export PATH="$PATH:$HOME/.dotnet/tools"
cdb="/c/Program Files (x86)/Windows Kits/10/Debuggers/x64/cdb.exe"
for dump in "${dumps[@]}"; do
  echo "::group::Managed stacks of $dump"
  dotnet-dump analyze "$dump" -c "clrthreads" -c "clrstack -all" -c "exit"
  echo "::endgroup::"
  if [ -x "$cdb" ]; then
    echo "::group::Native stacks of $dump"
    "$cdb" -z "$(cygpath -w "$dump")" -c ".symfix; .reload; ~*kn 40; q"
    echo "::endgroup::"
  fi
done
