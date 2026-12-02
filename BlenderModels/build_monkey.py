import bpy
import bmesh
import math
import os
from mathutils import Vector, Euler

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

def make_mat(name, hex_rgb, roughness=0.85):
    r = ((hex_rgb >> 16) & 0xFF) / 255.0
    g = ((hex_rgb >> 8) & 0xFF) / 255.0
    b = (hex_rgb & 0xFF) / 255.0
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (r, g, b, 1.0)
        bsdf.inputs["Roughness"].default_value = roughness
    return mat

mat_fur   = make_mat("Monkey_FurDark", 0x4A3120, roughness=0.88)
mat_face  = make_mat("Monkey_SkinTan", 0xC49A72, roughness=0.82)
mat_eye   = make_mat("Monkey_Eye",     0x161414, roughness=0.25)

def set_flat(obj):
    if obj.type == 'MESH':
        for p in obj.data.polygons:
            p.use_smooth = False

def part(name, prim, loc, scale, rot=(0,0,0), mat=mat_fur, parent=None):
    if prim == 'ICO':
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1.0, location=loc)
    elif prim == 'CUBE':
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    elif prim == 'CYL':
        bpy.ops.mesh.primitive_cylinder_add(vertices=7, radius=1.0, depth=1.0, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    obj.rotation_euler = Euler(tuple(math.radians(a) for a in rot), 'XYZ')
    obj.data.materials.append(mat)
    set_flat(obj)
    if parent:
        obj.parent = parent
    return obj

# Articulated stylized low-poly Monkey (~0.65m tall, facing +Y in Blender -> +Z in Unity)
root = bpy.data.objects.new("LowPolyMonkey", None)
scene.collection.objects.link(root)

# Torso & tan belly
part("Torso", "ICO", (0, 0.0, 0.36), (0.16, 0.24, 0.16), rot=(-12, 0, 0), mat=mat_fur, parent=root)
part("Belly", "ICO", (0, 0.03, 0.31), (0.12, 0.18, 0.11), rot=(-12, 0, 0), mat=mat_face, parent=root)

# Head, muzzle, ears, eyes
head = part("Head", "ICO", (0, 0.24, 0.50), (0.13, 0.14, 0.13), rot=(8, 0, 0), mat=mat_fur, parent=root)
part("Muzzle", "ICO", (0, 0.34, 0.46), (0.09, 0.09, 0.07), rot=(0, 0, 0), mat=mat_face, parent=root)
part("Ear_L", "ICO", (-0.13, 0.23, 0.52), (0.04, 0.06, 0.06), rot=(0, 0, 15), mat=mat_face, parent=root)
part("Ear_R", "ICO", ( 0.13, 0.23, 0.52), (0.04, 0.06, 0.06), rot=(0, 0, -15), mat=mat_face, parent=root)
part("Eye_L", "ICO", (-0.055, 0.35, 0.53), (0.022, 0.022, 0.022), mat=mat_eye, parent=root)
part("Eye_R", "ICO", ( 0.055, 0.35, 0.53), (0.022, 0.022, 0.022), mat=mat_eye, parent=root)

# Front arms (angled forward in leaping/running pose)
for side, sx in (("L", -1), ("R", 1)):
    part(f"ArmUpper_{side}", "CYL", (sx*0.14, 0.14, 0.27), (0.045, 0.045, 0.22), rot=(25, sx*8, 0), mat=mat_fur, parent=root)
    part(f"ArmLower_{side}", "CYL", (sx*0.16, 0.22, 0.12), (0.038, 0.038, 0.20), rot=(-15, sx*5, 0), mat=mat_fur, parent=root)
    part(f"Hand_{side}",     "ICO", (sx*0.16, 0.24, 0.03), (0.045, 0.06, 0.028), mat=mat_face, parent=root)

    # Hind legs
    part(f"LegUpper_{side}", "CYL", (sx*0.13, -0.15, 0.24), (0.05, 0.05, 0.22), rot=(-22, sx*6, 0), mat=mat_fur, parent=root)
    part(f"LegLower_{side}", "CYL", (sx*0.14, -0.22, 0.10), (0.04, 0.04, 0.18), rot=(18, sx*4, 0), mat=mat_fur, parent=root)
    part(f"Foot_{side}",     "ICO", (sx*0.14, -0.19, 0.03), (0.045, 0.075, 0.028), mat=mat_face, parent=root)

# Long curved S-tail (5 segments)
tail_pts = [
    (0, -0.24, 0.34, 55),
    (0, -0.36, 0.44, 30),
    (0, -0.45, 0.57, 10),
    (0, -0.48, 0.70, -25),
    (0, -0.42, 0.80, -65),
]
for i, (tx, ty, tz, pitch) in enumerate(tail_pts):
    part(f"Tail_{i}", "CYL", (tx, ty, tz), (0.028 - i*0.003, 0.028 - i*0.003, 0.16), rot=(pitch, 0, 0), mat=mat_fur, parent=root)

# Also build a stylized low-poly Flashlight mesh in the same folder!
bpy.ops.wm.save_as_mainfile(filepath=r"e:\Documents\Projects\gamora\BlenderModels\LowPolyMonkey.blend")

out_dir = r"e:\Documents\Projects\gamora\GamoraProject\Assets\Models\Characters"
os.makedirs(out_dir, exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(
    filepath=os.path.join(out_dir, "LowPolyMonkey.fbx"),
    use_selection=True,
    axis_forward='-Z',
    axis_up='Y',
    apply_scale_options='FBX_SCALE_UNITS',
    bake_space_transform=True,
    object_types={'MESH', 'EMPTY'},
)
print("SUCCESS: Exported LowPolyMonkey.fbx")
