"""Render icon.svg's rectangles with Pillow at 4x, without extra dependencies.

Run: python assets-src/make_icons.py (from any working directory).
The SVG is the single source: every <rect> is drawn in order, filled or stroked.
The motif is a battery, not the Bluetooth rune: the Bluetooth SIG marks can't be the product's logo.
"""
from pathlib import Path
import xml.etree.ElementTree as ET
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent
ASSETS = ROOT.parent / 'BluetoothExtension' / 'Assets'
SIZES = {
    'LockScreenLogo.scale-200.png': (48, 48),
    'SplashScreen.scale-200.png': (1240, 600),
    'Square150x150Logo.scale-200.png': (300, 300),
    'Square44x44Logo.scale-200.png': (88, 88),
    'Square44x44Logo.targetsize-24_altform-unplated.png': (24, 24),
    'StoreLogo.png': (50, 50),
    'Wide310x150Logo.scale-200.png': (620, 300),
}


def render(size):
    svg = ET.parse(ROOT / 'icon.svg').getroot()
    width, height = size
    factor = 4
    canvas = Image.new('RGBA', (width * factor, height * factor))
    draw = ImageDraw.Draw(canvas)
    # Wide and splash canvases retain generous transparent margins.
    side = min(size) * (0.65 if width != height else 1)
    scale = side * factor / 256
    ox, oy = (width - side) * factor / 2, (height - side) * factor / 2

    for rect in svg:
        x, y, w, h, rx = (float(rect.attrib[k]) for k in ('x', 'y', 'width', 'height', 'rx'))
        box = (ox + x * scale, oy + y * scale, ox + (x + w) * scale, oy + (y + h) * scale)
        if rect.attrib.get('fill', 'none') != 'none':
            draw.rounded_rectangle(box, radius=rx * scale, fill=rect.attrib['fill'])
        else:
            # SVG strokes straddle the edge; Pillow strokes inward, so grow the box by half the width.
            sw = float(rect.attrib['stroke-width']) * scale
            grown = (box[0] - sw / 2, box[1] - sw / 2, box[2] + sw / 2, box[3] + sw / 2)
            draw.rounded_rectangle(grown, radius=rx * scale + sw / 2,
                                   outline=rect.attrib['stroke'], width=round(sw))
    return canvas.resize(size, Image.Resampling.LANCZOS)


if __name__ == '__main__':
    for name, size in SIZES.items():
        target = ASSETS / name
        render(size).save(target, optimize=True)
        print(f'{target.name}: {size[0]}x{size[1]}, {target.stat().st_size} bytes')
    gallery = ROOT / 'icon-256.png'
    render((256, 256)).save(gallery, optimize=True)
    assert gallery.stat().st_size <= 100_000
    print(f'{gallery.name}: 256x256, {gallery.stat().st_size} bytes')
