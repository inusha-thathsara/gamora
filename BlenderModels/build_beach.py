import bpy
import bmesh
import math
import os
import random
from mathutils import Vector, Euler, Matrix

random.seed(108)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

# =========================================================
# ART BIBLE PALETTE (matching Player_opening_crate_on_beach)
# =========================================================
def make_mat(name, hex_rgb, roughness=0.88, metallic=0.0, emission=None, emission_strength=0.0):
    r = ((hex_rgb >> 16) & 0xFF) / 255.0
    g = ((hex_rgb >> 8) & 0xFF) / 255.0
    b = (hex_rgb & 0xFF) / 255.0
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (r, g, b, 1.0)
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
        if emission is not None and "Emission Color" in bsdf.inputs:
            er = ((emission >> 16) & 0xFF) / 255.0
            eg = ((emission >> 8) & 0xFF) / 255.0
            eb = (emission & 0xFF) / 255.0
            bsdf.inputs["Emission Color"].default_value = (er, eg, eb, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat

mat_sand_dry   = make_mat("Sand_Dry",       0xDFC697, roughness=0.95)
mat_sand_wet   = make_mat("Sand_Wet",       0xB69666, roughness=0.55)
mat_jungle_gnd = make_mat("Jungle_Ground",  0x7A6848, roughness=0.95)
mat_ship_hull  = make_mat("Ship_WoodDark",  0x4A3122, roughness=0.82)
mat_ship_plank = make_mat("Ship_WoodMid",   0x6B472F, roughness=0.84)
mat_ship_trim  = make_mat("Ship_IronRust",  0x3B3736, roughness=0.72, metallic=0.4)
mat_rock_dark  = make_mat("Rock_Coastal",   0x5A6066, roughness=0.90)
mat_rock_light = make_mat("Rock_Pebble",    0x767873, roughness=0.88)
mat_trunk      = make_mat("Palm_Trunk",     0x6E4C32, roughness=0.92)
mat_coconut    = make_mat("Palm_Coconut",   0x4E331D, roughness=0.80)
mat_leaf_palm  = make_mat("Foliage_Palm",   0x4A7C36, roughness=0.72)
mat_leaf_fern  = make_mat("Foliage_Fern",   0x38662B, roughness=0.76)
mat_leaf_deep  = make_mat("Foliage_Jungle", 0x264D28, roughness=0.80)
mat_mtn_base   = make_mat("Mountain_Green", 0x355C4B, roughness=0.92)
mat_mtn_rock   = make_mat("Mountain_Rock",  0x52646B, roughness=0.90)
mat_tower_iron = make_mat("Tower_Metal",    0x333A40, roughness=0.60, metallic=0.5)
mat_beacon     = make_mat("Tower_Beacon",   0xFFB940, roughness=0.2, emission=0xFFB940, emission_strength=6.0)
mat_cloud      = make_mat("Sky_Cloud",      0xBFD5D6, roughness=0.95)

def get_col(name):
    if name in bpy.data.collections:
        return bpy.data.collections[name]
    col = bpy.data.collections.new(name)
    scene.collection.children.link(col)
    return col

def link_obj(obj, col_name):
    col = get_col(col_name)
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    col.objects.link(obj)

def set_flat(obj):
    if obj.type == 'MESH':
        for p in obj.data.polygons:
            p.use_smooth = False

# =========================================================
# 1. BEACH TERRAIN (multi-material: Wet Sand / Dry Sand / Jungle Floor)
# Coordinate convention:
#   +Y = inland toward Jungle & distant Mountain Tower (exports to Unity +Z)
#   -Y = ocean shoreline (exports to Unity -Z)
#   -X = left cove (Shipwreck)
#   +X = right cove (Palms & Rocks)
# =========================================================
def terrain_height(x, y):
    # Curved cove shoreline: water curves inward near center-front
    shore_y = -6.0 + 0.008 * (x * x)
    dy = y - shore_y
    if dy < 0.0:
        base = dy * 0.16
    else:
        base = dy * 0.065 + (max(0.0, dy - 18.0) ** 1.35) * 0.04

    # Raised rocky headlands flanking left & right
    side = max(0.0, (abs(x) - 22.0) / 14.0)
    headland = (side ** 2) * 4.5

    # Natural sand ripples (flattened in central crate clearing around x in [-6,6], y in [2,12])
    undulation = (math.sin(x * 0.17) * math.cos(y * 0.15) * 0.38 +
                  math.sin(x * 0.33 + y * 0.25) * 0.16)
    d_clear = math.hypot(x, y - 6.0)
    clear_w = min(1.0, max(0.15, (d_clear - 5.0) / 10.0))
    return base + headland + undulation * clear_w

mesh = bpy.data.meshes.new("BeachTerrainMesh")
bm = bmesh.new()
bmesh.ops.create_grid(bm, x_segments=56, y_segments=56, size=48.0)
for v in bm.verts:
    # Subtle jitter on interior grid vertices for organic low-poly triangulation
    if abs(v.co.x) < 46.0 and abs(v.co.y) < 46.0:
        v.co.x += random.uniform(-0.35, 0.35)
        v.co.y += random.uniform(-0.35, 0.35)
    v.co.z = terrain_height(v.co.x, v.co.y)

bmesh.ops.triangulate(bm, faces=bm.faces)
bm.to_mesh(mesh)
bm.free()

terrain = bpy.data.objects.new("BeachTerrain", mesh)
terrain.data.materials.append(mat_sand_dry)   # 0
terrain.data.materials.append(mat_sand_wet)   # 1
terrain.data.materials.append(mat_jungle_gnd) # 2

for poly in terrain.data.polygons:
    poly.use_smooth = False
    c = poly.center
    if c.z < 0.32:
        poly.material_index = 1  # Wet shoreline sand
    elif c.y > 21.0 + math.sin(c.x * 0.25) * 2.5:
        poly.material_index = 2  # Jungle edge dirt/grass
    else:
        poly.material_index = 0  # Dry golden beach sand

link_obj(terrain, "Terrain")

# =========================================================
# 2. WRECKED WOODEN SHIP (curved boat hull, broken ribs, bowsprit, cabin, debris)
# Placed on left shoreline (-11, -5.5), angled gracefully into the beach
# =========================================================
def build_wooden_shipwreck():
    root = bpy.data.objects.new("Shipwreck_Root", None)
    root.location = (-12.5, -5.0, -0.25)
    root.rotation_euler = Euler((math.radians(-6), math.radians(22), math.radians(-32)), 'XYZ')
    link_obj(root, "Shipwreck")

    # Lofted wooden boat hull (11 stations from stern -8m to pointed prow +9m)
    hull_mesh = bpy.data.meshes.new("ShipHullMesh")
    bm = bmesh.new()
    stations = [
        (-8.0, 1.8, 0.5, 2.2),
        (-6.0, 2.5, 0.2, 2.5),
        (-3.5, 2.9, 0.0, 2.6),
        (-1.0, 3.0, 0.0, 2.6),
        ( 1.5, 2.8, 0.0, 2.7),
        ( 4.0, 2.2, 0.2, 2.9),
        ( 6.2, 1.2, 0.6, 3.2),
        ( 8.2, 0.15, 1.3, 3.7),
    ]
    rings = []
    for y, half_w, keel_z, rail_z in stations:
        # 7 profile points: port rail -> port mid -> port bilge -> keel -> stbd bilge -> stbd mid -> stbd rail
        # Starboard side breaks lower near middle (y between -2 and +3) to look shipwrecked!
        stbd_drop = 1.15 if (-2.5 <= y <= 3.0) else 0.0
        pts = [
            (-half_w,          y, rail_z),
            (-half_w * 0.92,   y, (keel_z + rail_z) * 0.52),
            (-half_w * 0.55,   y, keel_z + 0.35),
            ( 0.0,             y, keel_z),
            ( half_w * 0.55,   y, keel_z + 0.35),
            ( half_w * 0.92,   y, (keel_z + rail_z) * 0.52 - stbd_drop * 0.35),
            ( half_w,          y, rail_z - stbd_drop),
        ]
        rings.append([bm.verts.new(p) for p in pts])

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for j in range(len(r0) - 1):
            bm.faces.new((r0[j], r0[j+1], r1[j+1], r1[j]))
    # Stern transom cap
    bm.faces.new(rings[0])
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.22)
    bm.to_mesh(hull_mesh)
    bm.free()

    hull_obj = bpy.data.objects.new("Ship_Hull", hull_mesh)
    hull_obj.data.materials.append(mat_ship_hull)
    set_flat(hull_obj)
    hull_obj.parent = root
    link_obj(hull_obj, "Shipwreck")

    # Broken wooden hull ribs protruding along the wrecked starboard gap
    for i in range(7):
        ry = -3.2 + i * 1.15
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(2.35 - abs(ry)*0.08, ry, 2.0 + random.uniform(-0.15, 0.35)))
        rib = bpy.context.active_object
        rib.name = f"Ship_Rib_{i:02d}"
        rib.scale = (0.18, 0.22, random.uniform(1.3, 2.2))
        rib.rotation_euler = Euler((random.uniform(-0.1, 0.1), math.radians(-16), 0))
        rib.data.materials.append(mat_ship_plank)
        set_flat(rib)
        rib.parent = root
        link_obj(rib, "Shipwreck")

    # Slanted deck planks inside hull
    for i in range(9):
        py = -6.8 + i * 1.45
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, py, 1.95))
        dp = bpy.context.active_object
        dp.name = f"Ship_DeckPlank_{i:02d}"
        w = 4.6 if abs(py) < 4 else 3.2
        dp.scale = (w, 1.25, 0.14)
        dp.data.materials.append(mat_ship_plank)
        set_flat(dp)
        dp.parent = root
        link_obj(dp, "Shipwreck")

    # Stern wheelhouse cabin (low-poly wooden cabin with roof overhang)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, -5.6, 3.2))
    cab = bpy.context.active_object
    cab.name = "Ship_Cabin"
    cab.scale = (3.4, 3.2, 2.3)
    cab.data.materials.append(mat_ship_plank)
    set_flat(cab)
    cab.parent = root
    link_obj(cab, "Shipwreck")

    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, -5.6, 4.45))
    roof = bpy.context.active_object
    roof.name = "Ship_CabinRoof"
    roof.scale = (3.9, 3.7, 0.22)
    roof.data.materials.append(mat_ship_hull)
    set_flat(roof)
    roof.parent = root
    link_obj(roof, "Shipwreck")

    # Angled Bowsprit sticking forward from the prow
    bpy.ops.mesh.primitive_cone_add(vertices=7, radius1=0.20, radius2=0.07, depth=5.2, location=(0.0, 9.8, 4.3))
    sprit = bpy.context.active_object
    sprit.name = "Ship_Bowsprit"
    sprit.rotation_euler = Euler((math.radians(-68), 0, 0))
    sprit.data.materials.append(mat_ship_plank)
    set_flat(sprit)
    sprit.parent = root
    link_obj(sprit, "Shipwreck")

    # Broken Main Mast + Cross Yardarm
    bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.24, radius2=0.14, depth=7.5, location=(0.0, 0.4, 5.2))
    mast = bpy.context.active_object
    mast.name = "Ship_MainMast"
    mast.rotation_euler = Euler((math.radians(8), math.radians(-12), 0))
    mast.data.materials.append(mat_ship_hull)
    set_flat(mast)
    mast.parent = root
    link_obj(mast, "Shipwreck")

    bpy.ops.mesh.primitive_cylinder_add(vertices=7, radius=0.09, depth=5.4, location=(-0.5, 0.8, 7.0))
    yard = bpy.context.active_object
    yard.name = "Ship_Yardarm"
    yard.rotation_euler = Euler((0, math.radians(78), math.radians(15)))
    yard.data.materials.append(mat_ship_plank)
    set_flat(yard)
    yard.parent = root
    link_obj(yard, "Shipwreck")

    # Washed-up planks & wooden barrels on the beach sand
    for i, (px, py, yaw) in enumerate([(-6.2, -1.2, 0.35), (-4.5, 1.5, -0.8), (-7.8, 2.4, 1.05), (-2.8, -2.6, 0.15), (4.2, -2.0, -0.4)]):
        pz = terrain_height(px, py) + 0.05
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(px, py, pz))
        p = bpy.context.active_object
        p.name = f"Debris_Plank_{i:02d}"
        p.scale = (0.32, random.uniform(1.8, 2.8), 0.07)
        p.rotation_euler = Euler((random.uniform(-0.07, 0.07), random.uniform(-0.07, 0.07), yaw))
        p.data.materials.append(mat_ship_plank)
        set_flat(p)
        link_obj(p, "Shipwreck")

    for i, (bx, by) in enumerate([(-6.8, -2.8), (-3.8, 2.4), (-8.5, 0.2)]):
        bz = terrain_height(bx, by) + 0.36
        bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.38, depth=0.95, location=(bx, by, bz))
        b_obj = bpy.context.active_object
        b_obj.name = f"Debris_Barrel_{i:02d}"
        b_obj.rotation_euler = Euler((math.radians(random.choice([0, 82])), random.uniform(-0.15, 0.15), random.uniform(0, 3)))
        b_obj.data.materials.append(mat_ship_hull)
        set_flat(b_obj)
        link_obj(b_obj, "Shipwreck")

build_wooden_shipwreck()

# =========================================================
# 3. SCULPTED LOW-POLY PALM TREES (tapered arched fronds + coconuts!)
# =========================================================
def build_palm_frond_mesh(name):
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    # 7 longitudinal segments along +Y with arching droop and tapered diamond width
    segs = [
        (0.0,  0.06,  0.00),
        (0.45, 0.28,  0.22),
        (1.05, 0.44,  0.34),
        (1.75, 0.46,  0.26),
        (2.45, 0.36, -0.05),
        (3.05, 0.18, -0.52),
        (3.45, 0.02, -0.95),
    ]
    rows = []
    for y, hw, z in segs:
        # 3 verts across width: left tip (droops slightly), center spine (raised ridge), right tip
        v_l = bm.verts.new((-hw, y, z - hw * 0.28))
        v_c = bm.verts.new((0.0, y, z + 0.06))
        v_r = bm.verts.new(( hw, y, z - hw * 0.28))
        rows.append((v_l, v_c, v_r))
    for i in range(len(rows) - 1):
        l0, c0, r0 = rows[i]
        l1, c1, r1 = rows[i + 1]
        bm.faces.new((l0, c0, c1, l1))
        bm.faces.new((c0, r0, r1, c1))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.03)
    bm.to_mesh(mesh)
    bm.free()
    return mesh

frond_mesh_shared = build_palm_frond_mesh("PalmFrondMesh")
frond_mesh_shared.materials.append(mat_leaf_palm)
for p in frond_mesh_shared.polygons:
    p.use_smooth = False

def add_palm_tree(idx, x, y, height=7.0, lean_dir=0.0):
    z = terrain_height(x, y) - 0.2
    root = bpy.data.objects.new(f"PalmTree_{idx:02d}", None)
    root.location = (x, y, z)
    root.rotation_euler = Euler((0, 0, lean_dir))
    link_obj(root, "Vegetation")

    # Ringed, flared curved trunk
    segs = 8
    cur_pos = Vector((0, 0, 0))
    lean_rate = random.uniform(0.08, 0.16)
    for s in range(segs):
        seg_h = height / segs
        r_bot = 0.36 - s * 0.028 if s == 0 else 0.28 - s * 0.018
        r_top = 0.25 - s * 0.018
        ang = s * lean_rate
        bpy.ops.mesh.primitive_cone_add(vertices=7, radius1=r_bot, radius2=r_top, depth=seg_h * 1.12)
        seg = bpy.context.active_object
        seg.name = f"Palm_{idx:02d}_Seg_{s}"
        seg.location = cur_pos + Vector((math.sin(ang) * seg_h * 0.5, 0, seg_h * 0.5))
        seg.rotation_euler = Euler((0, ang, 0))
        seg.data.materials.append(mat_trunk)
        set_flat(seg)
        seg.parent = root
        link_obj(seg, "Vegetation")
        cur_pos += Vector((math.sin(ang) * seg_h, 0, math.cos(ang) * seg_h))

    # 3 Coconuts under crown
    for c_i in range(3):
        ca = (c_i / 3.0) * math.tau
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.16,
            location=cur_pos + Vector((math.cos(ca)*0.22, math.sin(ca)*0.22, -0.18)))
        coco = bpy.context.active_object
        coco.name = f"Palm_{idx:02d}_Coco_{c_i}"
        coco.data.materials.append(mat_coconut)
        set_flat(coco)
        coco.parent = root
        link_obj(coco, "Vegetation")

    # 9 arched sculpted palm fronds (lower tier + upper tier)
    for f in range(9):
        yaw = (f / 9.0) * math.tau + random.uniform(-0.18, 0.18)
        pitch = math.radians(random.uniform(-12, 18))
        frond = bpy.data.objects.new(f"Palm_{idx:02d}_Frond_{f}", frond_mesh_shared.copy())
        frond.location = cur_pos
        frond.rotation_euler = Euler((pitch, 0, yaw))
        sc = random.uniform(0.85, 1.15)
        frond.scale = (sc, sc, sc)
        frond.parent = root
        link_obj(frond, "Vegetation")

palm_specs = [
    (-19,  8, 6.8, -0.4), (-14, 14, 7.6, -0.2), (-9, 19, 6.5,  0.3), (-22, 18, 8.0, -0.6),
    ( 11,  6, 6.4,  2.6), ( 15, 11, 7.5,  2.9), (12, 17, 7.0,  2.4), ( 19, 15, 8.2,  3.1),
    (  8, 22, 7.2,  2.2), ( -7, 24, 7.8,  0.4), (16, 24, 8.4,  2.8), (-16, 25, 7.4, -0.3),
    ( -4, 28, 8.0,  0.8), (  5, 29, 7.6,  2.1), (-24, 26, 7.2, -0.5), ( 24, 22, 7.8,  3.0),
]
for i, (px, py, ph, ldir) in enumerate(palm_specs):
    add_palm_tree(i, px, py, height=ph, lean_dir=ldir)

# =========================================================
# 4. TROPICAL FERN CLUSTERS & JUNGLE BORDER (NO raw spheres!)
# =========================================================
fern_mesh_shared = build_palm_frond_mesh("TropicalFernMesh")
fern_mesh_shared.materials.append(mat_leaf_fern)
for p in fern_mesh_shared.polygons:
    p.use_smooth = False

def add_fern_cluster(idx, x, y, scale=0.45):
    z = terrain_height(x, y) - 0.05
    root = bpy.data.objects.new(f"FernCluster_{idx:02d}", None)
    root.location = (x, y, z)
    link_obj(root, "Vegetation")
    count = random.randint(6, 9)
    for f in range(count):
        yaw = (f / count) * math.tau + random.uniform(-0.2, 0.2)
        pitch = math.radians(random.uniform(18, 42))
        blade = bpy.data.objects.new(f"Fern_{idx:02d}_B{f}", fern_mesh_shared.copy())
        blade.rotation_euler = Euler((pitch, 0, yaw))
        s = scale * random.uniform(0.75, 1.25)
        blade.scale = (s * 1.25, s, s)
        blade.parent = root
        link_obj(blade, "Vegetation")

# Ferns framing the palms and jungle border (leaving a clear path around x in [-3.5, 3.5])
fern_coords = [
    (10, 8, 0.50), (13, 12, 0.55), (9, 16, 0.60), (16, 18, 0.65),
    (-11, 13, 0.50), (-15, 16, 0.58), (-8, 19, 0.55), (-18, 12, 0.52),
    (-5.5, 22, 0.70), (5.5, 22, 0.70), (-8, 25, 0.75), (8, 25, 0.75),
    (-12, 24, 0.80), (12, 24, 0.80), (-16, 27, 0.85), (16, 27, 0.85),
    (-6, 29, 0.80), (6, 29, 0.80), (-20, 22, 0.75), (20, 22, 0.75),
]
for i, (fx, fy, fs) in enumerate(fern_coords):
    add_fern_cluster(i, fx, fy, scale=fs)

# Stylized low-poly jungle canopy trees behind the beach ridge (layered faceted cones on trunks)
def add_jungle_tree(idx, x, y):
    z = terrain_height(x, y) - 0.2
    root = bpy.data.objects.new(f"JungleTree_{idx:02d}", None)
    root.location = (x, y, z)
    link_obj(root, "Vegetation")
    h = random.uniform(4.5, 7.0)
    bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.38, radius2=0.20, depth=h, location=(0, 0, h*0.5))
    tr = bpy.context.active_object
    tr.data.materials.append(mat_trunk)
    set_flat(tr)
    tr.parent = root
    link_obj(tr, "Vegetation")

    for tier in range(3):
        bpy.ops.mesh.primitive_cone_add(vertices=7, radius1=3.2 - tier*0.75, radius2=0.15, depth=3.0 - tier*0.35,
            location=(0, 0, h*0.65 + tier*1.45))
        can = bpy.context.active_object
        can.rotation_euler = Euler((0, 0, tier * 0.6))
        can.data.materials.append(mat_leaf_deep if tier < 2 else mat_leaf_palm)
        set_flat(can)
        can.parent = root
        link_obj(can, "Vegetation")

for i in range(18):
    tx = random.uniform(-30, 30)
    if abs(tx) < 4.8:
        tx = 6.0 if tx >= 0 else -6.0
    ty = random.uniform(26, 38)
    add_jungle_tree(i, tx, ty)

# =========================================================
# 5. ANGULAR COASTAL ROCKS & BEACH PEBBLES
# =========================================================
def add_angular_rock(name, loc, scale, mat):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1.0, location=loc)
    rock = bpy.context.active_object
    rock.name = name
    bm = bmesh.new()
    bm.from_mesh(rock.data)
    for v in bm.verts:
        # Flatten bottom slightly and push faceted ridges
        v.co.x *= 1.0 + random.uniform(-0.28, 0.28)
        v.co.y *= 1.0 + random.uniform(-0.28, 0.28)
        v.co.z *= 0.65 if v.co.z < 0 else (1.0 + random.uniform(-0.2, 0.35))
    bm.to_mesh(rock.data)
    bm.free()
    rock.scale = scale
    rock.rotation_euler = Euler((random.uniform(-0.2, 0.2), random.uniform(-0.2, 0.2), random.uniform(0, math.tau)))
    rock.data.materials.append(mat)
    set_flat(rock)
    link_obj(rock, "Rocks")

boulder_specs = [
    (-22, -4, (3.6, 3.0, 2.4)), (-26, 4, (4.8, 3.8, 3.4)), (-20, -10, (2.8, 2.2, 1.8)),
    ( 20, -4, (3.8, 3.2, 2.6)), ( 25, 5, (5.0, 4.0, 3.6)), ( 17, -9, (2.6, 2.2, 1.6)),
    (  8, -4, (1.5, 1.3, 1.1)), ( 10, -3, (0.9, 0.8, 0.7)),
    (-14,  8, (1.8, 1.4, 1.1)), ( 14, 13, (2.1, 1.6, 1.2)),
    ( -5, 24, (2.0, 1.6, 1.3)), (  5, 24, (2.1, 1.7, 1.4)),
    (-25, 16, (4.2, 3.4, 2.8)), ( 25, 17, (4.4, 3.5, 2.9)),
]
for i, (rx, ry, sc) in enumerate(boulder_specs):
    rz = terrain_height(rx, ry) + sc[2] * 0.22
    add_angular_rock(f"CoastalBoulder_{i:02d}", (rx, ry, rz), sc, mat_rock_dark)

for i in range(32):
    px = random.uniform(-18, 18)
    py = random.uniform(-4, 20)
    pz = terrain_height(px, py) + 0.04
    s = random.uniform(0.14, 0.38)
    add_angular_rock(f"BeachPebble_{i:02d}", (px, py, pz), (s*1.3, s, s*0.55), mat_rock_light)

# =========================================================
# 6. DISTANT VOLCANIC MOUNTAIN PEAK + LATTICE RADIO TOWER + CLOUDS
# (Placed far inland at y = 135m so it rises majestically over the Jungle!)
# =========================================================
def build_distant_mountain_and_tower():
    root = bpy.data.objects.new("DistantIsland_Root", None)
    root.location = (0.0, 135.0, -3.0)
    link_obj(root, "DistantLandmark")

    # Sculpted jagged volcanic mountain peak (NOT a cube!)
    m_mesh = bpy.data.meshes.new("MountainPeakMesh")
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=18, y_segments=18, size=65.0)
    for v in bm.verts:
        d = math.hypot(v.co.x, v.co.y)
        # Main central peak + two flanking sub-peaks
        h1 = max(0.0, 44.0 - d * 0.72)
        h2 = max(0.0, 26.0 - math.hypot(v.co.x - 28.0, v.co.y + 8.0) * 0.68)
        h3 = max(0.0, 22.0 - math.hypot(v.co.x + 30.0, v.co.y + 6.0) * 0.65)
        ridge = math.sin(v.co.x * 0.18) * math.cos(v.co.y * 0.16) * 3.5
        h = max(h1, h2, h3)
        if h > 1.0:
            v.co.z = h + ridge * min(1.0, h / 15.0)
        else:
            v.co.z = -4.0
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(m_mesh)
    bm.free()

    mtn = bpy.data.objects.new("VolcanicMountain", m_mesh)
    mtn.data.materials.append(mat_mtn_base)
    mtn.data.materials.append(mat_mtn_rock)
    for poly in mtn.data.polygons:
        poly.use_smooth = False
        poly.material_index = 1 if poly.center.z > 20.0 else 0
    mtn.parent = root
    link_obj(mtn, "DistantLandmark")

    # Lattice Radio Tower atop the summit (z ~ 44m)
    tower_z = 43.0
    leg_offsets = [(-2.2, -2.2), (2.2, -2.2), (2.2, 2.2), (-2.2, 2.2)]
    for i, (lx, ly) in enumerate(leg_offsets):
        bpy.ops.mesh.primitive_cylinder_add(vertices=5, radius=0.22, depth=22.0,
            location=(lx * 0.55, ly * 0.55, tower_z + 10.5))
        leg = bpy.context.active_object
        leg.name = f"Tower_Leg_{i}"
        leg.rotation_euler = Euler((math.radians(-ly * 2.3), math.radians(lx * 2.3), 0))
        leg.data.materials.append(mat_tower_iron)
        set_flat(leg)
        leg.parent = root
        link_obj(leg, "DistantLandmark")

    # Cross rings & spire
    for level, (rz, rw) in enumerate([(tower_z + 5, 3.4), (tower_z + 11, 2.4), (tower_z + 17, 1.4)]):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, rz))
        ring = bpy.context.active_object
        ring.name = f"Tower_Brace_{level}"
        ring.scale = (rw, rw, 0.35)
        ring.data.materials.append(mat_tower_iron)
        set_flat(ring)
        ring.parent = root
        link_obj(ring, "DistantLandmark")

    bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.35, radius2=0.06, depth=9.0, location=(0, 0, tower_z + 25.5))
    spire = bpy.context.active_object
    spire.name = "Tower_Spire"
    spire.data.materials.append(mat_tower_iron)
    set_flat(spire)
    spire.parent = root
    link_obj(spire, "DistantLandmark")

    # Glowing orange signal beacon at top
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1.1, location=(0, 0, tower_z + 29.8))
    beacon = bpy.context.active_object
    beacon.name = "Tower_Beacon"
    beacon.data.materials.append(mat_beacon)
    set_flat(beacon)
    beacon.parent = root
    link_obj(beacon, "DistantLandmark")

build_distant_mountain_and_tower()

# =========================================================
# 7. STYLIZED LOW-POLY CLOUDS IN THE SKY
# =========================================================
def add_cloud(idx, loc, scale):
    root = bpy.data.objects.new(f"LowPolyCloud_{idx:02d}", None)
    root.location = loc
    link_obj(root, "SkyClouds")
    puffs = [(-1.8, 0, 0, 1.6), (0, 0.2, 0.6, 2.2), (1.9, -0.1, 0.1, 1.5), (0.6, 0.4, -0.2, 1.4)]
    for pi, (px, py, pz, pr) in enumerate(puffs):
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=pr, location=(px*scale, py*scale, pz*scale))
        pf = bpy.context.active_object
        pf.scale = (1.35 * scale, 0.85 * scale, 0.55 * scale)
        pf.data.materials.append(mat_cloud)
        set_flat(pf)
        pf.parent = root
        link_obj(pf, "SkyClouds")

for i, (cx, cy, cz, cs) in enumerate([
    (-45, 75, 42, 3.2), (38, 85, 46, 3.6), (-12, 105, 58, 2.8),
    (65, 40, 38, 3.0), (-68, 25, 36, 3.4), (10, -65, 34, 3.8)
]):
    add_cloud(i, (cx, cy, cz), cs)

# Save .blend
blend_path = r"e:\Documents\Projects\gamora\BlenderModels\Beach_CrashSite.blend"
bpy.ops.wm.save_as_mainfile(filepath=blend_path)

# Export FBX to Unity with explicit axis_forward='-Z', axis_up='Y' so Blender +Y -> Unity +Z!
fbx_dir = r"e:\Documents\Projects\gamora\GamoraProject\Assets\Models\Beach"
os.makedirs(fbx_dir, exist_ok=True)
fbx_path = os.path.join(fbx_dir, "Beach_Environment.fbx")

bpy.ops.object.select_all(action='DESELECT')
for col_name in ("Terrain", "Shipwreck", "Rocks", "Vegetation", "DistantLandmark", "SkyClouds"):
    col = bpy.data.collections.get(col_name)
    if col:
        for obj in col.objects:
            obj.select_set(True)

bpy.ops.export_scene.fbx(
    filepath=fbx_path,
    use_selection=True,
    axis_forward='-Z',
    axis_up='Y',
    apply_scale_options='FBX_SCALE_UNITS',
    bake_space_transform=True,
    object_types={'MESH', 'EMPTY'},
    use_mesh_modifiers=True,
)
print("SUCCESS: Exported Beach_Environment.fbx")
