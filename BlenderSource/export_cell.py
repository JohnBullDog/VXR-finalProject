"""
Exports the prison cell (Downloads/医院病房.blend, a downloaded model) for Unity: Assets/Environment/Cell/Cell.fbx.

    blender -b "<path>/医院病房.blend" --python BlenderSource/export_cell.py -- <project root>

The source file is not changed (nothing is saved). What it does to the copy in memory:
- curves (pipes, bed frame rails) become meshes; curves with no thickness are dropped
- the dust volume, lights, camera, empties and stray specks outside the room are dropped (Unity lights the cell)
- objects and materials get ASCII names (Cell_*, M_Cell_*) that VXR > Cell > Build Cell Scene maps to URP materials
- writes Assets/Environment/Cell/cell_export.json: floor height, room bounds and each object's bounds (Unity units)
The model's 8K textures aren't in the download; the Unity setup uses the hallway's concrete/tile/wood instead.
"""
import bpy
import json
import os
import sys
import mathutils

ROOT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.path.dirname(__file__), "..")
OUT = os.path.join(ROOT, "Assets", "Environment", "Cell")
os.makedirs(OUT, exist_ok=True)

MATS = {   # source material -> Unity material name (VXR > Cell > Build Cell Scene knows these)
    "白钢": "WhiteSteel", "钢铁": "Steel", "木": "Wood", "paper": "Paper", "陶瓷": "Ceramic", "dusy": "Grime",
    "吊灯": "LampShade", "地砖": "FloorTile", "墙": "Wall", "棉": "Cotton", "汁液": "Liquid", "玻璃": "Glass",
}
DROP = {"立方体.018"}          # the dust volume (11 m box around the whole room)
ROOM_X, ROOM_Y = (-4.8, 2.6), (-1.3, 1.9)   # the room (7.2 x 2.8 m, Blender units); specks outside it are dropped

sc = bpy.context.scene
bpy.ops.object.mode_set(mode="OBJECT") if bpy.context.object and bpy.context.object.mode != "OBJECT" else None

# 1. curves -> meshes (only ones with thickness make faces)
for o in [o for o in sc.objects if o.type in {"CURVE", "SURFACE", "FONT"}]:
    bpy.ops.object.select_all(action="DESELECT")
    o.hide_set(False); o.hide_viewport = False
    o.select_set(True); bpy.context.view_layer.objects.active = o
    try:
        bpy.ops.object.convert(target="MESH")
    except RuntimeError as e:
        print("convert failed", o.name, e)

# 2. drop what Unity doesn't want
def outside(o):
    c = o.matrix_world @ (sum((mathutils.Vector(b) for b in o.bound_box), mathutils.Vector()) / 8)
    return not (ROOM_X[0] < c.x < ROOM_X[1] and ROOM_Y[0] < c.y < ROOM_Y[1])

dropped = []
for o in list(sc.objects):
    if o.type != "MESH" or o.name in DROP or len(o.data.polygons) == 0 or outside(o):
        dropped.append(o.name)
        bpy.data.objects.remove(o, do_unlink=True)

# 3. ASCII names; objects with no material get one so Unity can colour them
for m in bpy.data.materials:
    if m.name in MATS: m.name = "M_Cell_" + MATS[m.name]
plain = bpy.data.materials.get("M_Cell_Fixture") or bpy.data.materials.new("M_Cell_Fixture")
objs = sorted(sc.objects, key=lambda o: o.name)
for i, o in enumerate(objs):
    if not any(o.data.materials) or all(m is None for m in o.data.materials):
        o.data.materials.clear(); o.data.materials.append(plain)
    first = next((m.name for m in o.data.materials if m), "Fixture").replace("M_Cell_", "")
    o.name = f"Cell_{i:02d}_{first}"
    o.data.name = o.name

# 3b. real-world box mapping (1 UV unit = 1 m) for the surfaces that get tiling textures in Unity: the source
#     materials used generated/object coordinates, so their UVs don't suit a tiling texture
BOX_MAPPED = {"M_Cell_Wall", "M_Cell_FloorTile", "M_Cell_Wood"}
import bmesh
for o in sc.objects:
    slots = {i for i, m in enumerate(o.data.materials) if m and m.name in BOX_MAPPED}
    if not slots: continue
    bm = bmesh.new(); bm.from_mesh(o.data)
    uv = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")
    mw = o.matrix_world; nm = mw.to_3x3().inverted().transposed()
    # the room box was modelled with its faces pointing out (Blender draws both sides; Unity culls them from
    # inside): flip any wall/floor face that points away from the room's centre
    if any(o.data.materials[i].name in {"M_Cell_Wall", "M_Cell_FloorTile"} for i in slots):
        centre = sum((v.co for v in bm.verts), mathutils.Vector()) / max(1, len(bm.verts))
        out = [f for f in bm.faces if f.material_index in slots and f.normal.dot(f.calc_center_median() - centre) > 0]
        bmesh.ops.reverse_faces(bm, faces=out)
        print("flipped", len(out), "of", len(bm.faces), "faces on", o.name)
    for f in bm.faces:
        if f.material_index not in slots: continue
        n = (nm @ f.normal); ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            w = mw @ l.vert.co
            l[uv].uv = (w.x, w.y) if ax == 2 else (w.y, w.z) if ax == 0 else (w.x, w.z)
    bm.to_mesh(o.data); bm.free()

# 4. bounds report (Unity: x = -blender x, y = blender z, z = -blender y with axis_forward -Z / up Y)
def to_unity(v): return [round(-v.x, 3), round(v.z, 3), round(-v.y, 3)]
info, lo, hi = [], mathutils.Vector((1e9,) * 3), mathutils.Vector((-1e9,) * 3)
for o in sc.objects:
    ws = [o.matrix_world @ mathutils.Vector(b) for b in o.bound_box]
    mn = mathutils.Vector([min(w[i] for w in ws) for i in range(3)]); mx = mathutils.Vector([max(w[i] for w in ws) for i in range(3)])
    lo = mathutils.Vector(map(min, lo, mn)); hi = mathutils.Vector(map(max, hi, mx))
    a, b = to_unity(mn), to_unity(mx)
    info.append({"name": o.name, "min": [min(a[i], b[i]) for i in range(3)], "max": [max(a[i], b[i]) for i in range(3)],
                 "materials": [m.name for m in o.data.materials if m]})
walls = bpy.data.objects.get(next((o.name for o in sc.objects if "FloorTile" in [m.name.replace("M_Cell_", "") for m in o.data.materials if m]), ""))
floor_y = None
if walls is not None:
    floor_y = round(min((walls.matrix_world @ v.co).z for v in walls.data.vertices), 3)

# 5. export
bpy.ops.object.select_all(action="DESELECT")
for o in sc.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Cell.fbx"), use_selection=True, object_types={"MESH"},
                         bake_anim=False, path_mode="STRIP", embed_textures=False,
                         apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                         axis_forward="-Z", axis_up="Y", use_space_transform=True,
                         use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=True,
                         add_leaf_bones=False, use_custom_props=False)
a, b = to_unity(lo), to_unity(hi)
report = {"floor_y": floor_y, "min": [min(a[i], b[i]) for i in range(3)], "max": [max(a[i], b[i]) for i in range(3)],
          "objects": info, "dropped": dropped,
          "tris": sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in sc.objects)}
with open(os.path.join(OUT, "cell_export.json"), "w", encoding="utf-8") as f:
    json.dump(report, f, indent=1, ensure_ascii=False)
print("CELL EXPORT", len(info), "objects", report["tris"], "tris, floor", floor_y, "dropped", len(dropped))
