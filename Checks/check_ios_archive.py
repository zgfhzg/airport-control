"""Check an exported iOS .app or Xcode .xcarchive without contacting Apple."""

import argparse
from pathlib import Path
import platform
import plistlib
import re
import subprocess

ORIENTATIONS = {"UIInterfaceOrientationLandscapeLeft", "UIInterfaceOrientationLandscapeRight"}
PERMISSIONS = (
    "Location", "Contacts", "Camera", "Microphone", "PhotoLibrary", "Bluetooth",
    "LocalNetwork", "UserTracking", "Motion", "Health", "Calendars", "FaceID",
    "NearbyInteraction", "SpeechRecognition", "UserNotifications",
)
SDK_PATTERN = re.compile(r"[0-9]+(?:\.[0-9]+){0,2}")


def sdk_version(value):
    if not SDK_PATTERN.fullmatch(value):
        raise ValueError(f"Invalid SDK version: {value!r}")
    parts = tuple(map(int, value.split(".")))
    return parts + (0,) * (3 - len(parts))


def app_path(path):
    if path.suffix == ".xcarchive":
        apps = sorted((path / "Products/Applications").glob("*.app"))
        if len(apps) != 1:
            raise ValueError(f"Expected one app in the archive, found {len(apps)}")
        return apps[0]
    if path.suffix == ".app" and path.is_dir():
        return path
    raise ValueError("Supply an existing .xcarchive or .app directory")


def read_plist(path):
    with path.open("rb") as stream:
        return plistlib.load(stream)


def audit(app, bundle_id, version, build, minimum):
    info = read_plist(app / "Info.plist")
    errors = []

    def check(condition, description):
        if not condition:
            errors.append(description)

    for key, expected in (
        ("CFBundleIdentifier", bundle_id), ("CFBundleShortVersionString", version),
        ("CFBundleVersion", build),
    ):
        check(info.get(key) == expected, f"{key}: expected {expected}, got {info.get(key)}")
    check(bool(info.get("CFBundleDisplayName")), "App display name is missing")
    check(info.get("UIDeviceFamily") == [1], "Expected iPhone-only device family")
    check(set(info.get("UISupportedInterfaceOrientations", [])) == ORIENTATIONS,
          "Expected exactly the two landscape orientations")
    check(info.get("CFBundleSupportedPlatforms") == ["iPhoneOS"], "Expected an iPhoneOS device build")
    storyboard = info.get("UILaunchStoryboardName")
    if isinstance(storyboard, str) and storyboard:
        check(any(app.rglob(Path(storyboard).stem + ".storyboardc")), "Launch storyboard not found in app")
    else:
        check(bool(info.get("UILaunchScreen")), "Native launch screen configuration missing")
    check(bool(info.get("CFBundleIcons")) or bool(info.get("CFBundleIconName")), "Icon metadata missing")
    check((app / "Assets.car").exists() or any(app.glob("AppIcon*.png")), "Packaged icon assets missing")
    check(not info.get("UIBackgroundModes"), f"Review background modes: {info.get('UIBackgroundModes')}")

    for key in info:
        if key.startswith("NS") and key.endswith("UsageDescription") and any(name in key for name in PERMISSIONS):
            errors.append(f"Review unexpected permission declaration: {key}")
    sdk = info.get("DTSDKName", "").removeprefix("iphoneos")
    if SDK_PATTERN.fullmatch(sdk):
        if minimum:
            check(sdk_version(sdk) >= sdk_version(minimum), f"Built SDK {sdk} is below {minimum}")
    else:
        errors.append(f"Could not determine device SDK from DTSDKName: {info.get('DTSDKName')}")

    root = app / "PrivacyInfo.xcprivacy"
    check(root.is_file(), "Application privacy manifest missing")
    for manifest in sorted(app.rglob("PrivacyInfo.xcprivacy")):
        data = read_plist(manifest)
        print(f"Manifest {manifest.relative_to(app)}: "
              f"collected={data.get('NSPrivacyCollectedDataTypes', [])}; "
              f"required reasons={data.get('NSPrivacyAccessedAPITypes', [])}")
        check(not data.get("NSPrivacyTracking") and not data.get("NSPrivacyTrackingDomains"),
              f"Review tracking declaration in {manifest.relative_to(app)}")
        if manifest == root:
            valid_reason = any(
                api.get("NSPrivacyAccessedAPIType") == "NSPrivacyAccessedAPICategoryUserDefaults" and
                "CA92.1" in api.get("NSPrivacyAccessedAPITypeReasons", [])
                for api in data.get("NSPrivacyAccessedAPITypes", [])
            )
            check(valid_reason, "Application UserDefaults declaration CA92.1 missing")

    executable = info.get("CFBundleExecutable", "")
    binary = app / executable
    check(bool(executable) and binary.is_file(), "App executable missing")
    if platform.system() == "Darwin" and executable and binary.is_file():
        arch = subprocess.run(["/usr/bin/xcrun", "lipo", "-archs", str(binary)], capture_output=True, text=True)
        check(arch.returncode == 0 and arch.stdout.strip() == "arm64", "Expected arm64-only app executable")
    else:
        print("Mach-O architecture check requires macOS and Xcode tools.")

    print(f"App SDK: {sdk or '(unknown)'}, deployment target: {info.get('MinimumOSVersion')}, "
          f"Xcode build: {info.get('DTXcodeBuild')}")
    return errors


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("path", type=Path)
    parser.add_argument("--bundle-id", required=True)
    parser.add_argument("--version", required=True)
    parser.add_argument("--build", required=True)
    parser.add_argument("--minimum-sdk", help="From Apple's current official submission requirement")
    args = parser.parse_args()

    try:
        errors = audit(app_path(args.path), args.bundle_id, args.version, args.build, args.minimum_sdk)
    except (OSError, ValueError, TypeError, AttributeError) as error:
        parser.exit(1, f"Invalid or unreadable archive: {error}\n")
    if errors:
        for error in errors:
            print(f"ERROR {error}")
        return 1
    print("Archive metadata checks passed. Review SDK manifests, signing and App Store Connect separately.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
