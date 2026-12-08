"""
build_houses.py  -  Santa's Christmas Rush
Assembles 4 low-poly Christmas cabins (House_A..House_D) from the Kenney Holiday Kit (CC0)
modular FBX pieces and exports them as FBX for Unity.

Usage (PowerShell):
  & "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --python build_houses.py -- [--render] [--verify] [--only A,B]

Outputs:
  Assets/Art/Generated/House_A.fbx .. House_D.fbx
  Docs/World/house_metrics.json
  staging/renders/houses/House_X_front.png / House_X_top.png   (with --render)

Kenney module conventions (measured, Blender Z-up after FBX import + applied transforms):
  * 1 module = 1 unit. A wall module sits on the -Y edge of a 1x1 cell centred on the origin
    (y -0.65..-0.35), exterior facing -Y, height 0..1.
  * cabin-wall-roof: half gable, apex (z=1) at local x=-0.5, sloping 45 deg down to z=0 at x=+0.5.
  * cabin-roof-snow(-chimney): half roof slope, ridge at local x=-0.5 (z~1.28-1.34), eave towards +X
    (overhang to x=0.81), runs along local Y (y -0.7..0.7, overlapping neighbours).
  * cabin-roof-snow-dormer: replaces a front roof slope cell; front wall at local y=-0.5, ridge back to y=+0.5.
  * cabin-corner: post filling the (-X,-Y) corner gap of a cell.
House layout: width W cells along X, depth 2 cells along Y (gable span 2 -> 45 deg roof), ridge along X,
front (door, eave with lights) faces Blender -Y. Gable ends on the +-X sides.

Coordinate convention for Unity (export axis_forward='-Z', axis_up='Y', bake_space_transform=True):
  Unity local = (-Blender.x, Blender.z, -Blender.y)   (Unity FBX import negates X for handedness)
  => door faces Unity +Z, Blender +X (house's right when looking at the door from outside) becomes Unity -X,
     which is still the viewer's right when standing in front of the door looking at it (looking along -Z).
"""
import bpy, bmesh, os, sys, json, math
from mathutils import Vector, Matrix

ROOT = r"C:\Users\Boti\New folder"
KIT = os.path.join(ROOT, r"SantaRush\Assets\Art\Kenney\HolidayKit")
OUT_DIR = os.path.join(ROOT, r"SantaRush\Assets\Art\Generated")
METRICS = os.path.join(ROOT, r"SantaRush\Docs\World\house_metrics.json")
RENDER_DIR = os.path.join(ROOT, r"staging\renders\houses")
SCALE = 4.0

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
DO_RENDER = "--render" in argv
DO_VERIFY = "--verify" in argv
ONLY = None
if "--only" in argv:
    ONLY = argv[argv.index("--only") + 1].split(",")

# ---------------------------------------------------------------- scene / materials
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

TEMPLATES = {}

def kenney_material():
    m = bpy.data.materials.get("Kenney")
    return m

def get_template(name):
    """Import a kit piece once; return a mesh datablock with all parts joined, transforms applied."""
    if name in TEMPLATES:
        return TEMPLATES[name]
    before = set(bpy.data.objects)
    mats_before = set(bpy.data.materials)
    bpy.ops.import_scene.fbx(filepath=os.path.join(KIT, name + ".fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    bm = bmesh.new()
    for o in new:
        if o.type != 'MESH':
            continue
        me = o.data.copy()
        me.transform(o.matrix_world)
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    tmpl = bpy.data.meshes.new("T_" + name)
    bm.to_mesh(tmpl)
    bm.free()
    # material -> single shared "Kenney"
    kmat = kenney_material()
    for m in set(bpy.data.materials) - mats_before:
        if kmat is None:
            m.name = "Kenney"
            kmat = m
    tmpl.materials.clear()
    tmpl.materials.append(kmat)
    for p in tmpl.polygons:
        p.material_index = 0
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.materials):
        if m is not kmat and m.users == 0:
            bpy.data.materials.remove(m)
    TEMPLATES[name] = tmpl
    return tmpl

def glow_material():
    m = bpy.data.materials.get("WindowGlow")
    if m:
        return m
    m = bpy.data.materials.new("WindowGlow")
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (1.0, 0.62, 0.22, 1.0)
    em.inputs["Strength"].default_value = 4.0
    nt.links.new(em.outputs[0], out.inputs[0])
    m.diffuse_color = (1.0, 0.62, 0.22, 1.0)
    return m

# glow quads in module-local coords (x0,x1,z0,z1,y) facing -Y
GLOW = {
    "cabin-window-a": (-0.21, 0.21, 0.39, 0.81, -0.45),
    "cabin-window-b": (-0.21, 0.21, 0.39, 0.81, -0.45),
    "cabin-window-c": (-0.21, 0.21, 0.39, 0.81, -0.45),
    # dormer window is a solid pane on the dormer front wall: glow sits just in front of it
    "cabin-roof-snow-dormer": (-0.135, 0.135, 0.375, 0.625, -0.517),
}

def xform(loc, rot_deg, mirror=False):
    M = Matrix.Translation(Vector(loc)) @ Matrix.Rotation(math.radians(rot_deg), 4, 'Z')
    if mirror:
        M = M @ Matrix.Scale(-1, 4, Vector((1, 0, 0)))
    return M

# ---------------------------------------------------------------- house builder
class House:
    def __init__(self, key):
        self.key = key
        self.parts = []      # (mesh)
        self.glows = []      # list of 4 world verts
        self.chimneys = []   # world (x,y,z) of chimney top centres (module units)
        self.roof_top = 0.0

    def put(self, name, loc, rot=0.0, mirror=False, scale=1.0, clip_lo=False, clip_hi=False, ymin=None, ymax=None):
        t = get_template(name)
        me = t.copy()
        # Roof slopes are 1.4 long along local Y and would overlap (z-fight) their neighbours:
        # trim interior seams back to the 1-unit cell boundary (y=+-0.5). ymin/ymax: arbitrary local-Y window.
        if clip_lo:
            ymin = -0.5
        if clip_hi:
            ymax = 0.5
        if ymin is not None or ymax is not None:
            bm = bmesh.new(); bm.from_mesh(me)
            if ymin is not None:
                bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-5,
                                       plane_co=(0, ymin, 0), plane_no=(0, -1, 0), clear_outer=True)
            if ymax is not None:
                bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-5,
                                       plane_co=(0, ymax, 0), plane_no=(0, 1, 0), clear_outer=True)
            bm.to_mesh(me); bm.free()
        M = xform(loc, rot, mirror)
        if scale != 1.0:
            M = M @ Matrix.Scale(scale, 4)
        me.transform(M)
        if mirror:
            bm = bmesh.new(); bm.from_mesh(me)
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
            bm.to_mesh(me); bm.free()
        self.parts.append(me)
        if name in GLOW:
            x0, x1, z0, z1, y = GLOW[name]
            # CCW seen from -Y  -> normal -Y
            q = [Vector((x0, y, z0)), Vector((x1, y, z0)), Vector((x1, y, z1)), Vector((x0, y, z1))]
            self.glows.append([M @ v for v in q])
        if name == "cabin-roof-snow-chimney":
            vs = [v.co for v in t.vertices if v.co.z > 1.15 and v.co.x > -0.12]
            c = Vector(((min(v.x for v in vs) + max(v.x for v in vs)) / 2, (min(v.y for v in vs) + max(v.y for v in vs)) / 2, max(v.z for v in vs)))
            self.chimneys.append(M @ c)
        return me

    # --- structural helpers -------------------------------------------------
    def shell(self, W, storeys, front, back, left, right, roof_front, roof_back, corner="cabin-corner"):
        """front/back: list per storey of W module names (front: left->right as seen from outside = -X..+X,
        back listed in -X..+X order too). left/right: per storey list of 2 names (front cell, back cell)."""
        self.W, self.S = W, storeys
        xs = [i - (W - 1) / 2.0 for i in range(W)]
        hx = W / 2.0
        for s in range(storeys):
            z = float(s)
            for i, cx in enumerate(xs):
                self.put(front[s][i], (cx, -0.5, z), 0)
                self.put(back[s][i], (cx, 0.5, z), 180)
            for j, cy in enumerate((-0.5, 0.5)):
                self.put(left[s][j], (-hx + 0.5, cy, z), -90)
                self.put(right[s][j], (hx - 0.5, cy, z), 90)
            # corner posts
            self.put(corner, (xs[0], -0.5, z), 0)
            self.put(corner, (xs[-1], -0.5, z), 90)
            self.put(corner, (xs[-1], 0.5, z), 180)
            self.put(corner, (xs[0], 0.5, z), -90)
        S = float(storeys)
        # gable ends (apex at y=0, z=S+1)
        self.put("cabin-wall-roof", (-hx + 0.5, -0.5, S), -90)
        self.put("cabin-wall-roof", (-hx + 0.5, 0.5, S), -90, mirror=True)
        self.put("cabin-wall-roof", (hx - 0.5, 0.5, S), 90)
        self.put("cabin-wall-roof", (hx - 0.5, -0.5, S), 90, mirror=True)
        # roof slopes
        for i, cx in enumerate(xs):
            if roof_front[i] == "cabin-roof-snow-dormer":
                self.put(roof_front[i], (cx, -0.5, S), 0)
                # dormer on a gable-end cell: its low eave would expose the gable wall's sloped top.
                # Add the outer strip of a normal slope there (forms a valley against the dormer roof).
                if i == 0:
                    self.put(R, (cx, -0.5, S), -90, ymax=-0.38)
                if i == W - 1:
                    self.put(R, (cx, -0.5, S), -90, ymin=0.38)
            else:
                # rot -90: local +Y -> world +X
                self.put(roof_front[i], (cx, -0.5, S), -90, clip_lo=i > 0, clip_hi=i < W - 1)
            # rot +90: local +Y -> world -X
            self.put(roof_back[i], (cx, 0.5, S), 90, clip_lo=i < W - 1, clip_hi=i > 0)
        self.roof_top = S + 1.34

    def eave_lights(self, kinds):
        xs = [i - (self.W - 1) / 2.0 for i in range(self.W)]
        S = float(self.S)
        for cx, k in zip(xs, kinds):
            self.put(k, (cx, -1.27, S - 0.45), 0)

    # --- finalize ------------------------------------------------------------
    def finalize(self):
        col = bpy.context.scene.collection
        key = self.key
        # Body
        objs = []
        for me in self.parts:
            o = bpy.data.objects.new("part", me)
            col.objects.link(o)
            objs.append(o)
        body = objs[0]
        with bpy.context.temp_override(active_object=body, selected_editable_objects=objs, object=body):
            bpy.ops.object.join()
        body.name = "Body"; body.data.name = key + "_Body"
        # Glow quads
        gme = bpy.data.meshes.new(key + "_WindowGlow")
        verts, faces = [], []
        for q in self.glows:
            b = len(verts); verts += [tuple(v) for v in q]; faces.append((b, b + 1, b + 2, b + 3))
        gme.from_pydata(verts, [], faces)
        gme.materials.append(glow_material())
        uv = gme.uv_layers.new(name="UVMap")
        for p in gme.polygons:
            for li, (u, v) in zip(p.loop_indices, [(0, 0), (1, 0), (1, 1), (0, 1)]):
                uv.data[li].uv = (u, v)
        glow = bpy.data.objects.new("WindowGlow", gme)
        col.objects.link(glow)
        # scale to metres (geometry already centred: x/y centred, z=0 floor bottom)
        S4 = Matrix.Scale(SCALE, 4)
        body.data.transform(S4)
        gme.transform(S4)
        body.data.update(); gme.update()
        root = bpy.data.objects.new("House_" + key, None)
        root.empty_display_type = 'PLAIN_AXES'
        col.objects.link(root)
        body.parent = root; glow.parent = root
        self.body, self.glow, self.root = body, glow, root
        return root

    def metrics(self):
        vs = [v.co for v in self.body.data.vertices]
        mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
        mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
        roofvs = [v.z for v in vs]
        chim = []
        for c in self.chimneys:
            b = c * SCALE
            chim.append({
                "blender_xyz": [round(b.x, 3), round(b.y, 3), round(b.z, 3)],
                "unity_local_xyz": [round(-b.x, 3), round(b.z, 3), round(-b.y, 3)],
                "top_height_m": round(b.z, 3),
            })
        # snow ridge is the highest point of the house (Kenney chimney tops sit ~0.26 m below it)
        ridge_top = mx.z
        return {
            "fbx": "Assets/Art/Generated/House_%s.fbx" % self.key,
            "modules_wide_x": self.W, "modules_deep": 2, "storeys": self.S,
            "footprint_walls_width_m": round((self.W + 0.3) * SCALE, 3),
            "footprint_walls_depth_m": round((2 + 0.3) * SCALE, 3),
            "footprint_grid_width_m": self.W * SCALE, "footprint_grid_depth_m": 2 * SCALE,
            "bounds_with_roof_overhang_blender": {"min": [round(c, 3) for c in mn], "max": [round(c, 3) for c in mx]},
            "bounds_size_unity_xyz_m": [round(mx.x - mn.x, 3), round(mx.z - mn.z, 3), round(mx.y - mn.y, 3)],
            "eave_height_m": self.S * SCALE,
            "roof_ridge_top_m": round(ridge_top, 3),
            "overall_top_m": round(mx.z, 3),
            "chimneys": chim,
            "door_facing": "Blender -Y / Unity +Z",
            "window_glow_quads": len(self.glows),
        }

# ---------------------------------------------------------------- variants
W_A, W_B, W_C = "cabin-window-a", "cabin-window-b", "cabin-window-c"
WALL, DOOR, WREATHWALL = "cabin-wall", "cabin-door-rotate", "cabin-wall-wreath"
R, RC, RD = "cabin-roof-snow", "cabin-roof-snow-chimney", "cabin-roof-snow-dormer"
LC, LR, LG = "lights-colored", "lights-red", "lights-green"

def door_wreath(h, cx, z=0.0):
    # wreath hung on the door, in front of the door leaf
    h.put("wreath-decorated", (cx - 0.05, -1.24, z + 0.36), 0, scale=0.55)

def lantern(h, cx, z=0.0):
    h.put("lantern-hanging", (cx, -1.15, z + 0.9), 0, scale=0.8)

def build_A():
    h = House("A")
    h.shell(2, 1,
            front=[[W_C, DOOR]], back=[[W_A, WALL]],
            left=[[W_A, WALL]], right=[[WALL, W_B]],
            roof_front=[R, R], roof_back=[R, RC])
    door_wreath(h, 0.5 - 0.05)
    lantern(h, -0.01)
    h.eave_lights([LC, LC])
    h.put("snow-pile", (-1.0, -1.45, 0), 0, scale=0.7)
    return h

def build_B():
    h = House("B")
    h.shell(3, 1,
            front=[[W_A, DOOR, W_C]], back=[[W_B, WALL, W_B]],
            left=[[WREATHWALL, W_A]], right=[[W_A, WALL]],
            roof_front=[R, RD, R], roof_back=[RC, R, R])
    door_wreath(h, 0.0 - 0.05)
    lantern(h, 0.0 + 0.42)
    h.eave_lights([LR, LC, LG])
    h.put("snow-pile", (1.4, -1.45, 0), 0, scale=0.7)
    return h

def build_C():
    h = House("C")
    h.shell(2, 2,
            front=[[DOOR, W_C], [W_A, W_A]], back=[[WALL, W_B], [W_A, WALL]],
            left=[[W_A, WALL], [WREATHWALL, W_B]], right=[[WALL, W_A], [W_B, WALL]],
            roof_front=[R, R], roof_back=[RC, R])
    door_wreath(h, -0.5 - 0.05)
    lantern(h, -0.5 + 0.42)
    h.eave_lights([LC, LC])
    h.eave_lights_lower = True
    # second string over the ground floor (along the top of the ground-floor front wall)
    for cx, k in zip((-0.5, 0.5), (LG, LR)):
        h.put(k, (cx, -1.27, 1.0 - 0.36), 0)
    return h

def build_D():
    h = House("D")
    h.shell(3, 2,
            front=[[W_C, DOOR, W_C], [W_B, WREATHWALL, W_B]],
            back=[[W_A, WALL, W_A], [WALL, W_B, WALL]],
            left=[[W_A, W_A], [W_B, WALL]], right=[[W_A, WALL], [WALL, W_A]],
            roof_front=[RD, RC, RD], roof_back=[R, R, RC])
    door_wreath(h, 0.0 - 0.05)
    lantern(h, -0.42)
    lantern(h, 0.42)
    h.eave_lights([LC, LC, LC])
    h.put("snow-pile", (-1.5, -1.45, 0), 0, scale=0.7)
    h.put("snow-pile", (1.6, 1.45, 0), 180, scale=0.8)
    return h

BUILDERS = {"A": build_A, "B": build_B, "C": build_C, "D": build_D}

# ---------------------------------------------------------------- render
def setup_render(target_h):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x = 900; sc.render.resolution_y = 900
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.18, 0.22, 0.35, 1); bg.inputs[1].default_value = 1.0
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN'))
    sc.collection.objects.link(sun); sun.rotation_euler = (math.radians(45), 0, math.radians(-35)); sun.data.energy = 3.0
    # ground
    bpy.ops.mesh.primitive_plane_add(size=80)
    g = bpy.context.active_object; g.name = "ground"
    gm = bpy.data.materials.new("ground"); gm.diffuse_color = (0.85, 0.88, 0.95, 1)
    gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.8, 0.84, 0.92, 1)
    g.data.materials.append(gm)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'
    return sc, cam

def render_house(key, size):
    sc, cam = setup_render(size)
    span = max(size) * 1.25
    cam.data.ortho_scale = span
    tgt = Vector((0, 0, size[2] * 0.45))
    views = {
        "front": Vector((-0.55, -1.0, 0.7)),
        "back": Vector((0.6, 1.0, 0.6)),
        "top": Vector((0, -0.0001, 1)),
        "side": Vector((-1.0, -0.35, 0.45)),
    }
    for tag, d in views.items():
        cam.location = tgt + d.normalized() * 60
        cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(RENDER_DIR, "House_%s_%s.png" % (key, tag))
        bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- export / verify
def export(root, path):
    bpy.ops.object.select_all(action='DESELECT')
    for o in [root] + list(root.children):
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             path_mode='STRIP', mesh_smooth_type='FACE')

def verify(path):
    reset()
    bpy.ops.import_scene.fbx(filepath=path, axis_forward='-Z', axis_up='Y')
    res = {}
    pts = []
    for o in bpy.data.objects:
        if o.type == 'MESH':
            pts += [o.matrix_world @ Vector(c) for c in o.bound_box]
        res[o.name] = (o.type, o.parent.name if o.parent else None,
                       [m.name for m in o.data.materials] if o.type == 'MESH' else None)
    mn = [min(p[i] for p in pts) for i in range(3)]; mx = [max(p[i] for p in pts) for i in range(3)]
    print("VERIFY %s" % os.path.basename(path))
    for k, v in res.items():
        print("   ", k, v)
    print("    size X=%.2f Y=%.2f Z(up)=%.2f  min=%s max=%s" % (mx[0] - mn[0], mx[1] - mn[1], mx[2] - mn[2],
          [round(c, 2) for c in mn], [round(c, 2) for c in mx]))

# ---------------------------------------------------------------- main
def main():
    os.makedirs(OUT_DIR, exist_ok=True); os.makedirs(RENDER_DIR, exist_ok=True)
    metrics = {}
    if os.path.exists(METRICS):
        try:
            metrics = json.load(open(METRICS)).get("houses", {})
        except Exception:
            metrics = {}
    keys = ONLY or list(BUILDERS)
    for key in keys:
        reset(); TEMPLATES.clear()
        h = BUILDERS[key]()
        root = h.finalize()
        path = os.path.join(OUT_DIR, "House_%s.fbx" % key)
        export(root, path)
        m = h.metrics(); metrics["House_" + key] = m
        print("BUILT", key, json.dumps(m))
        if DO_RENDER:
            b = m["bounds_with_roof_overhang_blender"]
            size = [b["max"][i] - b["min"][i] for i in range(3)]
            render_house(key, size)
    out = {
        "units": "metres (1 Kenney module = 4 m, storey height 4 m)",
        "origin": "ground centre of footprint (x/z centred, y=0 at floor bottom)",
        "coordinate_convention": "blender_xyz = Blender Z-up coordinates of the exported model; "
                                 "unity_local_xyz = (-blender.x, blender.z, -blender.y) i.e. position relative to "
                                 "the House_X root in Unity after FBX import (Unity negates X for handedness). "
                                 "Front door faces Blender -Y = Unity +Z.",
        "houses": dict(sorted(metrics.items())),
    }
    with open(METRICS, "w") as f:
        json.dump(out, f, indent=2)
    if DO_VERIFY:
        for key in keys:
            verify(os.path.join(OUT_DIR, "House_%s.fbx" % key))

main()
