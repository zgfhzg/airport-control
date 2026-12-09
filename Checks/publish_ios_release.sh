#!/bin/bash
set -euo pipefail

export PATH="/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:$PATH"
export DEVELOPER_DIR="${DEVELOPER_DIR:-/Applications/Xcode.app/Contents/Developer}"
export GH_PROMPT_DISABLED=1 GIT_TERMINAL_PROMPT=0

repo=zgfhzg/airport-control
state="${AIRPORT_FLOW_RELEASE_STATE:-$HOME/Library/Caches/AirportFlowRelease}"
mirror="$state/source.git"
mkdir -p "$state"

if [ "${AIRPORT_FLOW_RELEASE_LOCKED:-0}" != 1 ]; then
    exec /usr/bin/lockf -k -t 0 "$state/publish.lock" /usr/bin/env \
        AIRPORT_FLOW_RELEASE_LOCKED=1 /bin/bash "$0" "$@"
fi
work=
trap 'if [ -n "$work" ]; then rm -rf -- "$work"; fi' EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

if [ ! -f "$mirror/HEAD" ]; then
    git init --bare --quiet "$mirror"
    git -C "$mirror" remote add origin "https://github.com/$repo.git"
fi
git -C "$mirror" fetch --quiet --no-tags origin refs/heads/main:refs/remotes/origin/main
revision=$(git -C "$mirror" rev-parse refs/remotes/origin/main)
short=$(git -C "$mirror" rev-parse --short=12 "$revision")
tag="ios-$short"

record_release() {
    printf '%s\n' "$revision" > "$state/last-release.tmp"
    mv "$state/last-release.tmp" "$state/last-release"
}

if [ -r "$state/last-release" ]; then
    previous=$(cat "$state/last-release")
    if git -C "$mirror" diff --quiet "$previous" "$revision" -- Assets Packages ProjectSettings; then
        exit 0
    fi
fi

release_status=$(gh release view "$tag" --repo "$repo" --json isDraft --jq .isDraft 2>/dev/null || true)
if [ "$release_status" = false ]; then
    record_release
    exit 0
fi

work=$(mktemp -d "$state/build.XXXXXXXX")
project="$work/project"
xcode_project="$work/xcode"
archive="$work/AirportFlow.xcarchive"
log="$state/build.log"
mkdir -p "$project"
git -C "$mirror" archive "$revision" | tar -xf - -C "$project"
version=$(awk '$1 == "m_EditorVersion:" { print $2 }' "$project/ProjectSettings/ProjectVersion.txt")
if [[ ! "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+f[0-9]+$ ]]; then
    printf 'Unknown Unity version: %s\n' "$version" >&2
    exit 1
fi
editor="/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity"
if [ ! -x "$editor" ]; then
    printf 'Install Unity %s and its iOS Build Support.\n' "$version" >&2
    exit 1
fi

printf 'Building %s with Unity %s. Log: %s\n' "$revision" "$version" "$log"
AIRPORT_FLOW_IOS_OUTPUT="$xcode_project" "$editor" -batchmode -quit -buildTarget iOS \
    -projectPath "$project" -executeMethod AirportFlow.Editor.AirportFlowSetup.ExportIos \
    -logFile "$log"
xcodebuild -project "$xcode_project/Unity-iPhone.xcodeproj" -scheme Unity-iPhone \
    -configuration Release -destination 'generic/platform=iOS' -jobs 8 \
    -derivedDataPath "$work/derived" -archivePath "$archive" CODE_SIGNING_ALLOWED=NO archive >> "$log" 2>&1

app="$archive/Products/Applications/AIRPORTFLOW.app"
info="$app/Info.plist"
bundle=$(/usr/libexec/PlistBuddy -c 'Print CFBundleIdentifier' "$info")
marketing_version=$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$info")
build_number=$(/usr/libexec/PlistBuddy -c 'Print CFBundleVersion' "$info")
python3 "$project/Checks/check_ios_archive.py" "$archive" \
    --bundle-id "$bundle" --version "$marketing_version" --build "$build_number" >> "$log"
/usr/libexec/PlistBuddy -c 'Print UIApplicationSceneManifest' "$info" >> "$log"
if [ -n "$(find "$app" -name '*.mobileprovision' -print -quit)" ]; then
    printf 'Refusing to publish a package containing a provisioning profile.\n' >&2
    exit 1
fi

asset="AirportFlow-iOS-$short-unsigned.ipa"
mkdir "$work/Payload"
mv "$app" "$work/Payload/"
(cd "$work" && /usr/bin/zip -qry "$asset" Payload && shasum -a 256 "$asset" > "$asset.sha256")
notes=$(printf 'Source: %s\n\nUnsigned iPhone build. Apply an Apple development signature on your Mac before installing.\n' "$revision")
if [ "$release_status" = true ]; then
    gh release upload "$tag" "$work/$asset" "$work/$asset.sha256" --repo "$repo" --clobber
    gh release edit "$tag" --repo "$repo" --draft=false --latest
else
    gh release create "$tag" "$work/$asset" "$work/$asset.sha256" --repo "$repo" --target "$revision" \
        --title "Airport Flow iOS $marketing_version ($short)" --notes "$notes" --latest
fi
record_release
