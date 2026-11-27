"""
Export the Blender hallway scene (Asset.blend) to the Unity project.

Run inside Blender (Scripting tab > Run, or through the MCP socket):
    exec(open(r"<project>/BlenderSource/export_for_unity.py").read())

Writes into <project>/Assets/Environment/Hallway/:
    Hallway.fbx               static environment (meshes + empties, textures copied next to it)
    FX_PassingLight.fbx       animated rig for the passing car light (Root + Aim child)
    FX_Silhouette.fbx         animated pedestrian silhouette
    hallway_lights.json       light list (type, color, power, size, spot angle) keyed by marker name
    flicker_Area.002.json     per-frame energy of the flickering light (one loop)
    Markers are empties named LM_<light> (+ LM_<light>_Aim) and PLAYER_START (+ PLAYER_START_Aim).

Nothing in the .blend is changed permanently: temporary empties are removed and the
Quest-only reduction modifiers are switched back off after export.
"""
import bpy, json, os, math
from mathutils import Vector

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))) if "__file__" in globals() else None
if not PROJECT:
    PROJECT = r"C:\Users\John\Desktop\GameProjectFiles\VXR-finalProject"
OUT = os.path.join(PROJECT, "Assets", "Environment", "Hallway")
os.makedirs(OUT, exist_ok=True)

sc = bpy.context.scene
vl = bpy.context.view_layer
FPS = sc.render.fps

# Quest budget: thin vine leaves / simplify cable tubes on export only.
LEAF_KEEP = 0.35
WIRE_DECIMATE = 0.25
SKIP_OBJECTS = {"POV_Camera", "Camera", "POV_Rig", "Camera_Track",
                "FX_PassingLight", "FX_Silhouette_Pedestrian"}
PLAYER_START = (-0.9, 1.4, -1.0)       # hall entrance, on the floor
PLAYER_FACING = (0.0, 1.0, 0.0)        # looking down the hall (+Y)


def layer_coll(coll, lc=None):
    lc = lc or vl.layer_collection
    if lc.collection == coll:
        return lc
    for ch in lc.children:
        r = layer_coll(coll, ch)
        if r:
            return r


def exportable(o):
    if o.name in SKIP_OBJECTS or o.type not in {"MESH", "EMPTY"}:
        return False
    if o.hide_render or not o.visible_get():
        return False
    return True


def leaf_thin_group():
    old = bpy.data.node_groups.get("Quest_LeafThin")
    if old:
        bpy.data.node_groups.remove(old)
    ng = bpy.data.node_groups.new("Quest_LeafThin", "GeometryNodeTree")
    ng.interface.new_socket(name="Geometry", in_out="INPUT", socket_type="NodeSocketGeometry")
    ng.interface.new_socket(name="Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
    n = ng.nodes
    gi = n.new("NodeGroupInput"); go = n.new("NodeGroupOutput")
    isl = n.new("GeometryNodeInputMeshIsland")
    rnd = n.new("FunctionNodeRandomValue"); rnd.data_type = "BOOLEAN"
    rnd.inputs["Probability"].default_value = 1.0 - LEAF_KEEP
    rnd.inputs["Seed"].default_value = 7
    dele = n.new("GeometryNodeDeleteGeometry"); dele.domain = "FACE"
    ng.links.new(isl.outputs["Island Index"], rnd.inputs["ID"])
    ng.links.new(gi.outputs[0], dele.inputs["Geometry"])
    rnd_out = next((s for s in rnd.outputs if s.enabled and s.type == "BOOLEAN"), rnd.outputs[0])
    ng.links.new(rnd_out, dele.inputs["Selection"])
    ng.links.new(dele.outputs[0], go.inputs[0])
    return ng


temp = []          # temporary empties to delete afterwards
toggled = []       # modifiers switched on for export


def add_quest_modifiers():
    ng = leaf_thin_group()
    vines = bpy.data.collections.get("Vines")
    if vines:
        for o in vines.all_objects:
            if o.type == "MESH" and o.name.lower().startswith("leaf"):
                m = o.modifiers.get("Quest_LeafThin") or o.modifiers.new("Quest_LeafThin", "NODES")
                m.node_group = ng
                m.show_viewport = True; m.show_render = False
                toggled.append(m)
    wires = bpy.data.collections.get("wires")
    if wires:
        for o in wires.all_objects:
            if o.type == "MESH":
                m = o.modifiers.get("Quest_Decimate") or o.modifiers.new("Quest_Decimate", "DECIMATE")
                m.ratio = WIRE_DECIMATE
                m.show_viewport = True; m.show_render = False
                toggled.append(m)


def marker(name, loc, aim_dir, parent=None):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = "SPHERE"; e.empty_display_size = 0.1
    sc.collection.objects.link(e)
    e.location = loc
    a = bpy.data.objects.new(name + "_Aim", None)
    a.empty_display_size = 0.05
    sc.collection.objects.link(a)
    # child placed 1 m along the aim direction (parent is unrotated, so local == world offset)
    a.parent = e
    a.location = Vector(aim_dir).normalized()
    temp.extend([e, a])
    return e, a


def light_record(o):
    L = o.data
    d = {"type": L.type, "color": list(L.color), "power_w": L.energy}
    if L.type == "AREA":
        d["size"] = [L.size, L.size_y if L.shape in {"RECTANGLE", "ELLIPSE"} else L.size]
    if L.type == "SPOT":
        d["spot_angle_deg"] = math.degrees(L.spot_size)
        d["spot_blend"] = L.spot_blend
    if L.type in {"POINT", "SPOT"}:
        d["radius"] = L.shadow_soft_size
    return d


def select_only(objs):
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    vl.objects.active = objs[0] if objs else None


FBX_COMMON = dict(
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z", axis_up="Y", use_space_transform=True,
    use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=True,
    add_leaf_bones=False, use_custom_props=False,
)


def channelbag(idb):
    from bpy_extras import anim_utils
    ad = idb.animation_data
    return anim_utils.action_get_channelbag_for_slot(ad.action, ad.action_slot)


def run():
    report = {}
    sc.frame_set(1)
    add_quest_modifiers()

    # --- light markers + json --------------------------------------------
    lights = {}
    for o in sc.objects:
        if o.type != "LIGHT" or o.hide_render or o.name == "FX_PassingLight":
            continue
        fwd = o.matrix_world.to_3x3() @ Vector((0, 0, -1))
        e, _ = marker("LM_" + o.name, o.matrix_world.translation.copy(), fwd)
        rec = light_record(o)
        rec["flicker"] = bool(o.data.animation_data and o.data.animation_data.action)
        lights[e.name] = rec
    pl = bpy.data.objects["FX_PassingLight"]
    lights["FX_PassingLight_Root"] = dict(light_record(pl), animated=True)
    marker("PLAYER_START", PLAYER_START, PLAYER_FACING)

    with open(os.path.join(OUT, "hallway_lights.json"), "w") as f:
        # list form so Unity's JsonUtility can read it
        json.dump({"fps": FPS, "lights": [dict(name=k, **v) for k, v in lights.items()]}, f, indent=2)

    # --- flicker curve(s) ------------------------------------------------
    for o in sc.objects:
        if o.type == "LIGHT" and o.data.animation_data and o.data.animation_data.action:
            a = o.data.animation_data.action
            f0, f1 = int(a.frame_range[0]), int(a.frame_range[1])
            fc = next(fc for fc in channelbag(o.data).fcurves if fc.data_path == "energy")
            vals = [fc.evaluate(f) for f in range(f0, f1 + 1)]
            with open(os.path.join(OUT, f"flicker_{o.name}.json"), "w") as f:
                json.dump({"light": "LM_" + o.name, "fps": FPS, "frames": [f0, f1], "energy_w": vals}, f)
            report["flicker_" + o.name] = len(vals)

    # --- static environment ------------------------------------------------
    static = [o for o in sc.objects if exportable(o)]
    static += [o for o in temp if o not in static]
    select_only(static)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Hallway.fbx"), use_selection=True,
                             object_types={"MESH", "EMPTY"}, bake_anim=False,
                             path_mode="COPY", embed_textures=False, **FBX_COMMON)
    report["static_objects"] = len(static)

    # --- animated FX: passing light rig --------------------------------------
    root = bpy.data.objects.new("FX_PassingLight_Root", None); sc.collection.objects.link(root)
    aim = bpy.data.objects.new("FX_PassingLight_Root_Aim", None); sc.collection.objects.link(aim)
    temp.extend([root, aim])
    root.constraints.new("COPY_TRANSFORMS").target = pl
    aim.parent = root; aim.location = (0, 0, -1)      # light shines down its local -Z
    a = pl.animation_data.action
    f0, f1 = int(a.frame_range[0]), int(a.frame_range[1])
    select_only([root, aim])
    sc.frame_start, sc.frame_end = f0, f1
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "FX_PassingLight.fbx"), use_selection=True,
                             object_types={"EMPTY"}, bake_anim=True, bake_anim_use_all_actions=False,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                             bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
                             **FBX_COMMON)
    report["passing_light_frames"] = [f0, f1]

    # --- animated FX: pedestrian silhouette ----------------------------------
    sil = bpy.data.objects["FX_Silhouette_Pedestrian"]
    a = sil.animation_data.action
    s0, s1 = int(a.frame_range[0]), int(a.frame_range[1])
    select_only([sil])
    sc.frame_start, sc.frame_end = s0, s1
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "FX_Silhouette.fbx"), use_selection=True,
                             object_types={"MESH"}, bake_anim=True, bake_anim_use_all_actions=False,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                             bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
                             path_mode="COPY", embed_textures=False, **FBX_COMMON)
    report["silhouette_frames"] = [s0, s1]

    # --- clip info for Unity ---------------------------------------------------
    with open(os.path.join(OUT, "fx_clips.json"), "w") as f:
        json.dump({"fps": FPS,
                   "FX_PassingLight": {"first": f0, "last": f1},
                   "FX_Silhouette": {"first": s0, "last": s1}}, f, indent=2)

    # --- triangle budget report ------------------------------------------------
    dg = bpy.context.evaluated_depsgraph_get()
    tris = 0
    for o in static:
        if o.type == "MESH":
            ev = o.evaluated_get(dg); me = ev.to_mesh()
            tris += sum(len(p.vertices) - 2 for p in me.polygons)
            ev.to_mesh_clear()
    report["static_tris"] = tris
    return report


_range = (sc.frame_start, sc.frame_end)
_sel = [o.name for o in bpy.context.selected_objects]
_active = vl.objects.active.name if vl.objects.active else None
try:
    result = run()
finally:
    sc.frame_start, sc.frame_end = _range
    for m in toggled:
        m.show_viewport = False
    for o in temp:
        if o.name in bpy.data.objects:
            bpy.data.objects.remove(o)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for n in _sel:
        if n in bpy.data.objects:
            bpy.data.objects[n].select_set(True)
    if _active and _active in bpy.data.objects:
        vl.objects.active = bpy.data.objects[_active]
    sc.frame_set(0)
