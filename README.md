# Nodulus for PortMaster

A port of [Nodulus](https://github.com/Hyperparticle/nodulus) by Dan Kondratyuk, a puzzle game of cubes and rods, from Unity to C# on [FNA](https://fna-xna.github.io/). It runs on PortMaster's Mono runtime on Linux handhelds, with the original 21 levels, music and sound effects, and d-pad controls in place of touch swipes.

![Screenshot](port/screenshot.png)

## Layout

| Path | What |
|--|--|
| `src/Nodulus` | The game (net48, the build that ships to Mono) |
| `src/Nodulus/Core` | Puzzle logic and level loading, carried over from the original |
| `src/Nodulus/Engine` | Tweens, input, audio, fonts and the low-level renderer |
| `src/Nodulus/View` | The board: cubes, rods, fields and their animations |
| `src/Nodulus/Screens` | Title, level select and play screens |
| `src/Nodulus.Desktop` | The same sources built for .NET 8, for testing on a PC |
| `VERSION` | The version number, built into the game |
| `content` | Levels, sounds, music, fonts and logo, prepared from the original project |
| `lib/FNA` | FNA 24.06, the last release on SDL2 alone (submodule) |
| `port` | PortMaster launcher, metadata, README and images |
| `tools` | Build, packaging and asset scripts |

## Building

Needs the .NET 8 SDK, cmake, zip, and zig (`pip install ziglang`).

```bash
git submodule update --init --recursive
```

```bash
tools/build_native.sh aarch64
```

```bash
tools/package.sh
```

`build_native.sh` cross-compiles FNA3D and FAudio for aarch64 against glibc 2.17 with zig, linking a stub of SDL2 so the libraries use the device's own. `package.sh` builds the game and writes the PortMaster package to `dist/`, with `dist/nodulus.zip` ready to install. GitHub Actions does both on every push and uploads the result.

`tools/prepare_assets.sh <path to a nodulus checkout>` regenerates `content/` from the original project. It needs ffmpeg and Python with Pillow.

## Running on a PC

```bash
tools/build_native.sh x86_64
```

```bash
dotnet build src/Nodulus.Desktop -c Release
```

```bash
cd src/Nodulus.Desktop/bin/Release/net8.0 && LD_LIBRARY_PATH=../../../../../build/native-x86_64 dotnet Nodulus.dll --windowed
```

The desktop build needs SDL2 installed. Older system Mono (6.8, as in Ubuntu) crashes in its JIT on this game. Use the .NET 8 build on a PC; PortMaster's Mono 6.12 is the runtime the port targets.

Options: `--windowed`, `--size WxH`, `--level N`, `--no-msaa`, `--save-dir DIR`. Saves default to `$NODULUS_SAVE_DIR`, then `$XDG_DATA_HOME/Nodulus`.

## Controls

| Button | Keyboard | Action |
|--|--|--|
| D-Pad / L-Stick | Arrows / WASD | Select a cube on your island |
| Hold A + D-Pad | Hold Z / Space + Arrows | Move from the selected cube |
| R-Stick | | Move from the selected cube (flick) |
| Select | Tab / R | Restart level |
| Start | Enter / Esc | Pause menu |
| B | X / Backspace | Level select |
| L1 / R1 | Q / E | Previous / next level |

## Credits

Nodulus was created, designed and developed by [Dan Kondratyuk](https://hyperparticle.com/), with music and sound design by Travis W. Hendrix and Stuart Myers, and released under the MIT license. This port is MIT licensed too; see `LICENSE`. It uses FNA, FNA3D, FAudio and SDL2-CS (zlib), MojoShader (zlib), YamlDotNet (MIT), NVorbis (Ms-PL) and the Roboto font (Apache 2.0); their licenses are in `licenses/`, `lib/FNA` and `content/Fonts`, and ship with the package.
