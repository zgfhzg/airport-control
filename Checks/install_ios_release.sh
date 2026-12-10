#!/bin/bash
set -euo pipefail

export PATH="/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:$PATH"
export DEVELOPER_DIR="${DEVELOPER_DIR:-/Applications/Xcode.app/Contents/Developer}"
export GH_PROMPT_DISABLED=1

repo=zgfhzg/airport-control
bundle=com.airportflow.dev.seokhyun
work=$(mktemp -d "${TMPDIR:-/tmp}/airportflow-install.XXXXXXXX")
trap 'rm -rf -- "$work"' EXIT

xcrun devicectl list devices --timeout 10 --json-output "$work/devices.json" >/dev/null
signing=$(python3 - "$work" "$bundle" <<'PY'
import datetime
import hashlib
import json
import pathlib
import plistlib
import re
import subprocess
import sys

work = pathlib.Path(sys.argv[1])
bundle = sys.argv[2]
devices = json.loads((work / "devices.json").read_text())["result"]["devices"]
phones = [device for device in devices
          if device["hardwareProperties"].get("platform") == "iOS"
          and device["hardwareProperties"].get("reality") == "physical"
          and device["connectionProperties"].get("pairingState") == "paired"
          and device["connectionProperties"].get("tunnelState") in ("connected", "disconnected")
          and device["deviceProperties"].get("developerModeStatus") == "enabled"]
if len(phones) != 1:
    sys.exit("Connect exactly one unlocked, paired iPhone with Developer Mode enabled. Use USB or the same Wi-Fi network as your Mac.")
phone = phones[0]
udid = phone["hardwareProperties"]["udid"]

identities = subprocess.check_output(["security", "find-identity", "-v", "-p", "codesigning"], text=True)
valid_certificates = set(re.findall(r"^\s*\d+\) ([A-Fa-f0-9]{40}) ", identities, re.MULTILINE))
series = (pathlib.Path.home() / "Library/Developer/Xcode/UserData/Provisioning Profiles",
          pathlib.Path.home() / "Library/MobileDevice/Provisioning Profiles")
matches = []
now = datetime.datetime.now(datetime.timezone.utc).replace(tzinfo=None)
for directory in series:
    for profile in directory.glob("*.mobileprovision"):
        decoded = subprocess.run(["security", "cms", "-D", "-i", str(profile)],
                                 capture_output=True, check=False)
        if decoded.returncode:
            continue
        info = plistlib.loads(decoded.stdout)
        entitlement = info.get("Entitlements", {})
        identifier = entitlement.get("application-identifier", "")
        if (identifier.partition(".")[2] != bundle or not entitlement.get("get-task-allow")
                or udid not in info.get("ProvisionedDevices", []) or info["ExpirationDate"] <= now):
            continue
        for certificate in info.get("DeveloperCertificates", []):
            fingerprint = hashlib.sha1(certificate).hexdigest().upper()
            if fingerprint in valid_certificates:
                matches.append((info["ExpirationDate"], profile, fingerprint, entitlement))
if not matches:
    sys.exit("No valid local development profile and certificate for this iPhone. Run the project once in Xcode to renew them.")

_, profile, fingerprint, entitlement = max(matches, key=lambda match: match[0])
identifier = entitlement["application-identifier"]
app_entitlements = {
    "application-identifier": identifier,
    "com.apple.developer.team-identifier": entitlement["com.apple.developer.team-identifier"],
    "get-task-allow": True,
    "keychain-access-groups": [identifier] if any(
        group == identifier or (group.endswith("*") and identifier.startswith(group[:-1]))
        for group in entitlement.get("keychain-access-groups", [])
    ) else [],
}
if not app_entitlements["keychain-access-groups"]:
    del app_entitlements["keychain-access-groups"]
(work / "entitlements.plist").write_bytes(plistlib.dumps(app_entitlements))
print(phone["identifier"], fingerprint, profile, sep="\t")
PY
)
IFS=$'\t' read -r device identity profile <<< "$signing"

tag="${1:-$(gh release view --repo "$repo" --json tagName --jq .tagName)}"
if [[ ! "$tag" =~ ^ios-[0-9a-f]{12}$ ]]; then
    printf 'Expected an Airport Flow iOS release tag.\n' >&2
    exit 1
fi
printf 'Installing Airport Flow release %s.\n' "$tag"
asset="AirportFlow-iOS-${tag#ios-}-unsigned.ipa"
gh release download "$tag" --repo "$repo" --dir "$work" --pattern "$asset" --pattern "$asset.sha256"
read -r expected _ < "$work/$asset.sha256"
actual=$(shasum -a 256 "$work/$asset" | awk '{print $1}')
if [ "$expected" != "$actual" ]; then
    printf 'The downloaded package failed its SHA-256 check.\n' >&2
    exit 1
fi

python3 - "$work/$asset" <<'PY'
from pathlib import PurePosixPath
from stat import S_ISLNK
from sys import argv
from zipfile import ZipFile

with ZipFile(argv[1]) as archive:
    for info in archive.infolist():
        path = PurePosixPath(info.filename)
        if (path.is_absolute() or ".." in path.parts or not path.parts
                or path.parts[0] != "Payload" or S_ISLNK(info.external_attr >> 16)):
            raise SystemExit(f"Unexpected entry in iOS package: {info.filename}")
PY
ditto -x -k "$work/$asset" "$work"
app="$work/Payload/AIRPORTFLOW.app"
if [ "$(/usr/libexec/PlistBuddy -c 'Print CFBundleIdentifier' "$app/Info.plist")" != "$bundle" ]; then
    printf 'The package has an unexpected bundle identifier.\n' >&2
    exit 1
fi
cp "$profile" "$app/embedded.mobileprovision"
for item in "$app"/Frameworks/*.framework "$app"/Frameworks/*.dylib; do
    if [ -e "$item" ]; then
        codesign --force --sign "$identity" "$item"
    fi
done
codesign --force --sign "$identity" --entitlements "$work/entitlements.plist" \
    --generate-entitlement-der "$app"
codesign --verify --deep --strict "$app"
xcrun devicectl device install app --device "$device" --timeout 60 "$app"
xcrun devicectl device process launch --device "$device" --timeout 15 --terminate-existing "$bundle"
