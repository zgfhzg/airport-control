#!/bin/bash
set -euo pipefail

if [[ "$(uname -s)" != Darwin ]]; then
    echo "A Mac with Unity iOS Build Support and Xcode is required." >&2
    exit 1
fi
if [[ ${1:-} == --help || $# != 2 || ! ${1:-} =~ ^[A-Z0-9]{10}$ || ! ${2:-} =~ ^[1-9][0-9]*$ ]]; then
    echo "Usage: bash Checks/archive_ios_testflight.sh APPLE_TEAM_ID BUILD_NUMBER" >&2
    exit 2
fi

team=$1
build_number=$2
project=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
revision=$(git -C "$project" rev-parse HEAD)
output_base="$project/Builds/TestFlight"
mkdir -p "$output_base"
output=$(mktemp -d "$output_base/build-$build_number.XXXXXXXX")
source_dir="$output/Source"
xcode_project="$output/Xcode"
archive="$output/AirportFlow.xcarchive"
log="$output/build.log"
mkdir -p "$source_dir"
# Export from a specific commit so local signing settings and Unity caches stay private.
git -C "$project" archive "$revision" | tar -xf - -C "$source_dir"

version=$(awk '$1 == "m_EditorVersion:" { print $2 }' "$source_dir/ProjectSettings/ProjectVersion.txt")
editor="/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity"
if [[ ! -x "$editor" ]]; then
    printf 'Install Unity %s and iOS Build Support.\n' "$version" >&2
    exit 1
fi

printf 'Archiving commit %s. Log: %s\n' "$revision" "$log"
AIRPORT_FLOW_IOS_OUTPUT="$xcode_project" AIRPORT_FLOW_IOS_BUILD_NUMBER="$build_number" \
    "$editor" -batchmode -quit -buildTarget iOS -projectPath "$source_dir" \
    -executeMethod AirportFlow.Editor.AirportFlowSetup.ExportIos -logFile "$log"
xcodebuild -project "$xcode_project/Unity-iPhone.xcodeproj" -scheme Unity-iPhone \
    -configuration Release -destination 'generic/platform=iOS' \
    -archivePath "$archive" -derivedDataPath "$output/DerivedData" \
    -allowProvisioningUpdates CODE_SIGN_STYLE=Automatic DEVELOPMENT_TEAM="$team" archive >> "$log" 2>&1

info="$archive/Products/Applications/AIRPORTFLOW.app/Info.plist"
marketing_version=$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$info")
sdk_flags=()
if [[ -n ${AIRPORT_FLOW_IOS_MIN_SDK:-} ]]; then
    sdk_flags=(--minimum-sdk "$AIRPORT_FLOW_IOS_MIN_SDK")
fi
check_args=("$archive" --bundle-id com.airportflow.dev.seokhyun --version "$marketing_version" --build "$build_number")
if [[ ${#sdk_flags[@]} -gt 0 ]]; then
    check_args+=("${sdk_flags[@]}")
fi
python3 "$source_dir/Checks/check_ios_archive.py" "${check_args[@]}"
/usr/libexec/PlistBuddy -c 'Print UIApplicationSceneManifest' "$info" >> "$log"
printf '\nArchive ready for Xcode Organizer: %s\n' "$archive"
