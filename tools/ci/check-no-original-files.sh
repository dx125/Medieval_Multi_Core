#!/usr/bin/env bash
# Guard: fails when the repository holds files that must never be committed to it: binary media, fonts, archives,
# executables and libraries, or any file larger than a limit. The repository is source code and text data only; every
# game number in it is synthetic.
#
# Usage:
#   tools/ci/check-no-original-files.sh                 # every tracked file of the working tree
#   tools/ci/check-no-original-files.sh --range A..B    # additionally every blob added or modified by a commit in A..B
#   tools/ci/check-no-original-files.sh --range B       # every commit reachable from B
#
# The offline NuGet feed (offline/packages/*.nupkg) is the one exception: it holds third-party build dependencies, not
# game files, and its licences are checked by scripts/check-licenses.sh.
#
# Environment: MW_MAX_FILE_BYTES (default 1048576) is the size limit of a single file.
set -euo pipefail

range=""
while [ $# -gt 0 ]; do
  case "$1" in
    --range)
      [ $# -ge 2 ] || { echo "usage: $0 [--range <rev-range>]" >&2; exit 2; }
      range="$2"
      shift 2
      ;;
    *)
      echo "usage: $0 [--range <rev-range>]" >&2
      exit 2
      ;;
  esac
done

cd "$(git rev-parse --show-toplevel)"
limit="${MW_MAX_FILE_BYTES:-1048576}"
status=0

# Extensions of files that are not source: images, audio, video, fonts, archives, executables, libraries, documents.
denied='png|jpg|jpeg|gif|bmp|ico|tga|tif|tiff|psd|webp|svg|wav|ogg|mp3|flac|mid|midi|sf2|sf3|mp4|avi|mov|mkv|ttf|otf|woff|woff2|zip|7z|rar|tar|gz|tgz|bz2|xz|jar|nupkg|dll|exe|so|dylib|pdb|bin|dat|pak|pdf|doc|docx|xls|xlsx|iso'

fail() {
  echo "ERROR: $1" >&2
  status=1
}

check_path() {
  local where="$1" path="$2" size="$3" ext
  ext="${path##*.}"
  ext="$(printf '%s' "$ext" | tr 'A-Z' 'a-z')"
  # The offline NuGet feed is allowed, whatever the size of a package.
  case "$path" in
    offline/packages/*.nupkg) return 0 ;;
  esac
  if [ "$ext" != "$path" ] && printf '%s' "$ext" | grep -Eq "^(${denied})$"; then
    fail "$where: '$path' has the extension .$ext, which is not allowed in this repository."
  fi
  if [ "$size" -gt "$limit" ]; then
    fail "$where: '$path' is $size bytes, more than the limit of $limit."
  fi
}

checked=0
while IFS= read -r -d '' path; do
  [ -f "$path" ] || continue
  size=$(wc -c < "$path" | tr -d ' ')
  check_path "working tree" "$path" "$size"
  checked=$((checked + 1))
done < <(git ls-files -z)

if [ -n "$range" ]; then
  while IFS= read -r commit; do
    while IFS= read -r -d '' entry; do
      # entry: "<mode> <type> <object>\t<path>"
      meta="${entry%%$'\t'*}"
      path="${entry#*$'\t'}"
      object="$(printf '%s' "$meta" | awk '{print $3}')"
      size=$(git cat-file -s "$object")
      check_path "commit ${commit:0:10}" "$path" "$size"
      checked=$((checked + 1))
    done < <(git ls-tree -r -z "$commit")
  done < <(git rev-list "$range")
fi

if [ "$status" -eq 0 ]; then
  echo "OK: $checked paths checked, none is a binary file or above the size limit."
fi
exit "$status"
