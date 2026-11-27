"""
Export the reduced BackStreet scene (AureedBuilding.blend) to the Unity project.

Run inside Blender with AureedBuilding.blend open:
    exec(open(r"<project>/BlenderSource/export_street.py").read())

Writes <project>/Assets/Environment/Street/Street.fbx (+ Street.fbm textures).
- Meshes are exported with their modifiers applied (incl. the VXR_Distance_LOD / VXR_Grass_LOD decimation).
- Grass particle instances are merged into a few chunk meshes (one per clump type per 8 m cell) so Unity
  gets a handful of draw calls instead of thousands of objects.
- The sky dome is left out (the scene is at night; the hallway's world is black).
- Textures larger than MAX_TEX are exported as downscaled JPG copies; the .blend is not modified.
"""
import bpy, bmesh, os
from mathutils import Matrix

PROJECT = r"C:\Users\John\Desktop\GameProjectFiles\VXR-finalProject"
OUT = os.path.join(PROJECT, "Assets", "Environment", "Street")
TMP_TEX = os.path.join(PROJECT, "BlenderSource", "_street_tex_tmp")
MAX_TEX = 2048
CHUNK = 8.0
SKIP_MATERIALS = {"sky"}

os.makedirs(OUT, exist_ok=True)
os.makedirs(TMP_TEX, exist_ok=True)

sc = bpy.context.scene
vl = bpy.context.view_layer
dg = bpy.context.evaluated_depsgraph_get()

temp_objs, temp_meshes = [], []
image_restore = []
back_faces = {}


def mats_of(o):
    return {s.material.name for s in o.material_slots if s.material}


# Closed, consistently-modelled props that don't need a back side
SINGLE_SIDED_OK = {"Zogs.003", "electrical+post"}


def add_back_faces(me, name):
    """Blender shows both sides of a face; Unity culls the back. The buildings have many faces pointing inward,
    so give them a flipped copy of every face: both sides render and light correctly (only one side is ever drawn
    per view, so no flicker)."""
    if name in SINGLE_SIDED_OK:
        return 0
    bm = bmesh.new()
    bm.from_mesh(me)
    if not bm.faces:
        bm.free(); return 0
    # duplicate with NEW vertices (a reversed face on the same vertices counts as the same face in bmesh),
    # then flip the copy; UVs and material indices come along with the duplicate
    dup = bmesh.ops.duplicate(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces))
    new_faces = [g for g in dup["geom"] if isinstance(g, bmesh.types.BMFace)]
    bmesh.ops.reverse_faces(bm, faces=new_faces, flip_multires=False)
    added = len(new_faces)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    return added


def copy_evaluated(o):
    ev = o.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=dg)
    back_faces[o.name] = add_back_faces(me, o.name)
    me.name = "VXR_" + o.name
    ob = bpy.data.objects.new(o.name, me)
    ob.matrix_world = o.matrix_world.copy()
    sc.collection.objects.link(ob)
    temp_objs.append(ob); temp_meshes.append(me)
    return ob


def merge_instances():
    """Group grass instances by (source object, chunk cell) and bake them into joined meshes."""
    groups = {}
    for inst in dg.object_instances:
        if not inst.is_instance:
            continue
        src = inst.object.original
        m = inst.matrix_world.copy()
        key = (src.name, int(m.translation.x // CHUNK), int(m.translation.y // CHUNK))
        groups.setdefault(key, []).append(m)
    src_mesh = {}
    made = 0
    for (name, cx, cy), mats in groups.items():
        src = bpy.data.objects[name]
        if name not in src_mesh:
            ev = src.evaluated_get(dg)
            src_mesh[name] = bpy.data.meshes.new_from_object(ev, depsgraph=dg)
            temp_meshes.append(src_mesh[name])
        base = src_mesh[name]
        bm = bmesh.new()
        for mw in mats:
            tmp = base.copy()
            tmp.transform(mw)
            bm.from_mesh(tmp)
            bpy.data.meshes.remove(tmp)
        me = bpy.data.meshes.new(f"Grass_{name}_{cx}_{cy}")
        bm.to_mesh(me); bm.free()
        for mat in base.materials:
            me.materials.append(mat)
        ob = bpy.data.objects.new(me.name, me)
        sc.collection.objects.link(ob)
        temp_objs.append(ob); temp_meshes.append(me)
        made += 1
    return made, sum(len(v) for v in groups.values())


def downscale_big_images(objs):
    used = set()
    for o in objs:
        for s in o.material_slots:
            if s.material and s.material.use_nodes:
                for n in s.material.node_tree.nodes:
                    if n.type == 'TEX_IMAGE' and n.image:
                        used.add(n.image)
    for img in used:
        w, h = img.size
        if max(w, h) <= MAX_TEX:
            continue
        k = MAX_TEX / max(w, h)
        dup = img.copy()
        dup.scale(max(1, int(w * k)), max(1, int(h * k)))
        base = os.path.splitext(os.path.basename(bpy.path.abspath(img.filepath)))[0] or img.name
        path = os.path.join(TMP_TEX, base + ".jpg")
        dup.filepath_raw = path
        dup.file_format = 'JPEG'
        dup.save()
        bpy.data.images.remove(dup)
        image_restore.append((img, img.filepath, img.source))
        img.filepath = path
        img.reload()


def run():
    report = {}
    sources = []
    for o in sc.objects:
        if o.type != 'MESH' or o.hide_render or not o.visible_get():
            continue
        if mats_of(o) & SKIP_MATERIALS:
            continue
        # grass clump source objects only exist to be instanced
        if any(p.settings.instance_collection and o.name in p.settings.instance_collection.all_objects
               for e in sc.objects if e.type == 'MESH' for p in e.particle_systems):
            continue
        sources.append(o)
    for o in sources:
        copy_evaluated(o)
    report["objects"] = len(sources)
    report["grass_chunks"], report["grass_instances"] = merge_instances()

    downscale_big_images(temp_objs)
    report["downscaled_textures"] = [os.path.basename(i[1]) for i in image_restore]

    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in temp_objs:
        o.select_set(True)
    vl.objects.active = temp_objs[0]
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, "Street.fbx"), use_selection=True, object_types={'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
        use_space_transform=True, use_mesh_modifiers=False, mesh_smooth_type='FACE', use_tspace=False,
        add_leaf_bones=False, bake_anim=False, path_mode='COPY', embed_textures=False)
    tris = 0
    for o in temp_objs:
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    report["back_faces_added"] = {k: v for k, v in back_faces.items() if v}
    report["exported_objects"] = len(temp_objs)
    report["exported_tris"] = tris
    return report


_sel = [o.name for o in bpy.context.selected_objects]
_active = vl.objects.active.name if vl.objects.active else None
try:
    result = run()
finally:
    for o in temp_objs:
        if o.name in bpy.data.objects:
            bpy.data.objects.remove(o)
    for me in temp_meshes:
        if me.name in bpy.data.meshes and me.users == 0:
            bpy.data.meshes.remove(me)
    for img, fp, src in image_restore:
        img.filepath = fp
        img.reload()
    for n in _sel:
        if n in bpy.data.objects:
            bpy.data.objects[n].select_set(True)
    if _active and _active in bpy.data.objects:
        vl.objects.active = bpy.data.objects[_active]
