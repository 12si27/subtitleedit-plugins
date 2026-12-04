#!/usr/bin/env bash
set -euo pipefail

rid=${1:?Usage: prepare-kiwi.sh <rid> <output-directory>}
destination=${2:?Usage: prepare-kiwi.sh <rid> <output-directory>}
project_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
version=$(sed -nE 's/^[[:space:]]*internal const string Version = "([0-9]+\.[0-9]+\.[0-9]+)";[[:space:]]*$/\1/p' "$project_dir/Kiwi.cs")
if [[ ! $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
  echo "Unable to read the pinned Kiwi version from Kiwi.cs." >&2
  exit 1
fi
release="https://github.com/bab2min/Kiwi/releases/download/v$version"
model="kiwi_model_v${version}_base.tgz"
model_checksum=50d163e1af817444ef21f7ec5ea07ef69fb347282d57a6b49260f2039d4dc346

case "$rid" in
  linux-x64)
    library="kiwi_lnx_x86_64_v$version.tgz"
    checksum=534f3b507784ea0f2c26884a13c22f2bfa573f86b6c20b9856feb9050a88f47a
    archive_entry="lib/libkiwi.so.$version"
    library_name=libkiwi.so
    ;;
  win-x64)
    library="kiwi_win_x64_v$version.zip"
    checksum=857576c5e8492ec66f8327e35572b20f286b092a8e760fe780ace1a99afc3b30
    archive_entry=lib/kiwi.dll
    library_name=kiwi.dll
    ;;
  osx-arm64)
    library="kiwi_mac_arm64_v$version.tgz"
    checksum=510680643980c4af94bee57151020b6373a098bac809084e7cb26080fc5bd9b9
    archive_entry="lib/libkiwi.$version.dylib"
    library_name=libkiwi.dylib
    ;;
  osx-x64)
    library="kiwi_mac_x86_64_v$version.tgz"
    checksum=9042ea4ca99bbb57c8bd3574b2cb1542958734e1f1de8ff8fe6a6ad05e5f077a
    archive_entry="lib/libkiwi.$version.dylib"
    library_name=libkiwi.dylib
    ;;
  *)
    echo "No pinned Kiwi library for $rid." >&2
    exit 1
    ;;
esac

mkdir -p "$destination/licenses"
destination=$(cd -- "$destination" && pwd)
work_dir=$(mktemp -d)
trap 'rm -rf -- "$work_dir"' EXIT
cd "$work_dir"

curl --fail --silent --show-error --location --retry 3 --output "$library" "$release/$library"
curl --fail --silent --show-error --location --retry 3 --output "$model" "$release/$model"
shasum -a 256 --check <<EOF
$checksum  $library
$model_checksum  $model
EOF

if [[ "$library" == *.zip ]]; then
  unzip -p "$library" "$archive_entry" > "$library_name"
else
  tar -xOzf "$library" "$archive_entry" > "$library_name"
fi
test -s "$library_name"
tar -xzf "$model" -C "$destination"
cp "$library_name" "$destination/"
cp -R "$project_dir/kiwi-licenses/." "$destination/licenses/"
