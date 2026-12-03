#!/bin/bash
# Headless screenshot helper for development: builds the .NET 8 desktop target and runs it under Xvfb.
#   tools/shot.sh <seconds> <out.png> [game args...]
# Needs Xvfb, Mesa, and FNA3D/FAudio built for the host in $FNALIBS.
set -e
here="$(cd "$(dirname "$0")/.." && pwd)"
t="$1"; out="$2"; shift 2
: "${FNALIBS:?set FNALIBS to a folder with libFNA3D.so.0 and libFAudio.so.0}"
if ! pgrep -x Xvfb >/dev/null; then (Xvfb :99 -screen 0 1920x1200x24 >/dev/null 2>&1 &); sleep 1; fi
cd "$here/src/Nodulus.Desktop/bin/Release/net8.0"
DISPLAY=:99 LD_LIBRARY_PATH="$FNALIBS" SDL_AUDIODRIVER=disk SDL_DISKAUDIOFILE=/tmp/nodulus-audio.raw \
    timeout 120 dotnet Nodulus.dll --windowed --save-dir "${SAVE_DIR:-/tmp/nodulus-save}" --screenshot "$t" "$out" "$@" 2>&1 \
    | grep -vE "^(FNA3D|OpenGL|MojoShader|CRITICAL)" || true
