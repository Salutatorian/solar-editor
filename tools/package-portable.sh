#!/usr/bin/env bash
# Run on the target platform: bash tools/package-portable.sh linux-x64 [1.2.3]
set -euo pipefail
cd "$(dirname "$0")/.."
project=Portable/SolarEditor.Portable.csproj
rid=${1:?Choose linux-x64, osx-x64 or osx-arm64}
case "$(uname -s):$(uname -m):$rid" in
  Linux:x86_64:linux-x64) asset=SolarEditor-Linux-x64.tar.gz ;;
  Darwin:x86_64:osx-x64) asset=SolarEditor-macOS-Intel.zip ;;
  Darwin:arm64:osx-arm64) asset=SolarEditor-macOS-AppleSilicon.zip ;;
  *) echo "Build and smoke-test $rid on a matching native host." >&2; exit 1 ;;
esac

version=${2:-}
if [[ -z "$version" ]]; then
  version=$(DOTNET_NOLOGO=1 dotnet msbuild "$project" -nologo -getProperty:Version)
fi
if ! [[ $version =~ ^(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})$ ]]; then
  echo 'Version must be MAJOR.MINOR.PATCH.' >&2
  exit 1
fi

stage=$(mktemp -d "${TMPDIR:-/tmp}/solar-editor.XXXXXXXX")
trap 'rm -rf -- "$stage"' EXIT
mkdir "$stage/test"
dotnet publish "$project" -c Release -r "$rid" --self-contained true \
  -p:Version="$version" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:PublishTrimmed=false -p:DebugType=None -o "$stage/publish"

# Keep editable sample files beside the Linux executable or in the app's Resources.
if [[ $rid == linux-x64 ]]; then
  root="$stage/SolarEditor"
  bin="$root"
  resources="$root"
else
  root="$stage/Solar Editor.app"
  bin="$root/Contents/MacOS"
  resources="$root/Contents/Resources"
fi
mkdir -p "$bin" "$resources"
install -m 755 "$stage/publish/SolarEditor" "$bin/SolarEditor"
cp -R Examples docs "$resources/"
cp DAY-TEST.md HOUSE-PANEL.md TRACE-POWER.md SHADE-MAP.md "$resources/"
cp README.md CHANGELOG.md WINDOWS.md CONTRIBUTING.md REFERENCES.md MOUNT-FIT.md ROOF-REFERENCES.md COVERINGS.md CLAMPS.md EQUIPMENT.md INVERTERS.md STORAGE.md POWER.md RACKS.md APPLIANCES.md NOTICE.txt LICENSE Portable/THIRD-PARTY.txt "$resources/"

if [[ $rid == linux-x64 ]]; then
  cp docs/images/solar-editor.png "$root/SolarEditor.png"
  tar -czf "$stage/$asset" -C "$stage" SolarEditor
  tar -xzf "$stage/$asset" -C "$stage/test"
  exe="$stage/test/SolarEditor/SolarEditor"
else
  cp Artwork/SolarEditor.icns "$resources/SolarEditor.icns"
  cat > "$root/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleIdentifier</key><string>io.github.salutatorian.solar-editor</string>
  <key>CFBundleName</key><string>Solar Editor</string>
  <key>CFBundleDisplayName</key><string>Solar Editor</string>
  <key>CFBundleExecutable</key><string>SolarEditor</string>
  <key>CFBundleIconFile</key><string>SolarEditor.icns</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>$version</string>
  <key>CFBundleVersion</key><string>$version</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSPrincipalClass</key><string>NSApplication</string>
</dict>
</plist>
PLIST
  plutil -lint "$root/Contents/Info.plist"
  codesign --force --timestamp=none --sign - "$root"
  ditto -c -k --keepParent "$root" "$stage/$asset"
  ditto -x -k "$stage/$asset" "$stage/test"
  codesign --verify --strict --verbose=2 "$stage/test/Solar Editor.app"
  exe="$stage/test/Solar Editor.app/Contents/MacOS/SolarEditor"
fi

# Run both checks from the extracted distribution, away from the source tree.
(
  cd "$stage/test"
  "$exe" --check
  if [[ $rid == linux-x64 ]]; then
    xvfb-run -a -s '-screen 0 1600x1000x24' timeout -k 10 120 "$exe" --smoke
  else
    python3 -c 'import subprocess,sys; subprocess.run([sys.argv[1], "--smoke"], timeout=120, check=True)' "$exe"
  fi
)
mkdir -p dist
mv "$stage/$asset" "dist/$asset"
echo "Verified dist/$asset"
