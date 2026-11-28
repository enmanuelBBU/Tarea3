"""Builds every low-poly model of the game (static props + 3 rigged/animated characters) and exports FBX for Unity.

Run (headless):
  python <lpm-skill>/scripts/bl.py --script ArtSource/Blender/build_models.py -- --out ArtSource/Blender/out [--only Name]

All assets share ONE palette (PALETTE below) so Unity can render every prop with a single material.
Metres, Z up, front = -Y (Blender convention; the FBX export converts to Unity axes).
"""
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector, Quaternion

LPM = os.path.join(os.path.expanduser("~"), ".claude", "skills", "blender-lpm-skill", "scripts")
sys.path.insert(0, LPM)
import lpm  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(ARGS[ARGS.index("--out") + 1]) if "--out" in ARGS else os.path.abspath("ArtSource/Blender/out")
ONLY = ARGS[ARGS.index("--only") + 1] if "--only" in ARGS else None
os.makedirs(OUT, exist_ok=True)

PALETTE = [
    # name, hex, metallic, roughness, emission
    ("grass", "#5d9b45", 0, 0.9), ("leaf", "#3f7d3a", 0, 0.85), ("leaf_light", "#74b04c", 0, 0.85), ("pine", "#2c5a3c", 0, 0.85),
    ("bark", "#6b4a2f", 0, 0.9), ("wood", "#a06e3e", 0, 0.8), ("wood_dark", "#5e3f24", 0, 0.8), ("stone", "#a3a39a", 0, 0.9),
    ("stone_dark", "#6c6c66", 0, 0.9), ("berry", "#7b2fbe", 0, 0.4), ("apple", "#d23a2f", 0, 0.45), ("pumpkin", "#e8862a", 0, 0.6),
    ("stem", "#4f6b2a", 0, 0.8), ("gold", "#f5c53a", 1, 0.25, 0.35), ("skin", "#e0ac7e", 0, 0.7), ("shirt", "#3d6fb5", 0, 0.8),
    ("pants", "#4a4038", 0, 0.85), ("straw", "#e3c46c", 0, 0.85), ("white", "#f0ede4", 0, 0.8), ("black", "#1c1a1a", 0, 0.6),
    ("red", "#b8392f", 0, 0.7), ("fur", "#c9b49a", 0, 0.9), ("fur_dark", "#8f7a62", 0, 0.9), ("pink", "#e59aa8", 0, 0.7),
    ("crow", "#2a2c38", 0, 0.6), ("beak", "#e0a030", 0, 0.6), ("crystal", "#7fd6e8", 0, 0.15, 1.2), ("roof", "#a8452f", 0, 0.8),
    ("cloth", "#d8c9a8", 0, 0.9), ("metal", "#8d949c", 1, 0.35), ("teal", "#2f9e8f", 0, 0.4), ("glow", "#ffd27a", 0, 0.5, 2.0),
]
P = None


def new_scene():
    global P
    lpm.reset()
    P = lpm.Palette(PALETTE)


def jitter(ob, amount, seed, keep_base=True):
    """Random vertex offsets so rocks / canopies do not look machine-made (identical verts move together)."""
    rnd = random.Random(seed)
    cache = {}
    for v in ob.data.vertices:
        key = (round(v.co.x, 4), round(v.co.y, 4), round(v.co.z, 4))
        if key not in cache:
            cache[key] = Vector((rnd.uniform(-amount, amount), rnd.uniform(-amount, amount), rnd.uniform(-amount, amount)))
        off = cache[key].copy()
        if keep_base and v.co.z < 0.02:
            off.z = 0
        v.co += off


def export_static(ob):
    if ONLY and ONLY != ob.name:
        return
    lpm.export_unity(ob, os.path.join(OUT, ob.name))


def want(name):
    return ONLY is None or ONLY == name


# ----------------------------------------------------------------------------------------------- static props

def tree_round():
    new_scene()
    trunk = lpm.prism("trunk", 6, 0.24, 2.3, color=P["bark"], radius_top=0.16)
    c1 = lpm.lathe("c1", [(0.0, 0.0), (1.25, 0.35), (1.45, 1.0), (1.1, 1.7), (0.0, 2.1)], segments=8, at=(0, 0, 1.9), color=P["leaf"])
    c2 = lpm.lathe("c2", [(0.0, 0.0), (0.8, 0.25), (0.9, 0.7), (0.0, 1.2)], segments=7, at=(0.55, -0.35, 3.2), color=P["leaf_light"])
    jitter(c1, 0.12, 1, keep_base=False); jitter(c2, 0.1, 2, keep_base=False)
    return lpm.finish("SM_TreeRound", [trunk, c1, c2], P, budget=300)


def tree_pine():
    new_scene()
    trunk = lpm.prism("trunk", 6, 0.2, 1.2, color=P["bark"], radius_top=0.15)
    cones = []
    for i, (r, z, h) in enumerate(((1.35, 0.9, 1.7), (1.05, 1.9, 1.5), (0.75, 2.8, 1.4))):
        c = lpm.prism(f"cone{i}", 8, r, h, at=(0, 0, z), color=P["pine"], radius_top=0.05)
        jitter(c, 0.07, 10 + i, keep_base=False)
        cones.append(c)
    return lpm.finish("SM_TreePine", [trunk, *cones], P, budget=200)


def rock(name, r, h, seed, color="stone"):
    new_scene()
    a = lpm.prism("a", 7, r, h * 0.55, color=P[color], radius_top=r * 0.85)
    b = lpm.prism("b", 7, r * 0.85, h * 0.45, at=(0, 0, h * 0.55), color=P[color], radius_top=r * 0.35, rotate=20)
    jitter(a, r * 0.12, seed); jitter(b, r * 0.12, seed + 1)
    lpm.paint(b, P["stone_dark"], where=lambda c, n, i: i % 3 == 0)
    return lpm.finish(name, [a, b], P, budget=120)


def chair():
    new_scene()
    parts = [lpm.box("seat", (0.48, 0.46, 0.06), at=(0, 0, 0.45), color=P["wood"]),
             lpm.box("back", (0.48, 0.06, 0.55), at=(0, 0.21, 0.51), color=P["wood_dark"])]
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(lpm.box(f"leg{sx}{sy}", (0.06, 0.06, 0.45), at=(sx * 0.19, sy * 0.18, 0), color=P["wood_dark"]))
    return lpm.finish("SM_Chair", parts, P, budget=120)


def table():
    new_scene()
    parts = [lpm.box("top", (1.5, 0.85, 0.07), at=(0, 0, 0.72), color=P["wood"])]
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(lpm.box(f"leg{sx}{sy}", (0.08, 0.08, 0.72), at=(sx * 0.65, sy * 0.33, 0), color=P["wood_dark"]))
    return lpm.finish("SM_Table", parts, P, budget=120)


def berry_bush():
    new_scene()
    parts = []
    for i, (x, y, r, h) in enumerate(((0, 0, 0.75, 0.95), (0.45, 0.2, 0.5, 0.7), (-0.4, -0.15, 0.55, 0.75))):
        b = lpm.lathe(f"b{i}", [(0.0, 0.0), (r * 0.85, 0.05), (r, h * 0.45), (r * 0.6, h * 0.85), (0.0, h)], segments=7, at=(x, y, 0), color=P["leaf"])
        jitter(b, 0.06, 30 + i)
        parts.append(b)
    rnd = random.Random(5)
    for k in range(7):
        a = rnd.uniform(0, 2 * math.pi)
        z = rnd.uniform(0.3, 0.75)
        parts.append(lpm.box(f"dot{k}", (0.09, 0.09, 0.09), at=(math.cos(a) * 0.7, math.sin(a) * 0.62, z), color=P["berry"]))
    return lpm.finish("SM_BerryBush", parts, P, budget=300)


def fence():
    new_scene()
    parts = []
    for x in (-0.95, 0.95):
        parts.append(lpm.box(f"post{x}", (0.12, 0.12, 1.0), at=(x, 0, 0), color=P["wood_dark"], taper=(0.8, 0.8)))
    for z in (0.35, 0.7):
        parts.append(lpm.box(f"rail{z}", (2.0, 0.06, 0.12), at=(0, 0, z), color=P["wood"]))
    return lpm.finish("SM_Fence", parts, P, budget=80)


def barrel():
    new_scene()
    body = lpm.lathe("body", [(0.0, 0.0), (0.28, 0.0), (0.34, 0.35), (0.28, 0.7), (0.0, 0.7)], segments=10, color=P["wood"])
    bands = [lpm.prism(f"band{z}", 10, r, 0.05, at=(0, 0, z), color=P["metal"]) for z, r in ((0.1, 0.315), (0.55, 0.315))]
    return lpm.finish("SM_Barrel", [body, *bands], P, budget=200)


def crate():
    new_scene()
    s = 0.7
    parts = [lpm.box("core", (s, s, s), color=P["wood"])]
    for sy in (-1, 1):
        parts.append(lpm.box(f"bar_h{sy}", (s + 0.02, 0.03, 0.1), at=(0, sy * (s / 2 + 0.005), 0.3), color=P["wood_dark"]))
        parts.append(lpm.box(f"bar_d{sy}", (0.1, 0.03, s + 0.02), at=(0, sy * (s / 2 + 0.005), -0.01), color=P["wood_dark"]))
    return lpm.finish("SM_Crate", parts, P, budget=80)


def mushroom():
    new_scene()
    stem = lpm.prism("stem", 6, 0.08, 0.25, color=P["white"], radius_top=0.06)
    cap = lpm.lathe("cap", [(0.0, 0.0), (0.24, 0.0), (0.22, 0.08), (0.12, 0.16), (0.0, 0.18)], segments=8, at=(0, 0, 0.22), color=P["red"])
    dots = [lpm.box(f"d{i}", (0.05, 0.05, 0.03), at=(math.cos(i * 2.1) * 0.12, math.sin(i * 2.1) * 0.12, 0.33), color=P["white"]) for i in range(3)]
    return lpm.finish("SM_Mushroom", [stem, cap, *dots], P, budget=120)


def cart():
    new_scene()
    parts = [lpm.box("bed", (1.6, 1.0, 0.12), at=(0, 0, 0.5), color=P["wood"])]
    for sy in (-1, 1):
        parts.append(lpm.box(f"side{sy}", (1.6, 0.08, 0.4), at=(0, sy * 0.46, 0.62), color=P["wood_dark"]))
        w = lpm.prism(f"wheel{sy}", 10, 0.45, 0.08, color=P["wood_dark"])
        lpm.rotate(w, 90, "X"); lpm.move(w, 0.1, sy * 0.58 + (0.04 if sy < 0 else -0.04), 0.45)
        parts.append(w)
        parts.append(lpm.box(f"handle{sy}", (1.0, 0.06, 0.06), at=(-1.25, sy * 0.3, 0.55), color=P["wood_dark"]))
    parts.append(lpm.box("back", (0.08, 1.0, 0.4), at=(0.76, 0, 0.62), color=P["wood_dark"]))
    return lpm.finish("SM_Cart", parts, P, budget=250)


def crystal():
    new_scene()
    parts = []
    for i, (x, y, r, h, tilt) in enumerate(((0, 0, 0.22, 1.1, 0), (0.25, 0.1, 0.15, 0.7, 18), (-0.2, 0.12, 0.14, 0.6, -20), (0.05, -0.22, 0.12, 0.5, 12))):
        c = lpm.prism(f"c{i}", 5, r, h * 0.75, color=P["crystal"], radius_top=r * 0.9)
        tip = lpm.prism(f"t{i}", 5, r * 0.9, h * 0.25, at=(0, 0, h * 0.75), color=P["crystal"], radius_top=0.0)
        for o in (c, tip):
            lpm.rotate(o, tilt, "Y"); lpm.move(o, x, y, 0)
        parts += [c, tip]
    parts.append(lpm.prism("base", 6, 0.38, 0.12, color=P["stone_dark"], radius_top=0.3))
    return lpm.finish("SM_Crystal", parts, P, budget=200)


def log():
    new_scene()
    body = lpm.prism("log", 8, 0.3, 2.0, color=P["bark"])
    lpm.rotate(body, 90, "Y"); lpm.move(body, -1.0, 0, 0.3)
    lpm.paint(body, P["wood"], where=lambda c, n, i: abs(n.x) > 0.9)
    return lpm.finish("SM_Log", [body], P, budget=60)


def berry():
    new_scene()
    b = lpm.lathe("b", [(0.0, 0.0), (0.09, 0.02), (0.13, 0.12), (0.09, 0.22), (0.0, 0.24)], segments=8, color=P["berry"])
    leaf = lpm.box("leaf", (0.08, 0.04, 0.05), at=(0, 0, 0.23), color=P["stem"])
    return lpm.finish("SM_Berry", [b, leaf], P, budget=80)


def apple():
    new_scene()
    a = lpm.lathe("a", [(0.0, 0.02), (0.12, 0.0), (0.19, 0.12), (0.18, 0.26), (0.08, 0.32), (0.0, 0.29)], segments=9, color=P["apple"])
    stem = lpm.box("stem", (0.03, 0.03, 0.1), at=(0, 0, 0.28), color=P["wood_dark"])
    leaf = lpm.box("leaf", (0.12, 0.03, 0.05), at=(0.06, 0, 0.34), color=P["leaf_light"])
    return lpm.finish("SM_Apple", [a, stem, leaf], P, budget=120)


def pumpkin():
    new_scene()
    parts = []
    for i in range(6):
        ang = i * 60
        s = lpm.lathe(f"s{i}", [(0.0, 0.0), (0.16, 0.03), (0.2, 0.22), (0.15, 0.42), (0.0, 0.45)], segments=6, color=P["pumpkin"])
        lpm.move(s, 0.17, 0, 0); lpm.rotate(s, ang, "Z")
        parts.append(s)
    parts.append(lpm.prism("stem", 5, 0.05, 0.16, at=(0, 0, 0.4), color=P["stem"], radius_top=0.03))
    return lpm.finish("SM_Pumpkin", parts, P, budget=350)


def coin():
    new_scene()
    c = lpm.prism("coin", 10, 0.22, 0.06, color=P["gold"])
    mark = lpm.box("mark", (0.08, 0.08, 0.075), at=(0, 0, -0.008), color=P["gold"])
    lpm.rotate(c, 90, "X"); lpm.rotate(mark, 90, "X")
    return lpm.finish("SM_Coin", [c, mark], P, budget=60, ground=True)


def house():
    new_scene()
    W, D, H, T = 8.0, 6.0, 3.0, 0.2
    parts = []
    parts.append(lpm.box("floor", (W, D, 0.15), color=P["wood_dark"]))
    # back wall (+y) with a window gap
    parts.append(lpm.box("back_l", (3.0, T, H), at=(-2.5, D / 2 - T / 2, 0.15), color=P["wood"]))
    parts.append(lpm.box("back_r", (3.0, T, H), at=(2.5, D / 2 - T / 2, 0.15), color=P["wood"]))
    parts.append(lpm.box("back_lo", (2.0, T, 1.0), at=(0, D / 2 - T / 2, 0.15), color=P["wood"]))
    parts.append(lpm.box("back_hi", (2.0, T, 0.8), at=(0, D / 2 - T / 2, 2.35), color=P["wood"]))
    parts.append(lpm.box("win_back", (2.0, 0.05, 1.2), at=(0, D / 2 - T / 2, 1.15), color=P["glow"]))
    # front wall (-y) with a door gap of 1.8 m in the middle
    parts.append(lpm.box("front_l", (3.1, T, H), at=(-2.45, -D / 2 + T / 2, 0.15), color=P["wood"]))
    parts.append(lpm.box("front_r", (3.1, T, H), at=(2.45, -D / 2 + T / 2, 0.15), color=P["wood"]))
    parts.append(lpm.box("front_top", (1.8, T, 0.6), at=(0, -D / 2 + T / 2, 2.55), color=P["wood"]))
    # side walls with windows
    for sx in (-1, 1):
        x = sx * (W / 2 - T / 2)
        parts.append(lpm.box(f"side_a{sx}", (T, 2.0, H), at=(x, -1.6, 0.15), color=P["wood"]))
        parts.append(lpm.box(f"side_b{sx}", (T, 2.0, H), at=(x, 1.6, 0.15), color=P["wood"]))
        parts.append(lpm.box(f"side_lo{sx}", (T, 1.6, 1.0), at=(x, 0, 0.15), color=P["wood"]))
        parts.append(lpm.box(f"side_hi{sx}", (T, 1.6, 0.8), at=(x, 0, 2.35), color=P["wood"]))
        parts.append(lpm.box(f"win{sx}", (0.05, 1.6, 1.2), at=(x, 0, 1.15), color=P["glow"]))
    # corner logs
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(lpm.box(f"corner{sx}{sy}", (0.3, 0.3, H + 0.05), at=(sx * (W / 2 - 0.1), sy * (D / 2 - 0.1), 0.12), color=P["wood_dark"]))
    # gable roof: two slabs + two triangular gables
    RH = 2.0
    ang = math.degrees(math.atan2(RH, D / 2 + 0.4))
    slope_len = math.hypot(D / 2 + 0.4, RH) + 0.1
    for sy in (-1, 1):
        slab = lpm.box(f"roof{sy}", (W + 0.8, slope_len, 0.18), color=P["roof"])
        lpm.move(slab, 0, -slope_len / 2, 0)
        lpm.rotate(slab, ang, "X")
        if sy > 0:
            lpm.rotate(slab, 180, "Z")
        lpm.move(slab, 0, 0, H + 0.15 + RH)
        parts.append(slab)
    for sx in (-1, 1):
        g = lpm.sweep(f"gable{sx}", [(-D / 2, 0), (D / 2, 0), (0, RH)], T, color=P["wood_dark"], axis="y")
        lpm.rotate(g, 90, "Z"); lpm.move(g, sx * (W / 2 - T / 2), 0, H + 0.15)
        parts.append(g)
    parts.append(lpm.box("chimney", (0.6, 0.6, 2.2), at=(2.4, 1.2, H + 1.0), color=P["stone_dark"]))
    parts.append(lpm.box("step", (2.2, 0.8, 0.15), at=(0, -D / 2 - 0.4, 0), color=P["stone"]))
    return lpm.finish("SM_House", parts, P, budget=900)


def bed():
    new_scene()
    parts = [lpm.box("frame", (1.1, 2.1, 0.35), color=P["wood_dark"]),
             lpm.box("mattress", (1.0, 1.95, 0.18), at=(0, 0.02, 0.35), color=P["cloth"]),
             lpm.box("blanket", (1.04, 1.25, 0.2), at=(0, -0.35, 0.35), color=P["red"]),
             lpm.box("pillow", (0.7, 0.35, 0.12), at=(0, 0.75, 0.53), color=P["white"]),
             lpm.box("head", (1.1, 0.1, 0.9), at=(0, 1.02, 0), color=P["wood"])]
    return lpm.finish("SM_Bed", parts, P, budget=120)


def workbench():
    new_scene()
    parts = [lpm.box("top", (1.8, 0.8, 0.1), at=(0, 0, 0.85), color=P["wood"]),
             lpm.box("shelf", (1.7, 0.7, 0.06), at=(0, 0, 0.25), color=P["wood_dark"]),
             lpm.box("board", (1.8, 0.08, 1.1), at=(0, 0.36, 0.95), color=P["wood_dark"]),
             lpm.box("paper1", (0.4, 0.02, 0.5), at=(-0.5, 0.31, 1.25), color=P["cloth"]),
             lpm.box("paper2", (0.4, 0.02, 0.4), at=(0.1, 0.31, 1.4), color=P["white"]),
             lpm.box("jar", (0.18, 0.18, 0.25), at=(0.6, -0.1, 0.95), color=P["gold"]),
             lpm.box("hammer_h", (0.4, 0.05, 0.05), at=(-0.3, -0.1, 0.95), color=P["wood"]),
             lpm.box("hammer_m", (0.08, 0.14, 0.08), at=(-0.1, -0.1, 0.95), color=P["metal"])]
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(lpm.box(f"leg{sx}{sy}", (0.08, 0.08, 0.85), at=(sx * 0.8, sy * 0.32, 0), color=P["wood_dark"]))
    return lpm.finish("SM_Workbench", parts, P, budget=200)


def vacuum():
    new_scene()
    tank = lpm.prism("tank", 8, 0.16, 0.55, color=P["teal"])
    lpm.rotate(tank, 90, "X"); lpm.move(tank, 0, 0.3, 0.2)
    cap = lpm.prism("cap", 8, 0.17, 0.06, color=P["metal"])
    lpm.rotate(cap, 90, "X"); lpm.move(cap, 0, 0.33, 0.2)
    nozzle = lpm.prism("nozzle", 8, 0.07, 0.5, color=P["metal"], radius_top=0.11)
    lpm.rotate(nozzle, 90, "X"); lpm.move(nozzle, 0, -0.22, 0.2)
    grip = lpm.box("grip", (0.06, 0.25, 0.06), at=(0, 0.1, 0.36), color=P["black"])
    light = lpm.box("light", (0.06, 0.06, 0.04), at=(0, 0.45, 0.36), color=P["glow"])
    return lpm.finish("SM_Vacuum", [tank, cap, nozzle, grip, light], P, budget=150, center=True)


def stump():
    new_scene()
    s = lpm.prism("s", 7, 0.42, 0.45, color=P["bark"], radius_top=0.36)
    lpm.paint(s, P["wood"], where=lambda c, n, i: n.z > 0.5)
    roots = [lpm.box(f"r{i}", (0.5, 0.14, 0.12), at=(math.cos(i * 2.2) * 0.4, math.sin(i * 2.2) * 0.4, 0), color=P["bark"]) for i in range(3)]
    for i, r in enumerate(roots):
        lpm.rotate(r, math.degrees(i * 2.2), "Z", about=(math.cos(i * 2.2) * 0.4, math.sin(i * 2.2) * 0.4, 0))
    return lpm.finish("SM_Stump", [s, *roots], P, budget=120)


def lamp_post():
    new_scene()
    parts = [lpm.prism("pole", 6, 0.07, 2.4, color=P["wood_dark"]),
             lpm.box("arm", (0.5, 0.06, 0.06), at=(0.22, 0, 2.3), color=P["wood_dark"]),
             lpm.box("lamp", (0.22, 0.22, 0.3), at=(0.42, 0, 1.95), color=P["glow"]),
             lpm.box("lamp_top", (0.3, 0.3, 0.06), at=(0.42, 0, 2.25), color=P["metal"])]
    return lpm.finish("SM_LampPost", parts, P, budget=100)


STATIC = [tree_round, tree_pine, lambda: rock("SM_RockSmall", 0.32, 0.35, 41), lambda: rock("SM_RockBig", 1.15, 1.5, 77),
          chair, table, berry_bush, fence, barrel, crate, mushroom, cart, crystal, log, berry, apple, pumpkin, coin, house,
          bed, workbench, vacuum, stump, lamp_post]

# ----------------------------------------------------------------------------------------------- rigged characters


def skin_part(ob, bone):
    vg = ob.vertex_groups.new(name=bone)
    vg.add([v.index for v in ob.data.vertices], 1.0, "REPLACE")
    return ob


def make_armature(name, bones):
    """bones: list of (name, head, tail, parent). Returns the armature object (rest pose)."""
    arm_data = bpy.data.armatures.new(name + "_Rig")
    arm = bpy.data.objects.new(name + "_Rig", arm_data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    arm.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones
    for bname, head, tail, parent in bones:
        b = eb.new(bname)
        b.head = Vector(head); b.tail = Vector(tail); b.roll = 0.0
        if parent:
            b.parent = eb[parent]
            b.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
    return arm


def bind(mesh, arm):
    mesh.parent = arm
    mod = mesh.modifiers.new("Armature", "ARMATURE")
    mod.object = arm


def pose(arm, bone, frame, rot=None, loc=None):
    """rot = list of (axis 'X'|'Y'|'Z' in ARMATURE space, degrees); loc = armature-space offset (metres)."""
    pb = arm.pose.bones[bone]
    rest = pb.bone.matrix_local.to_3x3()
    q = Quaternion()
    for axis, deg in (rot or []):
        q = Quaternion(Vector({"X": (1, 0, 0), "Y": (0, 1, 0), "Z": (0, 0, 1)}[axis]), math.radians(deg)) @ q
    local = (rest.inverted() @ q.to_matrix() @ rest).to_quaternion()
    pb.rotation_quaternion = local
    pb.keyframe_insert("rotation_quaternion", frame=frame)
    off = Vector(loc or (0, 0, 0))
    pb.location = rest.inverted() @ off
    pb.keyframe_insert("location", frame=frame)


def new_action(arm, name, bones):
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    if arm.animation_data is None:
        arm.animation_data_create()
    arm.animation_data.action = act
    return act


def loop_action(arm, name, length, keyer, bones):
    """keyer(t) -> {bone: (rot_list, loc)} for t in [0,1]; writes keys every length/8 frames, last == first."""
    act = new_action(arm, name, bones)
    steps = 8
    for s in range(steps + 1):
        t = (s % steps) / steps
        frame = 1 + round(length * s / steps)
        data = keyer(t)
        for b in bones:
            rot, loc = data.get(b, ([], None))
            pose(arm, b, frame, rot, loc)
    act.frame_range = (1, 1 + length)
    return act


def export_character(name, mesh, arm, actions):
    if ONLY and ONLY != name:
        return
    path = os.path.join(OUT, name + ".fbx")
    arm.animation_data.action = actions[0]
    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = int(max(a.frame_range[1] for a in actions))
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True); arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_NONE",
                             axis_forward="-Z", axis_up="Y", object_types={"ARMATURE", "MESH"}, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                             bake_anim_simplify_factor=0.0, path_mode="COPY", embed_textures=False)
    lpm.save(os.path.join(OUT, name + ".blend"))
    print(f"[char] {name}: {lpm.tri_count(mesh)} tris, actions={[a.name for a in actions]} -> {path}")


def character_player():
    new_scene()
    parts = []
    for sx, bone in ((1, "LegL"), (-1, "LegR")):
        parts.append(skin_part(lpm.box(f"leg{sx}", (0.17, 0.2, 0.68), at=(sx * 0.11, 0, 0.08), color=P["pants"]), bone))
        parts.append(skin_part(lpm.box(f"boot{sx}", (0.19, 0.28, 0.1), at=(sx * 0.11, -0.03, 0), color=P["wood_dark"]), bone))
    parts.append(skin_part(lpm.box("hips", (0.44, 0.27, 0.16), at=(0, 0, 0.7), color=P["pants"]), "Hips"))
    parts.append(skin_part(lpm.box("belt", (0.46, 0.29, 0.06), at=(0, 0, 0.84), color=P["wood_dark"]), "Hips"))
    parts.append(skin_part(lpm.box("torso", (0.44, 0.27, 0.5), at=(0, 0, 0.88), color=P["shirt"], taper=(1.08, 1.0)), "Spine"))
    parts.append(skin_part(lpm.box("scarf", (0.36, 0.3, 0.08), at=(0, 0, 1.35), color=P["red"]), "Spine"))
    parts.append(skin_part(lpm.box("head", (0.32, 0.3, 0.3), at=(0, 0, 1.42), color=P["skin"], taper=(0.92, 0.92)), "Head"))
    parts.append(skin_part(lpm.box("hair", (0.34, 0.12, 0.14), at=(0, 0.1, 1.6), color=P["wood_dark"]), "Head"))
    for sx in (-1, 1):
        parts.append(skin_part(lpm.box(f"eye{sx}", (0.05, 0.02, 0.06), at=(sx * 0.07, -0.153, 1.56), color=P["black"]), "Head"))
    parts.append(skin_part(lpm.box("nose", (0.05, 0.05, 0.05), at=(0, -0.16, 1.5), color=P["skin"]), "Head"))
    parts.append(skin_part(lpm.prism("brim", 10, 0.34, 0.04, at=(0, 0, 1.68), color=P["straw"]), "Head"))
    parts.append(skin_part(lpm.prism("crown", 8, 0.18, 0.15, at=(0, 0, 1.71), color=P["straw"], radius_top=0.15), "Head"))
    parts.append(skin_part(lpm.prism("band", 8, 0.185, 0.04, at=(0, 0, 1.72), color=P["red"]), "Head"))
    for sx, bone in ((1, "ArmL"), (-1, "ArmR")):
        parts.append(skin_part(lpm.box(f"arm{sx}", (0.13, 0.14, 0.5), at=(sx * 0.29, 0, 0.86), color=P["shirt"]), bone))
        parts.append(skin_part(lpm.box(f"hand{sx}", (0.12, 0.12, 0.13), at=(sx * 0.29, 0, 0.73), color=P["skin"]), bone))
    mesh = lpm.finish("SK_Farmer", parts, P, budget=900, ground=False, center=False)
    arm = make_armature("SK_Farmer", [
        ("Hips", (0, 0, 0.78), (0, 0, 0.9), None),
        ("Spine", (0, 0, 0.9), (0, 0, 1.36), "Hips"),
        ("Head", (0, 0, 1.38), (0, 0, 1.8), "Spine"),
        ("ArmL", (0.29, 0, 1.34), (0.29, 0, 0.75), "Spine"),
        ("ArmR", (-0.29, 0, 1.34), (-0.29, 0, 0.75), "Spine"),
        ("LegL", (0.11, 0, 0.76), (0.11, 0, 0.05), "Hips"),
        ("LegR", (-0.11, 0, 0.76), (-0.11, 0, 0.05), "Hips"),
    ])
    bind(mesh, arm)
    bones = ["Hips", "Spine", "Head", "ArmL", "ArmR", "LegL", "LegR"]
    s = lambda t, ph=0.0: math.sin(2 * math.pi * (t + ph))

    def idle(t):
        return {"Hips": ([], (0, 0, -0.012 * (1 - math.cos(2 * math.pi * t)) / 2)),
                "Spine": ([("X", 2.0 * s(t))], None), "Head": ([("X", -2.5 * s(t, 0.1)), ("Z", 4 * s(t / 1, 0.25) * 0.5)], None),
                "ArmL": ([("Y", -4 - 2 * s(t))], None), "ArmR": ([("Y", 4 + 2 * s(t))], None)}

    def walk(t):
        sw = s(t)
        return {"Hips": ([("Z", 4 * sw)], (0, 0, 0.035 * abs(math.cos(2 * math.pi * t)))),
                "Spine": ([("X", 4.0), ("Z", -3 * sw)], None), "Head": ([("X", -3.0)], None),
                "LegL": ([("X", 32 * sw)], None), "LegR": ([("X", -32 * sw)], None),
                "ArmL": ([("X", -28 * sw), ("Y", -5)], None), "ArmR": ([("X", 28 * sw), ("Y", 5)], None)}

    def hold_idle(t):
        d = idle(t)
        d["ArmL"] = ([("X", -75 - 2 * s(t))], None); d["ArmR"] = ([("X", -75 - 2 * s(t))], None)
        return d

    def hold_walk(t):
        d = walk(t)
        d["ArmL"] = ([("X", -72 - 4 * s(t))], None); d["ArmR"] = ([("X", -72 + 4 * s(t))], None)
        return d

    acts = [loop_action(arm, "Idle", 60, idle, bones), loop_action(arm, "Walk", 24, walk, bones),
            loop_action(arm, "HoldIdle", 60, hold_idle, bones), loop_action(arm, "HoldWalk", 24, hold_walk, bones)]
    export_character("SK_Farmer", mesh, arm, acts)


def character_rabbit():
    new_scene()
    parts = [skin_part(lpm.box("body", (0.26, 0.42, 0.26), at=(0, 0.02, 0.08), color=P["fur"], taper=(0.85, 0.8)), "Body"),
             skin_part(lpm.box("belly", (0.18, 0.3, 0.05), at=(0, 0.02, 0.06), color=P["white"]), "Body"),
             skin_part(lpm.box("tail", (0.1, 0.08, 0.1), at=(0, 0.26, 0.18), color=P["white"]), "Body"),
             skin_part(lpm.box("head", (0.2, 0.2, 0.18), at=(0, -0.22, 0.26), color=P["fur"], taper=(0.85, 0.85)), "Head"),
             skin_part(lpm.box("nose", (0.05, 0.03, 0.04), at=(0, -0.325, 0.33), color=P["pink"]), "Head")]
    for sx in (-1, 1):
        parts.append(skin_part(lpm.box(f"eye{sx}", (0.03, 0.03, 0.04), at=(sx * 0.07, -0.29, 0.36), color=P["black"]), "Head"))
        ear = "EarL" if sx > 0 else "EarR"
        parts.append(skin_part(lpm.box(f"ear{sx}", (0.06, 0.035, 0.26), at=(sx * 0.055, -0.2, 0.43), color=P["fur"], taper=(0.7, 1.0)), ear))
        parts.append(skin_part(lpm.box(f"earin{sx}", (0.035, 0.01, 0.18), at=(sx * 0.055, -0.22, 0.46), color=P["pink"]), ear))
        parts.append(skin_part(lpm.box(f"legf{sx}", (0.06, 0.07, 0.1), at=(sx * 0.08, -0.13, 0), color=P["fur_dark"]), "LegsF"))
        parts.append(skin_part(lpm.box(f"legb{sx}", (0.08, 0.18, 0.08), at=(sx * 0.1, 0.12, 0), color=P["fur_dark"]), "LegsB"))
    mesh = lpm.finish("SK_Rabbit", parts, P, budget=300, ground=False, center=False)
    arm = make_armature("SK_Rabbit", [
        ("Body", (0, 0.1, 0.12), (0, -0.1, 0.12), None),
        ("Head", (0, -0.16, 0.26), (0, -0.16, 0.42), "Body"),
        ("EarL", (0.055, -0.2, 0.43), (0.055, -0.2, 0.68), "Head"),
        ("EarR", (-0.055, -0.2, 0.43), (-0.055, -0.2, 0.68), "Head"),
        ("LegsF", (0, -0.13, 0.12), (0, -0.13, 0.0), "Body"),
        ("LegsB", (0, 0.14, 0.12), (0, 0.14, 0.0), "Body"),
    ])
    bind(mesh, arm)
    bones = ["Body", "Head", "EarL", "EarR", "LegsF", "LegsB"]
    s = lambda t, ph=0.0: math.sin(2 * math.pi * (t + ph))

    def idle(t):
        twitch = 12 * max(0.0, s(t * 2, 0.0)) if t > 0.5 else 0
        return {"Head": ([("X", 4 * s(t * 4))], None), "EarL": ([("Y", -8 - twitch)], None), "EarR": ([("Y", 8)], None),
                "Body": ([], (0, 0, 0.005 * s(t * 2)))}

    def hop(t):
        h = max(0.0, math.sin(math.pi * t))  # 0 -> 1 -> 0 per hop
        return {"Body": ([("X", -18 * math.cos(math.pi * t))], (0, 0, 0.22 * h)),
                "LegsB": ([("X", -45 * h)], None), "LegsF": ([("X", 35 * h)], None),
                "EarL": ([("X", 25 * h)], None), "EarR": ([("X", 25 * h)], None), "Head": ([("X", 8 * h)], None)}

    acts = [loop_action(arm, "Idle", 48, idle, bones), loop_action(arm, "Hop", 18, hop, bones)]
    export_character("SK_Rabbit", mesh, arm, acts)


def character_crow():
    new_scene()
    parts = [skin_part(lpm.box("body", (0.18, 0.34, 0.18), at=(0, 0.02, 0.12), color=P["crow"], taper=(0.8, 0.7)), "Body"),
             skin_part(lpm.box("tail", (0.12, 0.18, 0.03), at=(0, 0.25, 0.16), color=P["crow"], taper=(1.4, 1.0)), "Body"),
             skin_part(lpm.box("head", (0.13, 0.14, 0.13), at=(0, -0.17, 0.25), color=P["crow"]), "Head"),
             skin_part(lpm.box("beak", (0.05, 0.1, 0.04), at=(0, -0.28, 0.29), color=P["beak"], taper=(0.3, 0.3)), "Head")]
    for sx in (-1, 1):
        parts.append(skin_part(lpm.box(f"eye{sx}", (0.02, 0.03, 0.03), at=(sx * 0.066, -0.2, 0.31), color=P["white"]), "Head"))
        parts.append(skin_part(lpm.box(f"leg{sx}", (0.02, 0.02, 0.12), at=(sx * 0.04, 0.0, 0.0), color=P["beak"]), "Body"))
        wing = "WingL" if sx > 0 else "WingR"
        w = lpm.box(f"wing{sx}", (0.32, 0.22, 0.025), at=(sx * 0.25, 0.04, 0.2), color=P["crow"], taper=(1.0, 0.6))
        parts.append(skin_part(w, wing))
    mesh = lpm.finish("SK_Crow", parts, P, budget=200, ground=False, center=False)
    arm = make_armature("SK_Crow", [
        ("Body", (0, 0.15, 0.17), (0, -0.1, 0.17), None),
        ("Head", (0, -0.15, 0.25), (0, -0.15, 0.4), "Body"),
        ("WingL", (0.08, 0.04, 0.21), (0.42, 0.04, 0.21), "Body"),
        ("WingR", (-0.08, 0.04, 0.21), (-0.42, 0.04, 0.21), "Body"),
    ])
    bind(mesh, arm)
    bones = ["Body", "Head", "WingL", "WingR"]
    s = lambda t, ph=0.0: math.sin(2 * math.pi * (t + ph))

    def idle(t):
        peck = 35 * max(0.0, math.sin(2 * math.pi * t * 2)) if t > 0.5 else 0.0
        return {"Head": ([("X", -peck), ("Z", 15 * s(t) if t <= 0.5 else 0)], None),
                "WingL": ([("Z", 80)], None), "WingR": ([("Z", -80)], None)}

    def fly(t):
        f = s(t)
        return {"WingL": ([("Y", -50 * f)], None), "WingR": ([("Y", 50 * f)], None),
                "Body": ([("X", -6)], (0, 0, 0.03 * f)), "Head": ([("X", 6)], None)}

    acts = [loop_action(arm, "Idle", 48, idle, bones), loop_action(arm, "Fly", 12, fly, bones)]
    export_character("SK_Crow", mesh, arm, acts)


if __name__ == "__main__":
    for fn in STATIC:
        new_scene()
        ob = fn()
        export_static(ob)
    for fn, nm in ((character_player, "SK_Farmer"), (character_rabbit, "SK_Rabbit"), (character_crow, "SK_Crow")):
        if want(nm):
            fn()
    print("##DONE##")
