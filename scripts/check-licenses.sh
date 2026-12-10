#!/usr/bin/env bash
# Lists the license of every package in offline/packages (from its .nuspec) and fails when one is not in
# tools/ci/allowed-licenses.json (MIT, Apache-2.0, BSD-2-Clause, BSD-3-Clause, ISC). A package that declares only a
# license URL is matched against the URLs below; anything else is reported as unknown and fails the check.
#
# Usage: scripts/check-licenses.sh [packages-dir]
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
dir="${1:-$root/offline/packages}"
allowed="$root/tools/ci/allowed-licenses.json"

# Packages whose nuspec carries no license expression, with the license their license URL names.
declare -A by_url=(
  ["https://github.com/dotnet/corefx/blob/master/LICENSE.TXT"]="MIT"
  ["https://github.com/dotnet/standard/blob/master/LICENSE.TXT"]="MIT"
  ["https://raw.githubusercontent.com/dotnet/corefx/master/LICENSE.TXT"]="MIT"
  ["https://dotnet.microsoft.com/en-us/dotnet_library_license.htm"]="MS-NETLIB"
  ["https://raw.githubusercontent.com/xunit/xunit/master/license.txt"]="Apache-2.0"
  ["https://licenses.nuget.org/MIT"]="MIT"
  ["https://licenses.nuget.org/Apache-2.0"]="Apache-2.0"
)

is_allowed() { grep -q "\"$1\"" "$allowed"; }

status=0
total=0
for package in "$dir"/*.nupkg; do
  [ -e "$package" ] || { echo "no packages in $dir" >&2; exit 2; }
  total=$((total + 1))
  nuspec="$(unzip -p "$package" '*.nuspec')"
  license="$(printf '%s' "$nuspec" | tr -d '\r' | grep -o '<license type="expression">[^<]*</license>' | sed -e 's/<[^>]*>//g' | head -n 1 || true)"
  if [ -z "$license" ]; then
    url="$(printf '%s' "$nuspec" | tr -d '\r' | grep -o '<licenseUrl>[^<]*</licenseUrl>' | sed -e 's/<[^>]*>//g' | head -n 1 || true)"
    license="${by_url[$url]:-UNKNOWN ($url)}"
  fi
  name="$(basename "$package" .nupkg)"
  if is_allowed "$license"; then
    printf '%-70s %s\n' "$name" "$license"
  else
    printf '%-70s %s   <-- not allowed\n' "$name" "$license"
    status=1
  fi
done

echo "$total packages checked"
exit "$status"
