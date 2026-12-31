#!/usr/bin/env bash
# Build a new game version with Unity and publish it to the website.
# Usage: ./release.sh "What changed in this version" [VERSION_NAME]
# Bumps the version code, builds the signed Quest APK,
# updates version.json and pushes to GitHub Pages.
# The Unity editor must not have the project open.
set -euo pipefail
cd "$(dirname "$0")"
NOTES="${1:?give a short description of the change}"
UNITY="/c/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Unity.exe"
AAPT=/c/Users/josgh/android-build/sdk/build-tools/34.0.0/aapt.exe
LINK=/c/Users/josgh/android-build/uvr  # short way to unity-vr; the real path is too long for some Unity files

OLD=$(grep -oE '"code": *[0-9]+' version.json | grep -oE '[0-9]+')
BUILT=$(cat unity-vr/Assets/version_code.txt)
NEW=$(( (OLD > BUILT ? OLD : BUILT) + 1 ))
OLD_NAME=$(grep -oE '"name": *"[^"]+"' version.json | head -1 | cut -d'"' -f4)
IFS=. read -r MA MI PA <<< "$OLD_NAME"
NAME="${2:-$MA.$MI.$((PA + 1))}"

[ -e "$LINK/Assets" ] || powershell -NoProfile -c "New-Item -ItemType Junction -Path '$(cygpath -w "$LINK")' -Target '$(cygpath -w "$PWD/unity-vr")' | Out-Null"
mkdir -p unity-vr/Build
rm -f unity-vr/Build/Pokol.apk
APP_CODE=$NEW APP_NAME=$NAME APP_OUT=Build/Pokol.apk \
KEY_FILE="$(cygpath -m "$PWD/apk/android.keystore")" KEY_PASS_FILE="$(cygpath -m "$PWD/apk/keystore-password.txt")" \
"$UNITY" -batchmode -quit -projectPath "$(cygpath -w "$LINK")" -buildTarget Android -executeMethod QuestBuild.Build \
  -logFile "$(cygpath -w "$LINK")\\Build\\build.log" > /dev/null 2>&1 \
  || { grep -aE "error CS|\[game\]|Exception" unity-vr/Build/build.log | head -20; exit 1; }
"$AAPT" dump badging unity-vr/Build/Pokol.apk | grep -q "versionCode='$NEW'" || { echo "build did not produce version $NEW"; exit 1; }

cp unity-vr/Build/Pokol.apk Pokol.apk
cp Pokol.apk armswing.apk  # the game's old name: links people saved keep working, and git stores the same file only once
node -e "
const fs=require('fs');
let h=[];try{h=JSON.parse(fs.readFileSync('version.json')).history||[]}catch(e){}
h.unshift({name:'$NAME',notes:process.argv[1]});
fs.writeFileSync('version.json',JSON.stringify({code:$NEW,name:'$NAME',apk:'https://ackp8781.github.io/armswing-vr/Pokol.apk',notes:process.argv[1],history:h.slice(0,20)},null,2)+'\n')" "$NOTES"

git add -A 2> /dev/null
git add -f Pokol.apk armswing.apk
git commit -q -m "v$NAME: $NOTES

Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>"
git push -q
echo "Released v$NAME (code $NEW)"
