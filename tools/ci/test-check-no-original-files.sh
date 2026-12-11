#!/usr/bin/env bash
# Regression tests for tools/ci/check-no-original-files.sh, run against throw-away git repositories.
# Usage: tools/ci/test-check-no-original-files.sh   (exit code 0 = all cases pass)
set -uo pipefail

guard="$(cd "$(dirname "$0")" && pwd)/check-no-original-files.sh"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
failures=0

new_repo() {
  repo="$work/repo-$RANDOM"
  mkdir -p "$repo"
  git -C "$repo" init -q
  git -C "$repo" config user.email test@example.com
  git -C "$repo" config user.name test
}

expect() {
  local want="$1" what="$2"
  shift 2
  (cd "$repo" && bash "$guard" "$@" >/dev/null 2>&1)
  local got=$?
  if [ "$got" -ne "$want" ]; then
    echo "FAIL: $what (exit $got, wanted $want)"
    failures=$((failures + 1))
  else
    echo "ok:   $what"
  fi
}

new_repo
printf 'int x;\n' > "$repo/code.cs"
git -C "$repo" add -A && git -C "$repo" commit -q -m text
expect 0 "a text-only repository passes"

printf 'not really an image' > "$repo/picture.PNG"
git -C "$repo" add -A && git -C "$repo" commit -q -m image
expect 1 "an image is refused, whatever the letter case of its extension"

git -C "$repo" rm -q -f picture.PNG && git -C "$repo" commit -q -m remove
expect 0 "the working tree passes once the image is removed"
expect 1 "the history still holds the image" --range HEAD

new_repo
head -c 2000000 /dev/zero | tr '\0' 'a' > "$repo/big.txt"
git -C "$repo" add -A && git -C "$repo" commit -q -m big
expect 1 "a file above the size limit is refused"

new_repo
mkdir -p "$repo/offline/packages"
head -c 2000000 /dev/zero | tr '\0' 'a' > "$repo/offline/packages/some.package.1.0.0.nupkg"
git -C "$repo" add -A && git -C "$repo" commit -q -m feed
expect 0 "a package of the offline NuGet feed is allowed, whatever its size"
head -c 100 /dev/zero | tr '\0' 'a' > "$repo/other.nupkg"
git -C "$repo" add -A && git -C "$repo" commit -q -m stray
expect 1 "a package outside the offline feed is refused"

[ "$failures" -eq 0 ] && echo "all cases pass" || echo "$failures case(s) failed"
exit "$failures"
