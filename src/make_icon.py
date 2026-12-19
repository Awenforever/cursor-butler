"""Build tray/cursor.ico (cursor-butler tray & setup icon) from the 国风玉兔 mascot source.

Source: tray/jade-bunny-icon-src.png — the ① 微笑竖耳 bunny from chatgpt-out/character/sheet_ears_expressions.png
(top-left expression cell, gray background removed, head + scarf cut at 82% of the bust height).
"""
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent
SRC = ROOT / "jade-bunny-icon-src.png"
SIZES = [16, 20, 24, 32, 40, 48, 64, 256]

src = Image.open(SRC).convert("RGBA")
master = src.resize((256, 256), Image.LANCZOS)
master.save(ROOT / "cursor.ico", format="ICO", sizes=[(s, s) for s in SIZES])
print("cursor.ico written:", (ROOT / "cursor.ico").stat().st_size, "bytes")
