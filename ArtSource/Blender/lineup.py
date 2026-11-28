"""Imports every exported FBX into one scene and renders a lineup (quick visual QA).
python bl.py --script ArtSource/Blender/lineup.py -- --dir ArtSource/Blender/out --png out.png [--frame N --action Walk]"""
import glob
import math
import os
import sys

import bpy
from mathutils import Vector

A = sys.argv[sys.argv.index("--") + 1:]
D = os.path.abspath(A[A.index("--dir") + 1])
PNG = os.path.abspath(A[A.index("--png") + 1])
FRAME = int(A[A.index("--frame") + 1]) if "--frame" in A else 1
ACTION = A[A.index("--action") + 1] if "--action" in A else None
FILTER = A[A.index("--filter") + 1] if "--filter" in A else ""

bpy.ops.wm.read_factory_settings(use_empty=True)
files = sorted(f for f in glob.glob(os.path.join(D, "*.fbx")) if FILTER in os.path.basename(f))
x = 0.0
row_w = 0
for f in files:
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=f)
    new = [o for o in bpy.data.objects if o not in before]
    roots = [o for o in new if o.parent is None]
    meshes = [o for o in new if o.type == "MESH"]
    bpy.context.view_layer.update()
    xs = [(o.matrix_world @ Vector(c)).x for o in meshes for c in o.bound_box]
    w = (max(xs) - min(xs)) if xs else 1
    for r in roots:
        r.location.x += x - (min(xs) if xs else 0)
    for o in new:
        if o.type == "ARMATURE" and o.animation_data:
            if ACTION:
                for act in bpy.data.actions:
                    if act.name.endswith(ACTION) and o.name.split("_Rig")[0].split(".")[0] in act.name or act.name.endswith("|" + ACTION):
                        o.animation_data.action = act
    x += w + 0.6
bpy.context.scene.frame_set(FRAME)
bpy.context.view_layer.update()
cam_data = bpy.data.cameras.new("cam"); cam_data.type = "ORTHO"; cam_data.ortho_scale = x * 0.55 + 2
cam = bpy.data.objects.new("cam", cam_data); bpy.context.scene.collection.objects.link(cam)
cam.location = (x / 2, -40, 18); cam.rotation_euler = (math.radians(66), 0, 0)
cam.location = (x / 2 - 0.3, -30 * math.sin(math.radians(66)) * 1.0, 30 * math.cos(math.radians(66)) + 1.5)
bpy.context.scene.camera = cam
sun = bpy.data.lights.new("sun", "SUN"); sun.energy = 3.5
so = bpy.data.objects.new("sun", sun); so.rotation_euler = (math.radians(50), math.radians(10), math.radians(30))
bpy.context.scene.collection.objects.link(so)
w = bpy.data.worlds.new("w"); bpy.context.scene.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.6, 0.7, 0.8, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
sc = bpy.context.scene
sc.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
sc.render.resolution_x = 1800; sc.render.resolution_y = 700
sc.render.filepath = PNG
bpy.ops.render.render(write_still=True)
print("rendered", PNG, len(files))
