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
model_checksum=2b32096ce9f48da6aaaf486db01ff46834e7e3dcb92f507879d35e3d2180a2dc

case "$rid" in
  linux-x64)
    library="kiwi_lnx_x86_64_v$version.tgz"
    checksum=8c192e59f0c9c9cead291acbdb5b78495a6f6a35f19d270abea161d26706a174
    archive_entry="lib/libkiwi.so.$version"
    library_name=libkiwi.so
    ;;
  win-x64)
    library="kiwi_win_x64_v$version.zip"
    checksum=f7f38f04dcba1b5192c7bcc16e9d948620d44e603e80d296db0a5b60dc756d85
    archive_entry=lib/kiwi.dll
    library_name=kiwi.dll
    ;;
  osx-arm64)
    library="kiwi_mac_arm64_v$version.tgz"
    checksum=969d20b34ba8706378f005cb3543f8183d5d0ed70cd35949c3dea09139c56272
    archive_entry="lib/libkiwi.$version.dylib"
    library_name=libkiwi.dylib
    ;;
  osx-x64)
    library="kiwi_mac_x86_64_v$version.tgz"
    checksum=698e3130f9925384dd730cfbda66b075ce1aa48d9db256a191a7a5f1f681f1f2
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
