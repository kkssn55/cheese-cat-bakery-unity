#!/usr/bin/env bash
# Recheck published archives without restarting Unity or collecting new frames.
set -euo pipefail
runs="${1:?Pass the CI run and the iOS launch run, separated by a comma}"
out="${2:?New output directory for the pair}"
if [[ ! "$runs" =~ ^([1-9][0-9]*),([1-9][0-9]*)$ ]]; then
    echo "Expected two numeric run ids" >&2
    exit 1
fi
desktop=${BASH_REMATCH[1]}
mobile=${BASH_REMATCH[2]}
gallery=${3:-ios-interface}
case "$gallery" in
    ios-interface) size=2622x1206 ;;
    ios-tablet-interface) size=2360x1640 ;;
    *) echo "Unknown iOS gallery" >&2; exit 1 ;;
esac
repo="repos/${GITHUB_REPOSITORY:?}"
mkdir "$out"
mkdir "$out/report"

download() {
    local run=$1 workflow=$2 name=$3 parts=$4 metadata sha path manifest id digest size
    metadata=$(gh api "$repo/actions/runs/$run" --jq '[.head_sha, .path] | @tsv')
    IFS=$'\t' read -r sha path <<< "$metadata"
    if [[ "$path" != ".github/workflows/$workflow.yml" || ! "$sha" =~ ^[0-9a-f]{40}$ ]]; then
        echo "Unexpected capture source for $name" >&2
        exit 1
    fi
    # Both runs must actually have built the same commit.
    if [[ -n "${source_commit:-}" && "$sha" != "$source_commit" ]]; then
        echo "The two captures were built from different commits" >&2
        exit 1
    fi
    source_commit=$sha
    manifest=$(gh api "$repo/actions/runs/$run/artifacts?per_page=100" \
        --jq ".artifacts[] | select(.name == \"$name\" and .expired == false) | [.id, .digest, .size_in_bytes] | @tsv")
    [[ "$manifest" != *$'\n'* ]]
    IFS=$'\t' read -r id digest size <<< "$manifest"
    [[ "$id" =~ ^[0-9]+$ && "$digest" =~ ^sha256:[0-9a-f]{64}$ && "$size" =~ ^[1-9][0-9]{0,9}$ ]]
    (( size <= parts * 419430400 ))
    printf '%s\t%s\t%s\t%s\t%s\n' "$run" "$sha" "$id" "$name" "$size" >> "$out/report/sources.tsv"
    printf '%s  %s.zip\n' "${digest#sha256:}" "$name" >> "$out/report/archives.sha256"
    gh api "$repo/actions/artifacts/$id/zip" > "$out/$name.zip"
    test "$(stat -c %s "$out/$name.zip")" = "$size"
    split --numeric-suffixes=1 -a 1 -n "$parts" "$out/$name.zip" "$out/$name.zip."
}

printf 'run\tcommit\tartifact\tname\tbytes\n' > "$out/report/sources.tsv"
download "$desktop" ci reference-interface 2
download "$mobile" ios-launch "$gallery" 3
(
    cd "$out"
    sha256sum -c report/archives.sha256
    sha256sum *.zip.? > report/parts.sha256
    for file in reference-interface.zip "$gallery.zip"; do
        cat "$file".? | cmp "$file" -
    done
)
python3 Tools/CI/compare_interface.py "$out/reference-interface.zip" "$out/$gallery.zip" "$out/report/metrics.tsv" --phone-size "$size"
