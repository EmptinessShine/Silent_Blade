"""Turns Gemini animation strips (green background, one row of frames) into aligned sprites.

For each armor folder in Tools/HeroArt/frames_src/armorN with idle.jpg, walk.jpg, ... :
keys out the green, splits the row into frames, scales every strip so the hero's stance
matches the idle height, and saves Assets/_Game/Art/Characters/Hero/Frames/ArmorN/<Action>_<i>.png
with the pivot on the ground under the chest (a fall keeps its drawn travel).
Sword and shield grips per frame come from frames_src/armorN/hands.json (marked by hand).
Also writes Assets/_Game/Resources/Player/HeroWardrobe.asset.
    python3 Tools/HeroArt/cut_items.py && python3 Tools/HeroArt/cut_frames.py
"""
import json, os, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "frames_src")
OUT = os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Characters", "Hero", "Frames")
PPU = 300
HERO_HEIGHT_UNITS = 1.65          # idle frame height in Unity units
# action: (frames, reference frame for scale, its height relative to the idle stance)
ACTIONS = {"idle": (4, None, 1.0), "walk": (6, None, 1.0), "light": (5, 0, 1.0), "heavy": (6, 0, 1.0),
           "block": (2, None, 0.95), "hurt": (2, None, 1.0), "death": (5, 0, 0.95)}
sys.path.insert(0, HERE)
from cut_items import ITEMS, write_meta  # noqa: E402


def key_green(rgb):
    """Alpha from green-screen distance, with green spill removed from the edges."""
    r, g, b = (rgb[..., i].astype(np.float32) for i in range(3))
    excess = g - np.maximum(r, b)                       # how much greener than the rest
    alpha = np.clip(1.0 - (excess - 25.0) / 55.0, 0, 1)  # >80 green excess = transparent
    alpha[(g < 120)] = np.maximum(alpha[(g < 120)], 1.0 * (excess[(g < 120)] < 60))
    g2 = np.minimum(g, np.maximum(r, b) + 8)              # despill
    out = np.dstack([r, g2, b, alpha * 255]).clip(0, 255).astype(np.uint8)
    return out


def label(mask):
    """4-connected component labels (union-find, two passes)."""
    h, w = mask.shape
    lab = np.zeros((h, w), np.int32)
    parent = [0]

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    for y in range(h):
        row, up = mask[y], (lab[y - 1] if y else None)
        for x in np.where(row)[0]:
            a = lab[y, x - 1] if x and row[x - 1] else 0
            b = up[x] if up is not None and mask[y - 1, x] else 0
            if a and b:
                ra, rb = find(a), find(b)
                if ra != rb:
                    parent[max(ra, rb)] = min(ra, rb)
                lab[y, x] = min(ra, rb)
            elif a or b:
                lab[y, x] = a or b
            else:
                parent.append(len(parent))
                lab[y, x] = len(parent) - 1
    roots = np.array([find(i) for i in range(len(parent))])
    return roots[lab]


def split_figures(alpha, n):
    """Pixel masks of the n figures: connected blobs, small ones joined to the nearest big one."""
    k = 4
    small = alpha[::k, ::k] > 128
    lab = label(small)
    ids, counts = np.unique(lab[lab > 0], return_counts=True)
    order = ids[np.argsort(-counts)]
    big = sorted(order[:n], key=lambda i: np.where(lab == i)[1].mean())
    centers = [np.where(lab == i)[1].mean() for i in big]
    owner = np.zeros_like(lab)
    for i in ids:
        xs = np.where(lab == i)[1]
        if i in big:
            owner[lab == i] = big.index(i) + 1
        else:
            owner[lab == i] = int(np.argmin([abs(xs.mean() - c) for c in centers])) + 1
    owner = np.kron(owner, np.ones((k, k), np.int32))[: alpha.shape[0], : alpha.shape[1]]
    # pixels lost to the coarse grid (soft edges) go to the figure owning the nearest coarse cell
    return [owner == j + 1 for j in range(n)]


def segments(alpha, n):
    cols = (alpha > 128).sum(0)
    on = cols > 3
    segs, s = [], None
    for x, v in enumerate(on):
        if v and s is None:
            s = x
        if not v and s is not None:
            if x - s > 30:
                segs.append([s, x])
            s = None
    if s is not None:
        segs.append([s, len(on)])
    while len(segs) < n:   # touching figures: split the widest run at its emptiest column
        i = max(range(len(segs)), key=lambda k: segs[k][1] - segs[k][0])
        a, b = segs[i]
        mid = slice(a + (b - a) // 3, b - (b - a) // 3)
        cut = a + (b - a) // 3 + int(np.argmin(cols[mid]))
        segs[i:i + 1] = [[a, cut], [cut, b]]
    while len(segs) > n:   # stray specks: drop the narrowest
        segs.pop(min(range(len(segs)), key=lambda k: segs[k][1] - segs[k][0]))
    return segs


def torso_x(f, ground):
    """Mean x of the figure between 45% and 75% of its height: the chest, steady while limbs swing."""
    a = f[..., 3] > 128
    ys = np.where(a.any(1))[0]
    top = ys.min()
    h = ground - top
    band = a[int(ground - 0.75 * h): int(ground - 0.45 * h)]
    xs = np.where(band)[1]
    return float(xs.mean()) if len(xs) else f.shape[1] / 2


FIST_RADIUS = 26   # sprite px: covers the drawn fist and a bit of the cuff


def save_fists(im, pivot, grip, path):
    """
    The frame's own pixels around the fists that hold something, everything else transparent.
    Drawn over the sword and shield (same pivot as the frame), so the fingers close around the
    grip instead of the hilt lying on top of the hand. The sword's fist only counts when the
    sword is drawn over the body; the shield's only when the shield hangs behind the arm.
    """
    a = np.asarray(im).copy()
    h, w = a.shape[:2]
    px, py = pivot[0] * w, (1 - pivot[1]) * h
    yy, xx = np.mgrid[0:h, 0:w]
    keep = np.zeros((h, w), np.float32)
    for g, wanted in ((grip["w"], 1), (grip["s"], -1)):
        if g[3] != wanted:
            continue
        d = np.hypot(xx - (px + g[0]), yy - (py - g[1]))
        keep = np.maximum(keep, np.clip((FIST_RADIUS - d) / 3.0, 0, 1))
    a[..., 3] = (a[..., 3] * keep).astype(np.uint8)
    Image.fromarray(a).save(path)
    write_meta(path, pivot)


def full_frame(rgba, a, b, f):
    out = np.zeros_like(rgba)
    out[:, a:b] = f
    return out


def cut_armor(tier):
    folder = os.path.join(SRC, f"armor{tier}")
    # optional counts.json: frames per strip if not the default; "deathTravel": false pins the
    # fall in place too (for strips where Gemini spaced the falling figures unevenly)
    counts_path = os.path.join(folder, "counts.json")
    counts = json.load(open(counts_path)) if os.path.exists(counts_path) else {}
    hands_path = os.path.join(folder, "hands.json")
    hands = json.load(open(hands_path)) if os.path.exists(hands_path) else {}
    strips = {}
    for action, (n, ref, ratio) in ACTIONS.items():
        n = counts.get(action, n)
        path = os.path.join(folder, action + ".jpg")
        if not os.path.exists(path):
            continue
        rgba = key_green(np.asarray(Image.open(path).convert("RGB")))
        masks = split_figures(rgba[..., 3], n)
        frames, segs = [], []
        for m in masks:
            f = rgba.copy()
            f[..., 3] = np.where(m, f[..., 3], 0)
            xs = np.where(m.any(0))[0]
            a, b = int(xs.min()), int(xs.max()) + 1
            segs.append((a, b))
            frames.append((a, b, f[:, a:b]))
        heights = [np.ptp(np.where((f[..., 3] > 128).any(1))[0]) for _, _, f in frames]
        ref_h = (np.median(heights) if ref is None else heights[ref]) / ratio
        ground = max(np.where((f[..., 3] > 128).any(1))[0].max() for _, _, f in frames)
        strips[action] = dict(rgba=rgba, segs=segs, frames=[full_frame(rgba, a, b, f) for a, b, f in frames], ref_h=float(ref_h), ground=ground, n=n)

    info = {}
    for action, s in strips.items():
        k = PPU * HERO_HEIGHT_UNITS / s["ref_h"]   # source px -> sprite px
        W = s["rgba"].shape[1]
        cell = W / s["n"]
        names = []
        torsos = [torso_x(f, s["ground"]) for f in s["frames"]]
        for i, (a, b) in enumerate(s["segs"]):
            # Loops and strikes are drawn in place: pin the chest. A fall travels, so keep the
            # cell-to-cell motion and only line up its first frame.
            travel = action == "death" and counts.get("deathTravel", True)
            cx = cell * (i + 0.5) + (torsos[0] - cell * 0.5) if travel else torsos[i]
            x0, x1 = int(min(a, cx - 10)), int(max(b, cx + 10))
            crop = s["frames"][i][:, x0:x1]
            ys = np.where((crop[..., 3] > 128).any(1))[0]
            y0, y1 = ys.min(), max(ys.max(), s["ground"]) + 1
            crop = crop[y0:y1]
            im = Image.fromarray(crop)
            im = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
            name = f"Hero_A{tier}_{action.capitalize()}_{i}"
            path = os.path.join(OUT, f"Armor{tier}", name + ".png")
            os.makedirs(os.path.dirname(path), exist_ok=True)
            im.save(path)
            pivot = ((cx - x0) / (x1 - x0), 1 - (s["ground"] - y0) / (y1 - y0))
            write_meta(path, pivot)
            names.append(name)
            grips = hands.get(action, [])
            if i < len(grips):
                save_fists(im, pivot, grips[i], path.replace(".png", "_Fists.png"))
        info[action] = dict(frames=names, scale=round(float(k), 4))
    return info


WARDROBE = os.path.join(HERE, "..", "..", "Assets", "_Game", "Resources", "Player", "HeroWardrobe.asset")
WARDROBE_SCRIPT_GUID = "7385a426b3264f2f9cde8c606c73f643"
ART = os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Characters", "Hero")


def sprite_ref(rel_png):
    for line in open(os.path.join(ART, rel_png + ".meta")):
        if line.startswith("guid:"):
            return "{fileID: 21300000, guid: %s, type: 3}" % line.split()[1]
    raise ValueError(rel_png)


def grip(v, k=1.0):
    """[x, y, angle, layer] in sprite px -> Unity units."""
    return "{x: %.4f, y: %.4f, z: %g, w: %g}" % (v[0] / PPU, v[1] / PPU, v[2], v[3])


def write_wardrobe(result):
    """Writes Resources/Player/HeroWardrobe.asset: frames + grips per armor, shields, swords."""
    out = ["%YAML 1.1", "%TAG !u! tag:unity3d.com,2011:", "--- !u!114 &11400000", "MonoBehaviour:",
           "  m_ObjectHideFlags: 0", "  m_CorrespondingSourceObject: {fileID: 0}", "  m_PrefabInstance: {fileID: 0}",
           "  m_PrefabAsset: {fileID: 0}", "  m_GameObject: {fileID: 0}", "  m_Enabled: 1", "  m_EditorHideFlags: 0",
           "  m_Script: {fileID: 11500000, guid: %s, type: 3}" % WARDROBE_SCRIPT_GUID, "  m_Name: HeroWardrobe",
           "  m_EditorClassIdentifier: Assembly-CSharp::SilentBlade.Player.HeroWardrobe", "  armorTiers:"]
    for tier, armor in enumerate(ITEMS["armors"]):
        out += [f"  - id: {armor['id']}", f"    shield: {sprite_ref('Shields/' + armor['shield'] + '.png')}", "    frames:"]
        info = result.get(f"armor{tier}", {})
        hands_path = os.path.join(SRC, f"armor{tier}", "hands.json")
        hands = json.load(open(hands_path)) if os.path.exists(hands_path) else {}
        for action in ACTIONS:
            frames = info.get(action, {}).get("frames", [])
            h = hands.get(action, [])
            out.append(f"      {action}:")
            if not frames:
                out += ["        frames: []", "        fists: []", "        weapon: []", "        shield: []"]
                continue
            out.append("        frames:")
            out += [f"        - {sprite_ref(f'Frames/Armor{tier}/{n}.png')}" for n in frames]
            fists = [f"Frames/Armor{tier}/{n}_Fists.png" for n in frames]
            if all(os.path.exists(os.path.join(ART, f)) for f in fists):
                out.append("        fists:")
                out += [f"        - {sprite_ref(f)}" for f in fists]
            else:
                out.append("        fists: []")
            for key, name in (("w", "weapon"), ("s", "shield")):
                if len(h) == len(frames):
                    out.append(f"        {name}:")
                    out += [f"        - {grip(f[key])}" for f in h]
                else:
                    out.append(f"        {name}: []")
    out.append("  weaponTiers:")
    for w in ITEMS["weaponTiers"]:
        out += [f"  - id: {w['id']}", f"    sprite: {sprite_ref('Weapons/' + w['sprite'] + '.png')}"]
    out.append("  darkStrikeTint: {r: 1, g: 0.55, b: 0.3, a: 1}")
    open(WARDROBE, "w").write("\n".join(out) + "\n")


def main():
    result = {}
    for d in sorted(os.listdir(SRC)):
        if d.startswith("armor"):
            result[d] = cut_armor(int(d[5:]))
    json.dump(result, open(os.path.join(HERE, "frames_layout.json"), "w"), indent=1)
    write_wardrobe(result)
    for k, v in result.items():
        print(k, {a: (len(x["frames"]), x["scale"]) for a, x in v.items()})


if __name__ == "__main__":
    main()
