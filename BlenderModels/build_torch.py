import bpy
import math
import os
from mathutils import Euler

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

def make_mat(name, hex_rgb, roughness=0.5, metallic=0.3, emission=None, emission_strength=0.0):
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

mat_body   = make_mat("Torch_Body",   0x383E46, roughness=0.55, metallic=0.6)
mat_grip   = make_mat("Torch_Grip",   0x23262A, roughness=0.85, metallic=0.1)
mat_accent = make_mat("Torch_Accent", 0xD98B2B, roughness=0.50, metallic=0.2)
mat_lens   = make_mat("Torch_Lens",   0xFFF2C2, roughness=0.15, metallic=0.0, emission=0xFFE8A0, emission_strength=4.5)

def set_flat(obj):
    if obj.type == 'MESH':
        for p in obj.data.polygons:
            p.use_smooth = False

root = bpy.data.objects.new("LowPolyTorch", None)
scene.collection.objects.link(root)

# Built pointing along +Y in Blender (-> +Z forward in Unity)
def cyl(name, r1, r2, d, y, mat):
    bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=r1, radius2=r2, depth=d, location=(0, y, 0))
    o = bpy.context.active_object
    o.name = name
    o.rotation_euler = Euler((math.radians(-90), 0, 0), 'XYZ')
    o.data.materials.append(mat)
    set_flat(o)
    o.parent = root
    return o

cyl("TailCap",     0.024, 0.026, 0.03, -0.14, mat_body)
cyl("HandleGrip",  0.025, 0.025, 0.16, -0.05, mat_grip)
cyl("Collar",      0.026, 0.030, 0.03,  0.045, mat_accent)
cyl("HeadFlare",   0.030, 0.046, 0.06,  0.09, mat_body)
cyl("BezelRim",    0.047, 0.047, 0.02,  0.125, mat_grip)
cyl("GlowingLens", 0.041, 0.041, 0.008, 0.132, mat_lens)

# Thumb switch on top
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0.02, 0.028))
sw = bpy.context.active_object
sw.name = "PowerSwitch"
sw.scale = (0.014, 0.028, 0.010)
sw.data.materials.append(mat_accent)
set_flat(sw)
sw.parent = root

out_dir = r"e:\Documents\Projects\gamora\GamoraProject\Assets\Models\Props"
os.makedirs(out_dir, exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(
    filepath=os.path.join(out_dir, "LowPolyTorch.fbx"),
    use_selection=True,
    axis_forward='-Z',
    axis_up='Y',
    apply_scale_options='FBX_SCALE_UNITS',
    bake_space_transform=True,
    object_types={'MESH', 'EMPTY'},
)
print("SUCCESS: Exported LowPolyTorch.fbx")
