#!/bin/bash
# Builds the Mono (net48) game and assembles the PortMaster package:
#   dist/Nodulus.sh, dist/nodulus/..., dist/nodulus.zip
# Needs the .NET SDK (8+), and the aarch64 native libraries from tools/build_native.sh
# (or set NATIVE_DIR to a folder holding libFNA3D.so.0 and libFAudio.so.0).
set -euo pipefail
here="$(cd "$(dirname "$0")/.." && pwd)"
native="${NATIVE_DIR:-$here/build/native-aarch64}"
dist="$here/dist"
pkg="$dist/nodulus"

for lib in libFNA3D.so.0 libFAudio.so.0; do
    [ -f "$native/$lib" ] || { echo "Missing $native/$lib; run tools/build_native.sh first" >&2; exit 1; }
done

dotnet build "$here/src/Nodulus/Nodulus.csproj" -c Release -nologo -v quiet
bin="$here/src/Nodulus/bin/Release/net48"

rm -rf "$dist"
mkdir -p "$pkg/gamedata" "$pkg/libs" "$pkg/licenses" "$pkg/savedata"

cp "$bin"/Nodulus.exe "$bin"/Nodulus.exe.config "$bin"/FNA.dll "$bin"/FNA.dll.config "$bin"/YamlDotNet.dll "$bin"/NVorbis.dll "$pkg/gamedata/"
cp -r "$bin/Content" "$pkg/gamedata/"
cp "$native/libFNA3D.so.0" "$native/libFAudio.so.0" "$pkg/libs/"
touch "$pkg/savedata/.keep"

lic="$pkg/licenses"
cp "$here/LICENSE"                                   "$lic/LICENSE.nodulus.txt"
cp "$here/lib/FNA/licenses/LICENSE"                  "$lic/LICENSE.fna.txt"
cp "$here/lib/FNA/licenses/lzxdecoder.LICENSE"       "$lic/LICENSE.lzxdecoder.txt"
cp "$here/lib/FNA/licenses/monoxna.LICENSE"          "$lic/LICENSE.monoxna.txt"
cp "$here/lib/FNA/lib/FNA3D/LICENSE"                 "$lic/LICENSE.fna3d.txt"
cp "$here/lib/FNA/lib/FNA3D/MojoShader/LICENSE.txt"  "$lic/LICENSE.mojoshader.txt"
cp "$here/lib/FNA/lib/FAudio/LICENSE"                "$lic/LICENSE.faudio.txt"
cp "$here/lib/FNA/lib/SDL2-CS/LICENSE"               "$lic/LICENSE.sdl2-cs.txt"
cp "$here/licenses/LICENSE.yamldotnet.txt"           "$lic/LICENSE.yamldotnet.txt"
cp "$here/licenses/LICENSE.nvorbis.txt"             "$lic/LICENSE.nvorbis.txt"
cp "$here/content/Fonts/Roboto-LICENSE.txt"          "$lic/LICENSE.roboto.txt"

cp "$here/port/cover.png" "$pkg/"
cp "$here/port/Nodulus.sh" "$here/port/port.json" "$here/port/gameinfo.xml" "$here/port/README.md" "$here/port/screenshot.png" "$dist/"
chmod +x "$dist/Nodulus.sh"

(cd "$dist" && zip -qr9 nodulus.zip Nodulus.sh nodulus)
echo "Package: $dist (zip: $(du -h "$dist/nodulus.zip" | cut -f1))"
