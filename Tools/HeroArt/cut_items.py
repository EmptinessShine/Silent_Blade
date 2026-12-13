"""Cuts the hand-drawn swords and shields (Tools/HeroArt/source) into sprites the hero holds.

Swords are turned blade-up with the pivot on the grip; shields keep their pivot in the centre.
Sizes are in sprite px (300 px = 1 Unity unit; the hero stands about 495 px tall).
    python3 Tools/HeroArt/cut_items.py
"""
import json, os, re, uuid
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "source")
OUT = os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Characters", "Hero")
PPU = 300
ITEMS = json.load(open(os.path.join(HERE, "hero_items.json")))


def write_meta(png, pivot):
    """Sprite importer settings with a custom pivot. Keeps the GUID of an existing .meta."""
    meta = png + ".meta"
    if os.path.exists(meta):  # Unity has expanded it: update only the pivot, keep the rest
        text = open(meta).read()
        text = re.sub(r"spritePivot: \{x: [^,]+, y: [^}]+\}", f"spritePivot: {{x: {round(pivot[0], 4):g}, y: {round(pivot[1], 4):g}}}", text)
        text = re.sub(r"alignment: \d+", "alignment: 9", text, count=1)
        open(meta, "w").write(text)
        return
    guid = uuid.uuid4().hex
    if os.path.exists(meta):
        for line in open(meta):
            if line.startswith("guid:"):
                guid = line.split()[1]
    open(meta, "w").write(f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  serializedVersion: 13
  mipmaps:
    enableMipMap: 0
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  spriteMode: 1
  spriteMeshType: 1
  alignment: 9
  spritePivot: {{x: {pivot[0]:.4f}, y: {pivot[1]:.4f}}}
  spritePixelsToUnits: {PPU}
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 8
  textureShape: 1
""")
    return guid


def cut_item(name, cfg, out_dir):
    im = Image.open(os.path.join(SRC, cfg["file"])).convert("RGBA")
    if "rotate" in cfg:  # turn so the blade points straight up (PIL rotates CCW)
        im = im.rotate(cfg["rotate"], resample=Image.BICUBIC, expand=True)
    a = np.asarray(im)
    ys, xs = np.where(a[..., 3] > 128)
    im = im.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    k = cfg["height"] / im.height
    im = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
    path = os.path.join(OUT, out_dir, name + ".png")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im.save(path)
    write_meta(path, cfg.get("pivot", [0.5, 0.5]))


def main():
    for name, cfg in ITEMS["weapons"].items():
        cut_item(name, cfg, "Weapons")
    for name, cfg in ITEMS["shields"].items():
        cut_item(name, cfg, "Shields")
    print("cut", len(ITEMS["weapons"]), "swords and", len(ITEMS["shields"]), "shields")


if __name__ == "__main__":
    main()
