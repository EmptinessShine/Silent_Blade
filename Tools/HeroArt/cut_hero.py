"""Cuts the hand-drawn hero art into rig parts (body, head, arms, shins) plus weapons and shields.

Coordinates in RIG are pixels of the source PNGs in Tools/HeroArt/source. Each part is a polygon
with a joint (its pivot). Pixels within JOINT_KEEP of a joint stay on the body too, so the
seams stay covered when a limb turns. Output: Assets/_Game/Art/Characters/Hero/... PNG + .meta.
    python3 Tools/HeroArt/cut_hero.py [--preview DIR]
"""
import json, math, os, sys, uuid
import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "source")
OUT = os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Characters", "Hero")
SCALE = 0.25          # source px -> sprite px
PPU = 300             # sprite px per Unity unit (1200 source px = 1 unit)
JOINT_KEEP = 70       # source px radius kept on the body around each joint
RIG = json.load(open(os.path.join(HERE, "hero_rig.json")))


def poly_mask(size, pts):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).polygon([tuple(p) for p in pts], fill=255)
    return np.asarray(m) > 0


def circle_mask(size, c, r):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=255)
    return np.asarray(m) > 0


def inpaint(rgba, hole, shade=0.85, iters=400):
    """Fills the hole by diffusing the colours of the surrounding opaque body pixels."""
    known = (rgba[..., 3] > 200) & ~hole
    col = rgba[..., :3].astype(np.float32) * known[..., None]
    w = known.astype(np.float32)
    ys, xs = np.where(hole)
    y0, y1, x0, x1 = max(0, ys.min() - 4), ys.max() + 5, max(0, xs.min() - 4), xs.max() + 5
    c, k, h = col[y0:y1, x0:x1], w[y0:y1, x0:x1], hole[y0:y1, x0:x1]
    for _ in range(iters):
        cs = sum(np.roll(c * k[..., None], s, a) for s, a in ((1, 0), (-1, 0), (1, 1), (-1, 1)))
        ks = sum(np.roll(k, s, a) for s, a in ((1, 0), (-1, 0), (1, 1), (-1, 1)))
        new = (ks > 0) & h & (k == 0)
        c[new] = cs[new] / ks[new][:, None]
        k[new] = 1
        if not new.any():
            break
    sub = rgba[y0:y1, x0:x1]
    fill = h & (k > 0)
    sub[..., :3][fill] = (c[fill] * shade).astype(np.uint8)
    sub[..., 3][fill] = 255


def write_meta(png, pivot):
    meta = png + ".meta"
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


def save_sprite(rgba, mask, joint, path):
    """Crops rgba to mask, scales, saves; returns pivot (normalized) of joint."""
    a = rgba.copy()
    a[..., 3] = np.where(mask, a[..., 3], 0)
    ys, xs = np.where(a[..., 3] > 8)
    x0, y0, x1, y1 = xs.min(), ys.min(), xs.max() + 1, ys.max() + 1
    pad = 8
    x0, y0 = max(0, x0 - pad), max(0, y0 - pad)
    x1, y1 = min(a.shape[1], x1 + pad), min(a.shape[0], y1 + pad)
    im = Image.fromarray(a[y0:y1, x0:x1])
    w, h = max(1, round(im.width * SCALE)), max(1, round(im.height * SCALE))
    im = im.resize((w, h), Image.LANCZOS)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im.save(path)
    pivot = ((joint[0] - x0) / (x1 - x0), 1 - (joint[1] - y0) / (y1 - y0))
    write_meta(path, pivot)
    return pivot


def units(p, origin):
    return [round((p[0] - origin[0]) / (SCALE * PPU) * SCALE * PPU / 1200, 4),
            round((origin[1] - p[1]) / 1200, 4)]


def cut_armor(tier, cfg, layout):
    src = np.asarray(Image.open(os.path.join(SRC, cfg["file"])).convert("RGBA")).copy()
    size = (src.shape[1], src.shape[0])
    body = src.copy()
    origin = cfg["origin"]
    hip = cfg["hip"]
    parts = {}
    for name, part in cfg["parts"].items():
        m = poly_mask(size, part["poly"])
        keep = circle_mask(size, part["joint"], JOINT_KEEP)
        save_sprite(src, m, part["joint"], os.path.join(OUT, "Armor", f"Hero_Armor{tier}_{name}.png"))
        body[..., 3] = np.where(m & ~keep, 0, body[..., 3])
        if part.get("fill"):
            inpaint(body, m & ~keep, part.get("fillShade", 0.85))
        parts[name] = part
    save_sprite(body, np.ones(body.shape[:2], bool), hip, os.path.join(OUT, "Armor", f"Hero_Armor{tier}_Body.png"))

    def rel(p):  # source px -> units relative to the hip, y up
        return [round((p[0] - hip[0]) / 1200, 4), round((hip[1] - p[1]) / 1200, 4)]

    def ang(a, b):  # drawn limb angle, 0 = straight down, + = toward +x
        return round(math.degrees(math.atan2(b[0] - a[0], b[1] - a[1])), 2)

    P = parts
    layout.append({
        "tier": tier,
        "hipHeight": round((origin[1] - hip[1]) / 1200, 4),
        "hipX": round((hip[0] - origin[0]) / 1200, 4),
        "neck": rel(P["Head"]["joint"]),
        "shoulderFront": rel(P["ArmFront"]["joint"]),
        "shoulderBack": rel(P["ArmBack"]["joint"]),
        "kneeFront": rel(P["ShinFront"]["joint"]),
        "kneeBack": rel(P["ShinBack"]["joint"]),
        "gripFront": [round((cfg["gripFront"][0] - P["ArmFront"]["joint"][0]) / 1200, 4),
                      round((P["ArmFront"]["joint"][1] - cfg["gripFront"][1]) / 1200, 4)],
        "gripBack": [round((cfg["gripBack"][0] - P["ArmBack"]["joint"][0]) / 1200, 4),
                     round((P["ArmBack"]["joint"][1] - cfg["gripBack"][1]) / 1200, 4)],
        "armFrontAngle": ang(P["ArmFront"]["joint"], cfg["gripFront"]),
        "armBackAngle": ang(P["ArmBack"]["joint"], cfg["gripBack"]),
    })


def cut_item(name, cfg, out_dir):
    im = Image.open(os.path.join(SRC, cfg["file"])).convert("RGBA")
    if "rotate" in cfg:  # turn so the blade points straight up (PIL rotates CCW)
        im = im.rotate(cfg["rotate"], resample=Image.BICUBIC, expand=True)
    a = np.asarray(im)
    ys, xs = np.where(a[..., 3] > 128)
    box = (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)
    im = im.crop(box)
    k = cfg["height"] / im.height
    im = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
    path = os.path.join(OUT, out_dir, name + ".png")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im.save(path)
    write_meta(path, cfg.get("pivot", [0.5, 0.5]))
    return im


WARDROBE = os.path.join(HERE, "..", "..", "Assets", "_Game", "Resources", "Player", "HeroWardrobe.asset")
WARDROBE_SCRIPT_GUID = "7385a426b3264f2f9cde8c606c73f643"


def sprite_ref(rel_png):
    for line in open(os.path.join(OUT, rel_png) + ".meta"):
        if line.startswith("guid:"):
            return "{fileID: 21300000, guid: %s, type: 3}" % line.split()[1]
    raise RuntimeError(rel_png)


def v2(p):
    return "{x: %s, y: %s}" % (p[0], p[1])


def write_wardrobe(layout):
    """Writes Resources/Player/HeroWardrobe.asset from the cut sprites and their joints."""
    out = ["%YAML 1.1", "%TAG !u! tag:unity3d.com,2011:", "--- !u!114 &11400000", "MonoBehaviour:",
           "  m_ObjectHideFlags: 0", "  m_CorrespondingSourceObject: {fileID: 0}", "  m_PrefabInstance: {fileID: 0}",
           "  m_PrefabAsset: {fileID: 0}", "  m_GameObject: {fileID: 0}", "  m_Enabled: 1", "  m_EditorHideFlags: 0",
           "  m_Script: {fileID: 11500000, guid: %s, type: 3}" % WARDROBE_SCRIPT_GUID, "  m_Name: HeroWardrobe",
           "  m_EditorClassIdentifier: Assembly-CSharp::SilentBlade.Player.HeroWardrobe", "  armorTiers:"]
    for l in layout:
        t, cfg = l["tier"], RIG["armors"][l["tier"]]
        a = lambda n: sprite_ref(f"Armor/Hero_Armor{t}_{n}.png")
        out += [f"  - id: {cfg['id']}", f"    body: {a('Body')}", f"    head: {a('Head')}",
                f"    armFront: {a('ArmFront')}", f"    armBack: {a('ArmBack')}", f"    shinFront: {a('ShinFront')}",
                f"    shinBack: {a('ShinBack')}", f"    shield: {sprite_ref('Shields/' + cfg['shield'] + '.png')}",
                f"    hip: {v2([l['hipX'], l['hipHeight']])}", f"    neck: {v2(l['neck'])}",
                f"    shoulderFront: {v2(l['shoulderFront'])}", f"    shoulderBack: {v2(l['shoulderBack'])}",
                f"    kneeFront: {v2(l['kneeFront'])}", f"    kneeBack: {v2(l['kneeBack'])}",
                f"    gripFront: {v2(l['gripFront'])}", f"    gripBack: {v2(l['gripBack'])}",
                f"    armFrontAngle: {l['armFrontAngle']}", f"    armBackAngle: {l['armBackAngle']}"]
    out.append("  weaponTiers:")
    for w in RIG["weaponTiers"]:
        out += [f"  - id: {w['id']}", f"    sprite: {sprite_ref('Weapons/' + w['sprite'] + '.png')}"]
    out.append("  darkStrikeTint: {r: 1, g: 0.55, b: 0.3, a: 1}")
    open(WARDROBE, "w").write("\n".join(out) + "\n")


def main():
    layout = []
    for tier, cfg in enumerate(RIG["armors"]):
        if cfg is None:
            continue
        cut_armor(tier, cfg, layout)
    for name, cfg in RIG["weapons"].items():
        cut_item(name, cfg, "Weapons")
    for name, cfg in RIG["shields"].items():
        cut_item(name, cfg, "Shields")
    json.dump(layout, open(os.path.join(HERE, "hero_layout.json"), "w"), indent=1)
    write_wardrobe(layout)
    print("cut", len(layout), "armors")


if __name__ == "__main__":
    main()
