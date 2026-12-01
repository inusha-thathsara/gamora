import bpy
import bmesh
import math
import random
from mathutils import Vector, Euler

random.seed(42)

# Clear default scene
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

def make_mat(name, color, roughness=0.85, metallic=0.0, alpha=1.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
        if alpha < 1.0 and "Alpha" in bsdf.inputs:
            bsdf.inputs["Alpha"].default_value = alpha
    if alpha < 1.0:
        mat.blend_method = "BLEND" if hasattr(mat, "blend_method") else "OPAQUE"
    return mat

mat_sand = make_mat("Sand", (0.84, 0.74, 0.52), roughness=0.92)
mat_water = make_mat("OceanWater", (0.06, 0.38, 0.48), roughness=0.12, alpha=0.82)
mat_hull = make_mat("ShipHull_Rust", (0.28, 0.16, 0.13), roughness=0.75, metallic=0.35)
mat_deck = make_mat("ShipDeck_Steel", (0.22, 0.24, 0.26), roughness=0.65, metallic=0.5)
mat_cabin = make_mat("ShipCabin_White", (0.72, 0.70, 0.66), roughness=0.7)
mat_rock = make_mat("CoastalRock", (0.34, 0.33, 0.31), roughness=0.9)
mat_trunk = make_mat("PalmTrunk", (0.38, 0.25, 0.14), roughness=0.9)
mat_leaf = make_mat("PalmLeaf", (0.14, 0.42, 0.16), roughness=0.7)
mat_bush = make_mat("JungleFoliage", (0.10, 0.32, 0.12), roughness=0.8)

def get_or_create_collection(name):
    if name in bpy.data.collections:
        return bpy.data.collections[name]
    col = bpy.data.collections.new(name)
    scene.collection.children.link(col)
    return col

def link_obj(obj, col_name):
    col = get_or_create_collection(col_name)
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    col.objects.link(obj)

# 1. Beach Terrain (80m x 80m)
def terrain_height(x, y):
    # y < -8 slopes into ocean, y > -8 rises gently to jungle edge
    base = 0.0
    if y < -6.0:
        base = (y + 6.0) * 0.14
    else:
        base = (y + 6.0) * 0.085
    # Cove walls on far left/right (x)
    edge = max(0.0, (abs(x) - 26.0) / 14.0)
    dunes = math.sin(x * 0.13) * math.cos(y * 0.11) * 0.45 + math.sin(x * 0.27 + y * 0.19) * 0.18
    # Flatten center crash/loot clearing around (0, 5..18)
    dist_clear = math.hypot(x, y - 10.0)
    clear_factor = min(1.0, max(0.2, (dist_clear - 6.0) / 12.0))
    return base + dunes * clear_factor + (edge ** 2) * 3.5

mesh = bpy.data.meshes.new("BeachTerrainMesh")
bm = bmesh.new()
bmesh.ops.create_grid(bm, x_segments=64, y_segments=64, size=40.0)
for v in bm.verts:
    v.co.z = terrain_height(v.co.x, v.co.y)
bm.to_mesh(mesh)
bm.free()

terrain_obj = bpy.data.objects.new("BeachTerrain", mesh)
terrain_obj.data.materials.append(mat_sand)
for p in terrain_obj.data.polygons:
    p.use_smooth = True
link_obj(terrain_obj, "Terrain")

# 2. Ocean Water Plane
bpy.ops.mesh.primitive_plane_add(size=1.0, location=(0.0, -32.0, 0.0))
water = bpy.context.active_object
water.name = "OceanWater"
water.scale = (140.0, 75.0, 1.0)
water.data.materials.append(mat_water)
link_obj(water, "Water")

# 3. Crashed Shipwreck (beached on left-front shoreline)
def build_shipwreck():
    ship_parent = bpy.data.objects.new("Shipwreck_Root", None)
    ship_parent.location = (-14.0, -8.5, 0.4)
    ship_parent.rotation_euler = Euler((math.radians(-7.0), math.radians(18.0), math.radians(-38.0)), 'XYZ')
    link_obj(ship_parent, "Shipwreck")

    # Hull
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 1.4))
    hull = bpy.context.active_object
    hull.name = "Ship_Hull"
    hull.scale = (5.4, 18.0, 3.4)
    bpy.ops.object.transform_apply(scale=True)
    # Taper bow (+Y)
    bm = bmesh.new()
    bm.from_mesh(hull.data)
    for v in bm.verts:
        if v.co.y > 4.0:
            t = (v.co.y - 4.0) / 5.0
            v.co.x *= max(0.08, 1.0 - t * 0.85)
            if v.co.z > 0:
                v.co.z += t * 0.9
    bm.to_mesh(hull.data)
    bm.free()
    hull.data.materials.append(mat_hull)
    hull.parent = ship_parent
    link_obj(hull, "Shipwreck")

    # Deck
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, -1.2, 3.15))
    deck = bpy.context.active_object
    deck.name = "Ship_Deck"
    deck.scale = (4.8, 13.5, 0.25)
    deck.data.materials.append(mat_deck)
    deck.parent = ship_parent
    link_obj(deck, "Shipwreck")

    # Bridge Cabin
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, -5.2, 4.9))
    cabin = bpy.context.active_object
    cabin.name = "Ship_BridgeCabin"
    cabin.scale = (3.8, 4.2, 3.2)
    cabin.data.materials.append(mat_cabin)
    cabin.parent = ship_parent
    link_obj(cabin, "Shipwreck")

    # Smokestack
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.65, depth=2.6, location=(0, -6.5, 7.2))
    stack = bpy.context.active_object
    stack.name = "Ship_Smokestack"
    stack.data.materials.append(mat_hull)
    stack.parent = ship_parent
    link_obj(stack, "Shipwreck")

    # Broken Mast
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.18, depth=6.5, location=(0, 2.5, 5.8))
    mast = bpy.context.active_object
    mast.name = "Ship_BrokenMast"
    mast.rotation_euler = Euler((math.radians(15.0), math.radians(-10.0), 0.0))
    mast.data.materials.append(mat_deck)
    mast.parent = ship_parent
    link_obj(mast, "Shipwreck")

build_shipwreck()

# 4. Coastal Rocks
def add_rock(name, loc, scale):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=loc)
    rock = bpy.context.active_object
    rock.name = name
    bm = bmesh.new()
    bm.from_mesh(rock.data)
    for v in bm.verts:
        n = 1.0 + random.uniform(-0.22, 0.22)
        v.co *= n
    bm.to_mesh(rock.data)
    bm.free()
    rock.scale = scale
    rock.rotation_euler = Euler((random.uniform(0, 3), random.uniform(0, 3), random.uniform(0, 3)))
    rock.data.materials.append(mat_rock)
    link_obj(rock, "Rocks")

rock_spots = [
    (-26, -6, (3.5, 2.8, 2.2)), (-29, 2, (4.2, 3.5, 2.8)), (-24, -13, (2.6, 2.2, 1.5)),
    (25, -5, (3.8, 3.0, 2.4)), (28, 4, (4.5, 3.6, 3.0)), (22, -11, (2.4, 2.0, 1.4)),
    (16, -2, (1.8, 1.4, 1.0)), (-8, 16, (2.0, 1.6, 1.2)), (14, 18, (2.2, 1.8, 1.3)),
    (-27, 14, (3.2, 2.9, 2.1)), (27, 16, (3.4, 3.0, 2.2))
]
for idx, (rx, ry, rscale) in enumerate(rock_spots):
    rz = terrain_height(rx, ry) + rscale[2] * 0.25
    add_rock(f"CoastalRock_{idx:02d}", (rx, ry, rz), rscale)

# 5. Palm Trees
def add_palm_tree(idx, x, y, height=6.5):
    z = terrain_height(x, y) - 0.15
    root = bpy.data.objects.new(f"PalmTree_{idx:02d}", None)
    root.location = (x, y, z)
    root.rotation_euler = Euler((0, 0, random.uniform(0, math.tau)))
    link_obj(root, "Vegetation")

    # Segmented curved trunk
    segs = 6
    cur_pos = Vector((0, 0, 0))
    lean = random.uniform(0.12, 0.28)
    for s in range(segs):
        seg_h = height / segs
        r_bot = 0.26 - s * 0.025
        r_top = 0.23 - s * 0.025
        angle = s * lean * 0.35
        bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=r_bot, radius2=r_top, depth=seg_h * 1.08)
        seg = bpy.context.active_object
        seg.name = f"Palm_{idx:02d}_Trunk_{s}"
        seg.location = cur_pos + Vector((math.sin(angle) * seg_h * 0.5, 0, seg_h * 0.5))
        seg.rotation_euler = Euler((0, angle, 0))
        seg.data.materials.append(mat_trunk)
        seg.parent = root
        link_obj(seg, "Vegetation")
        cur_pos += Vector((math.sin(angle) * seg_h, 0, math.cos(angle) * seg_h))

    # Fronds
    num_fronds = 7
    for f in range(num_fronds):
        yaw = (f / num_fronds) * math.tau + random.uniform(-0.15, 0.15)
        bpy.ops.mesh.primitive_cube_add(size=1.0)
        frond = bpy.context.active_object
        frond.name = f"Palm_{idx:02d}_Frond_{f}"
        frond.scale = (0.55, 2.8, 0.06)
        bpy.ops.object.transform_apply(scale=True)
        # Bend frond down slightly at tip
        bm = bmesh.new()
        bm.from_mesh(frond.data)
        for v in bm.verts:
            if v.co.y > 0.2:
                v.co.z -= (v.co.y ** 1.6) * 0.18
            v.co.y += 1.4
        bm.to_mesh(frond.data)
        bm.free()
        frond.location = cur_pos
        frond.rotation_euler = Euler((math.radians(15), 0, yaw))
        frond.data.materials.append(mat_leaf)
        frond.parent = root
        link_obj(frond, "Vegetation")

palm_coords = [
    (-20, 8), (-16, 15), (-11, 21), (-23, 20),
    (18, 9), (14, 15), (21, 19), (11, 23),
    (-6, 26), (7, 27), (-18, 28), (18, 29),
    (-26, 25), (25, 26)
]
for i, (px, py) in enumerate(palm_coords):
    add_palm_tree(i, px, py, height=random.uniform(5.8, 7.8))

# 6. Jungle Tree-line Bushes (marking path to Jungle at +Y)
for i in range(18):
    bx = random.uniform(-30, 30)
    # Leave a ~7m wide path gap near x = 0 at the back of the beach
    if abs(bx) < 3.8:
        bx = 4.5 if bx >= 0 else -4.5
    by = random.uniform(25, 35)
    bz = terrain_height(bx, by) + 0.6
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=random.uniform(1.6, 2.8), location=(bx, by, bz))
    bush = bpy.context.active_object
    bush.name = f"JungleBush_{i:02d}"
    bush.scale = (1.2, 1.1, 0.85)
    bush.data.materials.append(mat_bush)
    link_obj(bush, "Vegetation")

# 7. Sun Light & Preview Camera
bpy.ops.object.light_add(type='SUN', location=(20, -15, 30))
sun = bpy.context.active_object
sun.name = "Sun"
sun.rotation_euler = Euler((math.radians(48), math.radians(15), math.radians(-35)))
sun.data.energy = 3.5
link_obj(sun, "Lighting")

bpy.ops.object.camera_add(location=(38, -46, 24))
cam = bpy.context.active_object
cam.name = "PreviewCamera"
direction = Vector((-2, 5, 2.0)) - cam.location
cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
scene.camera = cam
link_obj(cam, "Lighting")

# World sky color
world = bpy.data.worlds.new("BeachWorld")
world.use_nodes = True
bg = world.node_tree.nodes.get("Background")
if bg:
    bg.inputs["Color"].default_value = (0.55, 0.78, 0.96, 1.0)
    bg.inputs["Strength"].default_value = 0.8
scene.world = world

# Save .blend
blend_path = r"e:\Documents\Projects\gamora\BlenderModels\Beach_CrashSite.blend"
bpy.ops.wm.save_as_mainfile(filepath=blend_path)

# Render preview image
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else ("BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_WORKBENCH")
scene.render.resolution_x = 1280
scene.render.resolution_y = 720
scene.render.filepath = r"e:\Documents\Projects\gamora\BlenderModels\Beach_Preview.png"
bpy.ops.render.render(write_still=True)

print("SUCCESS: Saved", blend_path)
