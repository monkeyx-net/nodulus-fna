#!/usr/bin/env python3
"""Bake a TTF into a bitmap font atlas (PNG + .fnt text metrics) for the game's SpriteBatch text.

Usage: make_font.py <font.ttf> <pixel size> <out basename>

The .fnt file is a simple whitespace-separated format read by src/Nodulus/Engine/BitmapFont.cs:
    info <lineHeight> <base>
    char <codepoint> <x> <y> <w> <h> <xoffset> <yoffset> <xadvance>
"""
import sys
from PIL import Image, ImageDraw, ImageFont

# Latin-1 covers English, French and Spanish; Cyrillic for Russian
CHARS = [chr(c) for c in range(32, 127)] + [chr(c) for c in range(160, 256)] + [chr(c) for c in range(0x410, 0x450)] + ["…", "←", "↑", "→", "↓", "•", "×"]


def main():
    ttf, size, out = sys.argv[1], int(sys.argv[2]), sys.argv[3]
    font = ImageFont.truetype(ttf, size)
    ascent, descent = font.getmetrics()
    pad = 2
    glyphs = []
    for ch in CHARS:
        if font.getmask(ch).getbbox() is None and ch != " ":
            # glyph missing from the font
            if ch not in (" ", " "):
                continue
        bbox = font.getbbox(ch)
        adv = font.getlength(ch)
        w = max(0, bbox[2] - bbox[0])
        h = max(0, bbox[3] - bbox[1])
        glyphs.append((ch, bbox, w, h, adv))

    atlas_w = 512
    x = y = pad
    row_h = 0
    places = []
    for ch, bbox, w, h, adv in glyphs:
        if x + w + pad > atlas_w:
            x = pad
            y += row_h + pad
            row_h = 0
        places.append((x, y))
        x += w + pad
        row_h = max(row_h, h)
    atlas_h = 1
    while atlas_h < y + row_h + pad:
        atlas_h *= 2

    img = Image.new("RGBA", (atlas_w, atlas_h), (255, 255, 255, 0))
    mask = Image.new("L", (atlas_w, atlas_h), 0)
    draw = ImageDraw.Draw(mask)
    lines = [f"info {ascent + descent} {ascent}"]
    for (ch, bbox, w, h, adv), (px, py) in zip(glyphs, places):
        if w and h:
            draw.text((px - bbox[0], py - bbox[1]), ch, font=font, fill=255)
        lines.append(f"char {ord(ch)} {px} {py} {w} {h} {bbox[0]} {bbox[1]} {round(adv)}")
    img.putalpha(mask)
    img.save(out + ".png", optimize=True)
    with open(out + ".fnt", "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


if __name__ == "__main__":
    main()
