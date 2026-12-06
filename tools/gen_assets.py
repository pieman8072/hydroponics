"""Generate the assets for Hydroponics (shapes, textures, block/item types, recipes, lang, modicon).

Usage: python3 tools/gen_assets.py <repo_root>   (re-run after editing; do not hand-edit the generated files)

Shape coordinates are in voxels (16 = one block). The tray is 15 voxels tall like vanilla farmland, because vanilla
draws crops 1/16 lower on any BlockFarmland.
"""
import json, os, random, struct, sys, zlib

ROOT = sys.argv[1]
MODID = "hydroponics"
A = os.path.join(ROOT, "assets", MODID)


def w(path, obj):
    full = os.path.join(A, path)
    os.makedirs(os.path.dirname(full), exist_ok=True)
    with open(full, "w", encoding="utf-8") as f:
        json.dump(obj, f, indent=2, ensure_ascii=False)
        f.write("\n")


# ---------------------------------------------------------------- textures
def png_bytes(pixels):
    h = len(pixels); wd = len(pixels[0])
    raw = b"".join(b"\x00" + bytes(c for px in row for c in px) for row in pixels)

    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", wd, h, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def png(path, pixels, root=None):
    full = path if root else os.path.join(A, "textures", path)
    os.makedirs(os.path.dirname(full) or ".", exist_ok=True)
    with open(full, "wb") as f:
        f.write(png_bytes(pixels))


def clamp(v):
    return max(0, min(255, int(v)))


rng = random.Random(11)


def tex(fn, size=16):
    return [[fn(x, y) for x in range(size)] for y in range(size)]


def planks(x, y):
    # three horizontal boards with dark seams and a little grain
    base = (150, 108, 62)
    seam = y in (0, 5, 10, 15)
    d = rng.randint(-8, 8) + (6 if (x * 7 + y * 3) % 11 == 0 else 0)
    if seam:
        return (clamp(base[0] - 45), clamp(base[1] - 38), clamp(base[2] - 25), 255)
    return (clamp(base[0] + d), clamp(base[1] + d * 0.8), clamp(base[2] + d * 0.5), 255)


PEBBLES = [((gx * 4 + 2 + rng.randint(-1, 1)) % 16, (gy * 4 + 2 + rng.randint(-1, 1)) % 16, rng.choice((1.6, 2.0, 2.3)))
           for gx in range(4) for gy in range(4)]


def pebbles(x, y):
    # expanded clay pebbles: round orange-brown balls with a highlight, dark gaps between them
    best = None
    for px, py, r in PEBBLES:
        dx = min(abs(x - px), 16 - abs(x - px)); dy = min(abs(y - py), 16 - abs(y - py))
        d = (dx * dx + dy * dy) ** 0.5 / r
        if d < 1 and (best is None or d < best[0]):
            sx = 1 if ((x - px) % 16) > 8 else -1
            best = (d, dx, dy)
    if best is None:
        return (62, 40, 28, 255)
    d = best[0]
    n = rng.randint(-8, 8)
    shade = 1.15 - 0.45 * d
    return (clamp(190 * shade + n), clamp(108 * shade + n * 0.6), clamp(62 * shade + n * 0.3), 255)


def water(x, y):
    d = rng.randint(-6, 6)
    ripple = 18 if (x + 2 * y) % 7 == 0 else 0
    return (clamp(45 + d + ripple), clamp(110 + d + ripple), clamp(170 + d + ripple), 255)


def lampframe(x, y):
    d = rng.randint(-6, 6)
    rim = -30 if x in (0, 15) or y in (0, 15) else 0
    # copper-coloured frame
    return (clamp(176 + d + rim), clamp(104 + d + rim), clamp(62 + d * 0.5 + rim), 255)


def lampglow(x, y):
    # rows of pink-white LEDs on a light panel
    if x % 3 == 1 and y % 3 == 1:
        return (255, 190, 245, 255)
    d = rng.randint(-4, 4)
    return (clamp(235 + d), clamp(225 + d), clamp(240 + d), 255)


def concentrate(x, y):
    d = rng.randint(-6, 6)
    return (clamp(90 + d), clamp(170 + d), clamp(70 + d), 255)


def cork(x, y):
    d = rng.randint(-10, 10)
    return (clamp(170 + d), clamp(130 + d), clamp(85 + d), 255)


def glassjar(x, y):
    d = rng.randint(-4, 4)
    return (clamp(205 + d), clamp(225 + d), clamp(225 + d), 255)


png("block/traywood.png", tex(planks))
png("block/growmedium.png", tex(pebbles))
png("block/traywater.png", tex(water))
png("block/lampframe.png", tex(lampframe))
png("block/lampglow.png", tex(lampglow))
png("item/concentrate.png", tex(concentrate))
png("item/cork.png", tex(cork))
png("item/jar.png", tex(glassjar))


# ---------------------------------------------------------------- shapes
def box(name, x1, y1, z1, x2, y2, z2, t, faces=None, glow=None, skip=()):
    sx, sy, sz = x2 - x1, y2 - y1, z2 - z1
    tf = faces or {}

    def uv(u1, v1, du, dv):
        return [float(u1), float(v1), float(u1 + max(du, 0.5)), float(v1 + max(dv, 0.5))]
    uvs = {
        "north": uv(16 - x2, 16 - y2, sx, sy), "south": uv(x1, 16 - y2, sx, sy),
        "east": uv(16 - z2, 16 - y2, sz, sy), "west": uv(z1, 16 - y2, sz, sy),
        "up": uv(x1, z1, sx, sz), "down": uv(x1, 16 - z2, sx, sz),
    }
    el = {"name": name, "from": [float(x1), float(y1), float(z1)], "to": [float(x2), float(y2), float(z2)], "faces": {}}
    for f, u in uvs.items():
        if f in skip:
            continue
        face = {"texture": "#" + tf.get(f, t), "uv": u}
        if glow and f in glow:
            face["glow"] = glow[f]
        el["faces"][f] = face
    return el


def shape(textures, elements):
    return {"textureWidth": 16, "textureHeight": 16, "textures": textures, "elements": elements}


TRAY_TEX = {"wood": f"{MODID}:block/traywood", "medium": f"{MODID}:block/growmedium", "water": f"{MODID}:block/traywater"}


def tray(filled):
    els = [
        box("Bottom", 0, 0, 0, 16, 2, 16, "wood"),
        box("WallN", 0, 2, 0, 16, 15, 1, "wood"),
        box("WallS", 0, 2, 15, 16, 15, 16, "wood"),
        box("WallW", 0, 2, 1, 1, 15, 15, "wood"),
        box("WallE", 15, 2, 1, 16, 15, 15, "wood"),
    ]
    if filled:
        els.append(box("Medium", 1, 2, 1, 15, 11, 15, "medium", skip=("down",)))
        els.append(box("Water", 1, 11, 1, 15, 13, 15, "water", skip=("down",)))
    else:
        els.append(box("Medium", 1, 2, 1, 15, 12, 15, "medium", skip=("down",)))
    return shape(TRAY_TEX, els)


w("shapes/block/tray-empty.json", tray(False))
w("shapes/block/tray-filled.json", tray(True))

LAMP_TEX = {"frame": f"{MODID}:block/lampframe", "glow": f"{MODID}:block/lampglow"}


def lamp(ceiling):
    y1, y2, lit = (13, 16, "down") if ceiling else (0, 3, "up")
    return shape(LAMP_TEX, [box("Panel", 1, y1, 1, 15, y2, 15, "frame", faces={lit: "glow"}, glow={lit: 255})])


w("shapes/block/growlamp-ceiling.json", lamp(True))
w("shapes/block/growlamp-floor.json", lamp(False))

w("shapes/item/nutrientconcentrate.json", shape(
    {"jar": f"{MODID}:item/jar", "liquid": f"{MODID}:item/concentrate", "cork": f"{MODID}:item/cork"},
    [
        box("Jar", 5, 0, 5, 11, 7, 11, "jar", faces={"north": "liquid", "south": "liquid", "east": "liquid", "west": "liquid"}),
        box("Neck", 6, 7, 6, 10, 8, 10, "jar"),
        box("Cork", 6.5, 8, 6.5, 9.5, 10, 9.5, "cork"),
    ]))

# ---------------------------------------------------------------- block / item types
HANDBOOK_TRAY = {"extraSections": [{"title": f"{MODID}:handbook-tray-title", "text": f"{MODID}:handbook-tray-text"}]}
HANDBOOK_LAMP = {"extraSections": [{"title": f"{MODID}:handbook-lamp-title", "text": f"{MODID}:handbook-lamp-text"}]}

w("blocktypes/hydroponictray.json", {
    "code": "farmland",
    "class": "hydroponics.HydroponicTray",
    "entityClass": "hydroponics.HydroponicTray",
    "variantgroups": [
        {"code": "type", "states": ["hydroponic"]},
        {"code": "water", "states": ["empty", "filled"]},
    ],
    "attributes": {
        "mapColorCode": "settlement",
        "debuffUnaffectedDrops": ["seeds-*"],
        "liquidBarrierOnSides": [1.0, 1.0, 1.0, 1.0, 1.0, 1.0],
        "fertilizedSound": {"sound": "game:block/dirt", "range": 12},
        "handbook": HANDBOOK_TRAY,
    },
    "creativeinventory": {"general": ["farmland-hydroponic-empty"], MODID: ["farmland-hydroponic-empty"]},
    "shapeByType": {
        "*-empty": {"base": f"{MODID}:block/tray-empty"},
        "*-filled": {"base": f"{MODID}:block/tray-filled"},
    },
    "textures": {k: {"base": v} for k, v in TRAY_TEX.items()},
    "blockmaterial": "Wood",
    "drawtype": "json",
    "fertility": 50,
    "replaceable": 500,
    "resistance": 1.5,
    "lightAbsorption": 0,
    "sounds": {"place": "game:block/planks", "break": "game:block/planks", "hit": "game:block/planks", "walk": "game:walk/wood"},
    "sideopaque": {"all": False, "down": True},
    "sidesolid": {"all": True, "up": False},
    "sideao": {"all": True},
    "emitsideao": {"all": False},
    "drops": [{"type": "block", "code": f"{MODID}:farmland-hydroponic-empty", "quantity": {"avg": 1}}],
    "collisionbox": {"x1": 0, "y1": 0, "z1": 0, "x2": 1, "y2": 0.9375, "z2": 1},
    "selectionbox": {"x1": 0, "y1": 0, "z1": 0, "x2": 1, "y2": 0.9375, "z2": 1},
    "heldTpIdleAnimation": "holdbothhandslarge", "heldRightReadyAnimation": "heldblockready", "heldTpUseAnimation": "twohandplaceblock",
    "tpHandTransform": {"translation": {"x": -1.23, "y": -0.91, "z": -0.8}, "rotation": {"x": -2, "y": 25, "z": -78}, "scale": 0.4},
})

w("blocktypes/growlamp.json", {
    "code": "growlamp",
    "class": "hydroponics.GrowLamp",
    "variantgroups": [{"code": "position", "states": ["ceiling", "floor"]}],
    "attributes": {"handbook": HANDBOOK_LAMP},
    "creativeinventory": {"general": ["growlamp-ceiling"], MODID: ["growlamp-ceiling"]},
    "shapeByType": {
        "*-ceiling": {"base": f"{MODID}:block/growlamp-ceiling"},
        "*-floor": {"base": f"{MODID}:block/growlamp-floor"},
    },
    "textures": {k: {"base": v} for k, v in LAMP_TEX.items()},
    "lightHsv": [48, 2, 22],
    "lightAbsorption": 0,
    "blockmaterial": "Metal",
    "drawtype": "json",
    "replaceable": 100,
    "resistance": 1,
    "sounds": {"place": "game:block/glass", "break": "game:block/glass", "hit": "game:block/glass"},
    "sideopaque": {"all": False},
    "sidesolid": {"all": False},
    "emitsideao": {"all": False},
    "drops": [{"type": "block", "code": f"{MODID}:growlamp-ceiling", "quantity": {"avg": 1}}],
    "collisionboxByType": {
        "*-ceiling": {"x1": 0.0625, "y1": 0.8125, "z1": 0.0625, "x2": 0.9375, "y2": 1, "z2": 0.9375},
        "*-floor": {"x1": 0.0625, "y1": 0, "z1": 0.0625, "x2": 0.9375, "y2": 0.1875, "z2": 0.9375},
    },
    "selectionboxByType": {
        "*-ceiling": {"x1": 0.0625, "y1": 0.8125, "z1": 0.0625, "x2": 0.9375, "y2": 1, "z2": 0.9375},
        "*-floor": {"x1": 0.0625, "y1": 0, "z1": 0.0625, "x2": 0.9375, "y2": 0.1875, "z2": 0.9375},
    },
    "guiTransform": {"rotation": {"x": -30, "y": 45, "z": 0}, "origin": {"x": 0.5, "y": 0.9, "z": 0.5}, "scale": 1.3},
})

w("itemtypes/nutrientconcentrate.json", {
    "code": "nutrientconcentrate",
    "maxstacksize": 32,
    "shape": {"base": f"{MODID}:item/nutrientconcentrate"},
    "creativeinventory": {"general": ["*"], MODID: ["*"]},
    "attributes": {"handbook": HANDBOOK_TRAY, "displaycaseable": True, "shelvable": True},
    "guiTransform": {"translation": {"x": 0, "y": 1, "z": 0}, "rotation": {"x": -22, "y": -45, "z": 0},
                     "origin": {"x": 0.5, "y": 0.3, "z": 0.5}, "scale": 2.4},
    "groundTransform": {"origin": {"x": 0.5, "y": 0, "z": 0.5}, "scale": 2.5},
    "tpHandTransform": {"translation": {"x": -0.75, "y": -0.2, "z": -0.6}, "rotation": {"x": 0, "y": 0, "z": 0},
                        "origin": {"x": 0.5, "y": 0, "z": 0.5}, "scale": 0.8},
    "fpHandTransform": {"translation": {"x": 0, "y": 0.2, "z": 0}, "rotation": {"x": 0, "y": -30, "z": 0},
                        "origin": {"x": 0.5, "y": 0.2, "z": 0.5}, "scale": 2.2},
})


# ---------------------------------------------------------------- recipes
def ing(kind, code, q=1):
    return {"type": kind, "code": code, "quantity": q}


w("recipes/grid/hydroponics.json", [
    {
        "ingredientPattern": "PRP,PPP",
        "ingredients": {"P": ing("item", "game:plank-*"), "R": ing("item", "game:resin")},
        "width": 3, "height": 2,
        "output": {"type": "block", "code": f"{MODID}:farmland-hydroponic-empty", "quantity": 1},
    },
    {
        "ingredientPattern": "GGG,CQC",
        "ingredients": {"G": ing("block", "game:glass-plain"), "C": ing("item", "game:ingot-copper"),
                        "Q": ing("item", "game:clearquartz")},
        "width": 3, "height": 2,
        "output": {"type": "block", "code": f"{MODID}:growlamp-ceiling", "quantity": 2},
    },
    {
        "ingredientPattern": "KSB",
        "shapeless": True,
        "ingredients": {"K": ing("item", "game:potash"), "S": ing("item", "game:saltpeter"), "B": ing("item", "game:bonemeal")},
        "width": 3, "height": 1,
        "output": {"type": "item", "code": f"{MODID}:nutrientconcentrate", "quantity": 4},
    },
])

# ---------------------------------------------------------------- lang
w("lang/en.json", {
    "game:tabname-hydroponics": "Hydroponics",
    "block-farmland-hydroponic-*": "Hydroponic tray",
    "blockdesc-farmland-hydroponic-*": "A waterproofed tray of clay pebbles. Plant seeds in it, keep it full of water and feed it nutrient concentrate.",
    "block-growlamp-*": "Grow lamp",
    "blockdesc-growlamp-*": "A bright lamp panel. Crops in hydroponic trays below it grow as if in full sun, even underground.",
    "item-nutrientconcentrate": "Nutrient concentrate",
    "itemdesc-nutrientconcentrate": "Potash, saltpeter and bone meal, ready to dissolve. Right-click a hydroponic tray to add it to the tray's nutrient reserve.",
    "info-water": "Water: {0} / {1} L",
    "info-nowater": "Out of water: pour in a bucket or jug, or put the tray next to water",
    "info-nutrients": "Nutrient reserve: {0}",
    "info-growthbonus": "Hydroponic growth bonus: +{0}%",
    "tray-full": "The tray is already full of water",
    "nutrients-full": "The tray can't hold any more nutrients yet",
    "help-addwater": "Pour in water",
    "help-addnutrients": "Add nutrients",
    "handbook-tray-title": "Growing hydroponically",
    "handbook-tray-text": (
        "Plant seeds in a hydroponic tray just like in farmland. The tray needs no soil, no hoe and no rain.\n\n"
        "Water: right-click the tray (or the crop in it) with a bucket, jug or bowl of fresh water. A tray holds 50 litres "
        "and a growing crop drinks about 1.5 litres a day. A tray next to water, or on top of it, refills itself, so a row "
        "of trays along a channel never runs dry. While it has water the crop is always fully watered.\n\n"
        "Nutrients: a new tray has hardly any. Right-click it with nutrient concentrate (potash, saltpeter and bone meal) to "
        "fill its nutrient reserve; the tray then keeps nitrogen, phosphorus and potassium at a high level by itself until "
        "the reserve runs out. Vanilla fertilisers work too.\n\n"
        "Crops in trays grow 25% faster than in farmland and no weeds sprout in them. Frost and heat still harm crops, so "
        "grow indoors or in a greenhouse in winter. Breaking a tray gives it back empty (the water and nutrients are lost)."),
    "handbook-lamp-title": "Grow lamps",
    "handbook-lamp-text": (
        "Crops in hydroponic trays count lamp light as sunlight. A grow lamp gives very bright light: hung right above a "
        "crop, or up to three blocks higher, it lets the crop grow at full speed with no sun at all, so trays work in cellars "
        "and caves. Click the underside of a block to hang the lamp from it; click the top of a block to stand it on the "
        "floor. Ordinary lamps help too, but they are not bright enough for full speed."),
})

# ---------------------------------------------------------------- modicon (128x128)
def modicon(x, y):
    # dark green background, a tray with water and three sprouts, a lamp bar on top
    bg = (28, 52, 38, 255)
    if 18 <= y < 26 and 20 <= x < 108:
        return (255, 205, 245, 255) if (x // 6) % 2 == 0 else (240, 235, 240, 255)
    if 14 <= y < 18 and 20 <= x < 108:
        return (176, 104, 62, 255)
    if 26 <= y < 70 and 24 <= x < 104:
        # soft light cone
        t = (y - 26) / 44
        return (clamp(28 + 60 * (1 - t)), clamp(52 + 50 * (1 - t)), clamp(38 + 55 * (1 - t)), 255)
    for cx in (40, 64, 88):
        if 60 <= y < 92 and abs(x - cx) <= 2:
            return (80, 170, 60, 255)
        if 62 <= y < 76 and 0 < abs(x - cx) - 2 < 10 and abs((y - 62) - (abs(x - cx) - 2)) <= 2:
            return (110, 200, 80, 255)
    if 88 <= y < 112 and 12 <= x < 116:
        if y < 92 or y >= 108 or x < 16 or x >= 112:
            return (150, 108, 62, 255) if (y % 5) else (110, 75, 40, 255)
        if y < 97:
            return (60, 130, 190, 255)
        return (185, 105, 60, 255) if (x + y) % 4 else (120, 70, 40, 255)
    return bg


png(os.path.join(ROOT, "modicon.png"), [[modicon(x, y) for x in range(128)] for y in range(128)], root=True)
print("assets generated")
