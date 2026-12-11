#!/usr/bin/env bash
# Builds the offline NuGet feed: restores every project of the solution from the public NuGet source into an isolated
# package cache and copies each package that was used into offline/packages. Run it once on a machine with network
# access; the feed then travels with the source archive (offline/ is not in git).
#
# Usage: scripts/pack-offline.sh [source-url]     (default source: https://api.nuget.org/v3/index.json)
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root"
source_url="${1:-https://api.nuget.org/v3/index.json}"

cache="$(mktemp -d)"
trap 'rm -rf "$cache"' EXIT
export NUGET_PACKAGES="$cache"

rm -rf offline/packages
mkdir -p offline/packages

# --source on the command line replaces the sources of NuGet.config (the repository config lists only the offline feed).
dotnet restore MedievalWarfare.sln --source "$source_url" --verbosity minimal
# Packages that the next milestones need (tools/offline is not part of the solution).
dotnet restore tools/offline/OfflineExtras.csproj --source "$source_url" --verbosity minimal

count=0
while IFS= read -r -d '' package; do
  cp "$package" offline/packages/
  count=$((count + 1))
done < <(find "$cache" -name '*.nupkg' -print0)

echo "offline/packages: $count packages"
