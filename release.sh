#!/usr/bin/env bash
# Build a new game version and publish it to the website.
# Usage: ./release.sh "What changed in this version"
# Bumps the version code, builds the signed Quest APK with Godot,
# updates version.json and pushes to GitHub Pages.
set -euo pipefail
cd "$(dirname "$0")"
NOTES="${1:?give a short description of the change}"
G=/c/Users/josgh/android-build/godot/Godot_v4.8-stable_win64_console.exe
AAPT=/c/Users/josgh/android-build/sdk/build-tools/34.0.0/aapt.exe

OLD=$(grep -oE '"code": *[0-9]+' version.json | grep -oE '[0-9]+')
NEW=$((OLD + 1))
OLD_NAME=$(grep -oE '"name": *"[^"]+"' version.json | cut -d'"' -f4)
IFS=. read -r MA MI PA <<< "$OLD_NAME"
NAME="$MA.$MI.$((PA + 1))"

sed -i "s/^const VERSION_CODE := .*/const VERSION_CODE := $NEW  # keep in step with version\/code in export_presets.cfg/" godot-vr/main.gd
sed -i "s/^version\/code=.*/version\/code=$NEW/; s/^version\/name=.*/version\/name=\"$NAME\"/" godot-vr/export_presets.cfg

( cd godot-vr && "$G" --headless --path . --export-release Quest build/armswing-vr.apk > build/export.log 2>&1 )
if grep -q "SCRIPT ERROR" godot-vr/build/export.log; then grep -A2 "SCRIPT ERROR" godot-vr/build/export.log; exit 1; fi
"$AAPT" dump badging godot-vr/build/armswing-vr.apk | grep -q "versionCode='$NEW'" || { echo "build did not produce version $NEW"; exit 1; }

cp godot-vr/build/armswing-vr.apk armswing.apk
node -e "
const fs=require('fs');
let h=[];try{h=JSON.parse(fs.readFileSync('version.json')).history||[]}catch(e){}
h.unshift({name:'$NAME',notes:process.argv[1]});
fs.writeFileSync('version.json',JSON.stringify({code:$NEW,name:'$NAME',apk:'https://ackp8781.github.io/armswing-vr/armswing.apk',notes:process.argv[1],history:h.slice(0,20)},null,2)+'\n')" "$NOTES"

git add -A
git add -f armswing.apk
git commit -q -m "v$NAME: $NOTES

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
git push -q
echo "Released v$NAME (code $NEW)"
