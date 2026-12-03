#!/bin/bash
# Cross-compiles FNA's native libraries (libFNA3D, libFAudio) for aarch64 Linux handhelds, linked
# against glibc 2.17 so they load on old firmware too, the same baseline as the FNA libraries other
# PortMaster ports ship. Uses zig as the cross compiler, so it runs on any x86-64 or arm64 Linux.
#
# Needs: cmake, git, and zig (`pip install ziglang` is enough).
#
#   tools/build_native.sh [arch]        # arch: aarch64 (default) or x86_64
#
# Output: build/native-<arch>/libFNA3D.so.0 and libFAudio.so.0
set -euo pipefail

arch="${1:-aarch64}"
here="$(cd "$(dirname "$0")/.." && pwd)"
fna="$here/lib/FNA"
work="$here/build/native-work-$arch"
out="$here/build/native-$arch"
sdl_tag="release-2.30.9"
glibc="2.17"

if command -v zig >/dev/null; then zig="zig"; else zig="python3 -m ziglang"; fi

mkdir -p "$work" "$out"

# Compiler wrappers (CMake wants a single executable path)
for tool in cc c++ ar ranlib; do
    cat > "$work/zig-$tool" <<WRAP
#!/bin/bash
case "$tool" in
  cc)  exec $zig cc -target $arch-linux-gnu.$glibc "\$@" ;;
  c++) exec $zig c++ -target $arch-linux-gnu.$glibc "\$@" ;;
  *)   exec $zig $tool "\$@" ;;
esac
WRAP
    chmod +x "$work/zig-$tool"
done

# FNA's native code builds against SDL2's headers only; SDL2 itself comes from the device at run time.
if [ ! -d "$work/SDL" ]; then
    git clone --quiet --depth 1 --branch "$sdl_tag" https://github.com/libsdl-org/SDL "$work/SDL"
fi
mkdir -p "$work/sdl-include/SDL2"
cp "$work"/SDL/include/*.h "$work/sdl-include/SDL2/"
# SDL_config.h normally comes from SDL's own build; the generic one is fine for headers-only use
cp "$work/SDL/include/SDL_config.h" "$work/sdl-include/SDL2/SDL_config.h" 2>/dev/null || true

# A stub libSDL2-2.0.so.0 to link against, so the libraries record the dependency (DT_NEEDED) and
# SDL's symbols resolve from the device's real SDL2 at load time. It exports every SDL2 function name
# listed in SDL's dynapi table; signatures don't matter to the linker.
grep -oE '^SDL_DYNAPI_PROC\([^,]+,[A-Za-z0-9_]+' "$work/SDL/src/dynapi/SDL_dynapi_procs.h" \
    | sed -E 's/.*,//' | sort -u | sed 's/.*/void &(void) {}/' > "$work/stub.c"
"$work/zig-cc" -shared -fPIC -Wl,-soname,libSDL2-2.0.so.0 -o "$work/libSDL2-2.0.so" "$work/stub.c"

if [ ! -f "$fna/lib/FNA3D/CMakeLists.txt" ] || [ ! -f "$fna/lib/FAudio/CMakeLists.txt" ]; then
    git -C "$fna" submodule update --init --depth 1 lib/FNA3D lib/FAudio
fi
if [ ! -f "$fna/lib/FNA3D/MojoShader/mojoshader.c" ] || [ ! -f "$fna/lib/FNA3D/Vulkan-Headers/include/vulkan/vulkan.h" ]; then
    git -C "$fna/lib/FNA3D" submodule update --init --depth 1
fi

build() { # <name> <source dir> [extra cmake args...]
    local name="$1" src="$2"
    shift 2
    cmake -S "$src" -B "$work/build-$name" -G "Unix Makefiles" \
        -DCMAKE_BUILD_TYPE=Release \
        -DCMAKE_SYSTEM_NAME=Linux \
        -DCMAKE_SYSTEM_PROCESSOR="$arch" \
        -DCMAKE_C_COMPILER="$work/zig-cc" \
        -DCMAKE_CXX_COMPILER="$work/zig-c++" \
        -DCMAKE_AR="$work/zig-ar" \
        -DCMAKE_RANLIB="$work/zig-ranlib" \
        -DCMAKE_SHARED_LINKER_FLAGS="-s" \
        -DCMAKE_POLICY_VERSION_MINIMUM=3.5 \
        -DSDL2_INCLUDE_DIRS="$work/sdl-include;$work/sdl-include/SDL2" \
        -DSDL2_LIBRARIES="$work/libSDL2-2.0.so" \
        "$@" >/dev/null
    cmake --build "$work/build-$name" -j"$(nproc)" >/dev/null
}

build FNA3D "$fna/lib/FNA3D"
# FAudio asks SDL for the default device's format with SDL_GetDefaultAudioInfo, which crashes inside
# the SDL2 that some handheld firmwares ship (seen on a Mali-G31 device). Build from a copy with that
# call removed: FAudio then falls back to 48 kHz stereo, as the older FAudio in other FNA ports does.
# SDL_AUDIO_FREQUENCY and SDL_AUDIO_CHANNELS still override the format.
rm -rf "$work/FAudio-src"
cp -r "$fna/lib/FAudio" "$work/FAudio-src"
sed -i 's/if (SDL_GetDefaultAudioInfo(NULL, &spec, 0) < 0)/if (1) \/\* SDL_GetDefaultAudioInfo crashes on some devices \*\//' \
    "$work/FAudio-src/src/FAudio_platform_sdl2.c"
grep -q 'SDL_GetDefaultAudioInfo crashes' "$work/FAudio-src/src/FAudio_platform_sdl2.c" \
    || { echo "FAudio patch did not apply" >&2; exit 1; }

build FAudio "$work/FAudio-src"

cp -L "$work/build-FNA3D/libFNA3D.so.0" "$out/"
cp -L "$work/build-FAudio/libFAudio.so.0" "$out/"

for lib in "$out"/*.so.0; do
    echo "$(basename "$lib"): $(file -b "$lib" | cut -d, -f1-2), needs $(strings "$lib" | grep -oE 'GLIBC_[0-9.]+' | sort -V | tail -1)"
done
