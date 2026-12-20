#!/bin/bash
# Run from regions/ with the extracted flag-icons 7.3.2 package directory as argument.
set -eu
d=$(mktemp -d)
trap 'rm -rf "$d"' EXIT
while read -r code labels; do
 inkscape "$1/flags/4x3/${code,,}.svg" --export-width=104 --export-filename="$d/$code.png" >/dev/null
 echo "$code $labels $(base64 -w0 "$d/$code.png")"
done <labels.txt >flags.txt
