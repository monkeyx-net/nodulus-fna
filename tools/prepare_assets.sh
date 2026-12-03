#!/bin/bash
# Regenerates content/ from a checkout of the original Unity project
# (https://github.com/Hyperparticle/nodulus). The output is committed, so this
# only needs to run again when the assets change.
#
# Needs: ffmpeg, python3 with Pillow.
#
#   tools/prepare_assets.sh /path/to/nodulus
set -euo pipefail

src="${1:?usage: $0 /path/to/original/nodulus}"
assets="$src/Assets"
here="$(cd "$(dirname "$0")/.." && pwd)"
out="$here/content"

rm -rf "$out"
mkdir -p "$out/Levels" "$out/Audio" "$out/Music" "$out/Fonts" "$out/Textures"

cp "$assets/Resources/Levels/BeginnerLevels.yaml" "$out/Levels/"

# Sound effects: 24-bit stereo WAV -> 16-bit mono 44.1 kHz WAV (what FNA's SoundEffect loads)
sfx() { # <name in game> <source file>
    ffmpeg -loglevel error -y -i "$assets/Components/Audio/$2" -ac 1 -ar 44100 -sample_fmt s16 "$out/Audio/$1.wav"
}
sfx GameStart        GameStart.wav
sfx WinBoard         WinBoard.wav
sfx NodeEnter        NodeEnter.wav
sfx NodeLeave        NodeLeave.wav
sfx MovePushHigh     MovePushHigh.wav
sfx MovePushMid      MovePushMid.wav
sfx MovePushLow      MovePushLow.wav
sfx MovePullHigh     MovePullHigh.wav
sfx MovePullMid      MovePullMid.wav
sfx MovePullLow      MovePullLow.wav
sfx ArcMoveHigh      Rod_Slide_Small_TWH_2.wav
sfx ArcMoveMid       Rod_Slide_Med_TWH_2.wav
sfx ArcMoveLow       Rod_Slide_Big_TWH_2.wav
sfx NodeRotate90     NodeRotate90.wav
sfx InvalidRotate    InvalidRotate.wav
sfx MenuSelect       MenuSelectWhoosh.wav
sfx GameEnd          Grid_Despawns_TWH.wav
sfx LevelEnable      Grid_Appears_TWH_2.wav

# Music: the original starts the ambient track 32 s in; trim there so the loop matches.
# Ogg Vorbis is what FNA's Song/MediaPlayer plays.
ffmpeg -loglevel error -y -ss 32 -i "$assets/Components/Audio/Music/Nodulus_Music03_2017-08-25_TWH.wav" \
    -ac 2 -ar 44100 -c:a libvorbis -q:a 2 "$out/Music/Ambient.ogg"

# Fonts (Roboto, Apache 2.0)
for size in 18 26 40; do
    python3 "$here/tools/make_font.py" "$assets/Components/Text/RobotoFont/Roboto-Medium.ttf" "$size" "$out/Fonts/roboto-$size"
done
cp "$assets/Components/Text/RobotoFont/LICENSE.txt" "$out/Fonts/Roboto-LICENSE.txt"

cp "$assets/Components/Textures/nodulus-logo-512.png" "$out/Textures/logo.png"

du -sh "$out"
