"""
build_player_visual.py  --  SantaRush player visual (Santa + sleigh + 4 reindeer + harness)

Run (PowerShell):
  & "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --python build_player_visual.py -- [--render] [--verify]

Conventions: Blender Z-up, team front faces Blender -Y (exported as Unity +Z forward).
All inputs CC0 (Polygonal Mind Santa, Kenney Holiday Kit).
"""
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix, Euler, Quaternion

ROOT = r"C:\Users\Boti\New folder"
SANTA_GLB = ROOT + r"\staging\downloads\santa_polygonalmind.glb"
KENNEY = ROOT + r"\SantaRush\Assets\Art\Kenney\HolidayKit"
OUT_FBX = ROOT + r"\SantaRush\Assets\Art\Generated\PlayerVisual.fbx"
OUT_TEX = ROOT + r"\SantaRush\Assets\Art\Characters\Santa\Santa_Albedo.png"
RENDER_DIR = ROOT + r"\staging\renders\player"

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
DO_RENDER = "--render" in argv
DO_VERIFY = "--verify" in argv

# ---------------------------------------------------------------- helpers
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def mat(name, rgb, emit=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    m.diffuse_color = (*rgb, 1.0)
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1.0)
    b.inputs["Roughness"].default_value = 0.7
    if emit > 0:
        b.inputs["Emission Color"].default_value = (*rgb, 1.0)
        b.inputs["Emission Strength"].default_value = emit
    return m

def link(obj):
    bpy.context.scene.collection.objects.link(obj)
    return obj

def mesh_obj(name, bm, material):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    me.materials.append(material)
    return link(bpy.data.objects.new(name, me))

def catmull(pts, sub=3, closed=False):
    """Catmull-Rom resample of 2D/3D points (keeps endpoints)."""
    P = [Vector(p) for p in pts]
    out = []
    n = len(P)
    for i in range(n - 1):
        p0 = P[max(i - 1, 0)]; p1 = P[i]; p2 = P[i + 1]; p3 = P[min(i + 2, n - 1)]
        for k in range(sub):
            t = k / sub
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    out.append(P[-1])
    return out

def prism(name, yz, x0, x1, material):
    """Extrude a closed (y,z) profile polygon across X from x0 to x1."""
    bm = bmesh.new()
    a = [bm.verts.new((x0, p[0], p[1])) for p in yz]
    b = [bm.verts.new((x1, p[0], p[1])) for p in yz]
    bm.faces.new(a); bm.faces.new(list(reversed(b)))
    n = len(yz)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((a[i], a[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mesh_obj(name, bm, material)

def box(name, mn, mx, material):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    c = (Vector(mn) + Vector(mx)) / 2; s = Vector(mx) - Vector(mn)
    for v in bm.verts:
        v.co = Vector((v.co.x * s.x, v.co.y * s.y, v.co.z * s.z)) + c
    return mesh_obj(name, bm, material)

def tube(name, pts3, radius, material, sides=4):
    """Low-poly tube along a polyline (square/hex cross-section)."""
    bm = bmesh.new()
    P = [Vector(p) for p in pts3]
    rings = []
    prev_n = None
    for i, p in enumerate(P):
        t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        n = prev_n if prev_n is not None else (t.orthogonal()).normalized()
        n = (n - t * n.dot(t)).normalized(); prev_n = n
        bnorm = t.cross(n)
        ring = []
        for k in range(sides):
            ang = 2 * math.pi * k / sides + math.pi / sides
            ring.append(bm.verts.new(p + radius * (math.cos(ang) * n + math.sin(ang) * bnorm)))
        rings.append(ring)
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(sides):
            j = (k + 1) % sides
            bm.faces.new((r0[k], r0[j], r1[j], r1[k]))
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mesh_obj(name, bm, material)

def strap(name, p1, p2, radius, material, sides=4):
    return tube(name, [p1, p2], radius, material, sides)

def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before]

def join(objs, name):
    objs = [o for o in objs if o.type == 'MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = name; o.data.name = name
    return o

def apply_xform(o):
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

def unparent_keep(o):
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw

def set_origin(o, world_pt):
    """Move object origin to world_pt without moving geometry (rot/scale already applied)."""
    bpy.context.view_layer.update()
    world_pt = Vector(world_pt)
    off = world_pt - o.matrix_world.translation
    o.data.transform(Matrix.Translation(-off))
    o.location = o.location + off          # objects are unparented when this is called
    bpy.context.view_layer.update()

def world_bbox(o):
    # from vertices (bound_box can be stale right after mesh.transform())
    bpy.context.view_layer.update()
    mw = o.matrix_world
    cs = [mw @ v.co for v in o.data.vertices]
    return (Vector([min(c[i] for c in cs) for i in range(3)]), Vector([max(c[i] for c in cs) for i in range(3)]))

def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)

def triangulate(o):
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.triangulate(bm, faces=bm.faces, quad_method='BEAUTY', ngon_method='BEAUTY')
    bm.to_mesh(o.data); bm.free()

def flat(o):
    for p in o.data.polygons: p.use_smooth = False

# ---------------------------------------------------------------- build
def build():
    reset()
    RED = mat("SleighRed", (0.55, 0.03, 0.03))
    GOLD = mat("SleighGold", (0.85, 0.6, 0.12))
    DARK = mat("SleighDark", (0.09, 0.05, 0.04))
    SACK = mat("SackBrown", (0.42, 0.26, 0.13))
    NOSE = mat("NoseRed", (1.0, 0.05, 0.03), emit=4.0)

    # ---------------- sleigh body (front = -Y), floor at z 0.45, runners touch z 0
    FLOOR = 0.45
    top_chain = [(-1.25, FLOOR), (-1.45, 0.55), (-1.58, 0.8), (-1.6, 1.05), (-1.5, 1.25), (-1.35, 1.3),
                 (-1.2, 1.15), (-0.9, 1.0), (-0.4, 0.95), (0.0, 1.0), (0.2, 1.1), (0.3, 1.32), (0.42, 1.46),
                 (0.55, 1.5), (0.66, 1.4), (0.7, 1.15), (0.85, 1.02), (1.25, 1.0), (1.45, 1.1),
                 (1.57, 1.17), (1.52, 0.9), (1.45, FLOOR)]
    side = [tuple(p) for p in catmull(top_chain, sub=2)]
    parts = []
    for sx in (-1, 1):
        parts.append(prism("side", side, sx * 0.72, sx * 0.80, RED))
        # gold trim along top edge of side panel (skip bottom corners)
        trim = [Vector((sx * 0.81, p[0], p[1])) for p in catmull(top_chain[2:-1], sub=2)]
        parts.append(tube("trim", trim, 0.035, GOLD))
        # gold lower stripe
        parts.append(box("stripe", (sx * 0.81 - 0.015, -1.3, FLOOR + 0.03), (sx * 0.81 + 0.015, 1.45, FLOOR + 0.09), GOLD))
    parts.append(box("floor", (-0.72, -1.4, FLOOR), (0.72, 1.48, FLOOR + 0.1), RED))
    dash = [(-1.42, FLOOR), (-1.55, 0.8), (-1.57, 1.05), (-1.48, 1.22), (-1.35, 1.27), (-1.27, 1.18), (-1.38, 1.0), (-1.32, FLOOR)]
    parts.append(prism("dash", dash, -0.72, 0.72, RED))
    seatback = [(0.2, FLOOR), (0.2, 1.1), (0.3, 1.32), (0.42, 1.46), (0.55, 1.5), (0.66, 1.4), (0.6, 1.1), (0.45, FLOOR)]
    parts.append(prism("seatback", seatback, -0.72, 0.72, RED))
    parts.append(tube("seatback_trim", [(-0.8, 0.53, 1.52), (0.8, 0.53, 1.52)], 0.04, GOLD, sides=6))
    parts.append(tube("dash_trim", [(-0.8, -1.38, 1.29), (0.8, -1.38, 1.29)], 0.035, GOLD, sides=6))
    rear = [(1.3, FLOOR), (1.3, 1.0), (1.45, 1.1), (1.57, 1.17), (1.52, 0.9), (1.45, FLOOR)]
    parts.append(prism("rearwall", rear, -0.72, 0.72, RED))
    parts.append(box("seat", (-0.72, -0.2, FLOOR + 0.1), (0.72, 0.2, 0.85), DARK))
    # runners (gold, curled front) + struts
    run_key = [(1.65, 0.16), (1.55, 0.05), (1.3, 0.035), (0.0, 0.035), (-1.3, 0.035), (-1.6, 0.1), (-1.82, 0.3),
               (-1.9, 0.55), (-1.82, 0.75), (-1.65, 0.8), (-1.55, 0.68), (-1.6, 0.58)]
    for sx in (-1, 1):
        x = sx * 0.66
        parts.append(tube("runner", [Vector((x, p[0], p[1])) for p in catmull(run_key, sub=2)], 0.045, GOLD))
        for y in (-1.05, 0.0, 1.05):
            parts.append(box("strut", (x - 0.035, y - 0.04, 0.05), (x + 0.035, y + 0.04, FLOOR + 0.02), GOLD))
    parts.append(box("crossbar", (-0.7, -1.62, 0.55), (0.7, -1.56, 0.62), GOLD))

    # gift sack (low-poly rounded) + tie
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=7, radius=1.0)
    for v in bm.verts:
        z = v.co.z
        sq = 1.0 - 0.35 * max(z, 0) ** 2      # taper towards neck
        v.co = Vector((v.co.x * 0.5 * sq, v.co.y * 0.38 * sq, z * 0.55 * (0.85 if z < 0 else 1.0)))
    sack = mesh_obj("sack", bm, SACK); sack.location = (0.12, 1.0, FLOOR + 0.1 + 0.47); sack.rotation_euler = (0, 0, math.radians(8))
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=0.09, radius2=0.2, depth=0.25)
    neck = mesh_obj("sackneck", bm, SACK); neck.location = (0.12, 1.0, FLOOR + 0.1 + 0.47 + 0.6)
    parts += [sack, neck]
    parts.append(tube("sacktie", [(0.12 + 0.11 * math.cos(a), 1.0 + 0.11 * math.sin(a), FLOOR + 0.1 + 0.47 + 0.52)
                                  for a in [2 * math.pi * k / 8 for k in range(9)]], 0.025, GOLD))

    # Kenney presents
    presents = [("present-a-cube", (-0.42, 1.0, FLOOR + 0.1), 15, 1.0),
                ("present-b-round", (0.5, 1.15, FLOOR + 0.1), -20, 0.9),
                ("present-b-cube", (-0.42, 1.05, FLOOR + 0.1 + 0.57), 40, 0.75),
                ("present-a-rectangle", (0.0, -1.0, FLOOR + 0.1), 0, 0.8)]   # one at Santa's feet
    for nm, loc, rz, sc in presents:
        objs = import_fbx(os.path.join(KENNEY, nm + ".fbx"))
        for o in objs: unparent_keep(o)
        p = join(objs, nm)
        p.matrix_world = Matrix.Translation(loc) @ Matrix.Rotation(math.radians(rz), 4, 'Z') @ Matrix.Scale(sc, 4) @ p.matrix_world
        parts.append(p)

    for o in parts: apply_xform(o)
    sleigh = join(parts, "Sleigh")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # ---------------- Santa (GLB: faces +X, arms along +/-Y, 5.17 units tall)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=SANTA_GLB)
    new = [o for o in bpy.data.objects if o not in before]
    santa = [o for o in new if o.type == 'MESH'][0]
    unparent_keep(santa)
    for o in new:
        if o is not santa: bpy.data.objects.remove(o)
    apply_xform(santa)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    santa.name = santa.data.name = "Santa"
    smat = santa.data.materials[0]; smat.name = "Santa"
    # pose: arms forward to "hold reins", legs bent into a seated pose (mesh is made of loose islands)
    bm = bmesh.new(); bm.from_mesh(santa.data); bm.verts.ensure_lookup_table()
    seen = set(); islands = []
    for v in bm.verts:
        if v.index in seen: continue
        st = [v]; comp = []; seen.add(v.index)
        while st:
            a = st.pop(); comp.append(a)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b.index not in seen: seen.add(b.index); st.append(b)
        islands.append(comp)
    HIP_Z, KNEE_Z, SH_Z = 1.75, 0.95, 3.1
    hand_pts = {1: [], -1: []}
    for comp in islands:
        zs = [v.co.z for v in comp]; ys = [v.co.y for v in comp]; xs = [v.co.x for v in comp]
        if min(zs) > 2.95 and max(zs) < 3.25 and max(abs(y) for y in ys) > 0.3:      # arm island
            sgn = 1 if sum(ys) > 0 else -1
            sh = Vector((0.0, sgn * 0.4, SH_Z))
            tgt = Vector((0.85, sgn * 0.3, -0.32)).normalized()
            q = Vector((0, sgn, 0)).rotation_difference(tgt)
            for v in comp:
                v.co = sh + q @ (v.co - sh)
                if abs(v.co.x) > 1.0: hand_pts[sgn].append(v.co.copy())
        elif max(zs) < 1.83 and (max(xs) - min(xs)) < 0.3:                             # leg/foot island
            rot = Matrix.Rotation(math.radians(-90), 3, 'Y')
            for v in comp:
                if v.co.z >= KNEE_Z:
                    piv = Vector((0, v.co.y, HIP_Z)); v.co = piv + rot @ (v.co - piv)
                else:
                    v.co = v.co + Vector((HIP_Z - KNEE_Z, 0, HIP_Z - KNEE_Z))
    bm.to_mesh(santa.data); bm.free()
    # 2.1 m standing-equivalent: the cartoon Santa has very long legs (~40% of height); folded/seated
    # his torso+head then read at the right size against the 3 m sleigh and the 1.5x reindeer.
    S = 2.1 / 5.167
    SEAT_TOP = 0.85
    santa_origin = Vector((0.0, 0.0, SEAT_TOP))          # hips on the seat
    capsule_bottom = 1.63
    # local: forward +X -> world -Y : rotate -90 about Z; capsule bottom sits on the seat
    M_santa = Matrix.Translation((0, 0.0, SEAT_TOP - capsule_bottom * S + 0.02)) @ Matrix.Rotation(math.radians(-90), 4, 'Z') @ Matrix.Scale(S, 4)
    santa.data.transform(M_santa)
    hands = {k: (M_santa @ (sum(v, Vector()) / len(v))) for k, v in hand_pts.items() if v}
    santa_head_top = max((v.co.z for v in santa.data.vertices))

    # ---------------- reindeer (Kenney: faces -Y, 1.12 tall)
    RS = 1.5
    PITCH = math.radians(-12)        # nose up
    deer = {}
    # Team faces -Y, so the team's LEFT is Blender +X (= Unity -X after the FBX handedness flip,
    # i.e. left of the Unity +Z forward axis).
    layout = {"Reindeer_BL": (0.8, -3.4, 0.35), "Reindeer_BR": (-0.8, -3.4, 0.35),
              "Reindeer_FL": (0.8, -5.55, 0.6), "Reindeer_FR": (-0.8, -5.55, 0.6)}
    deer_M = {}
    for nm, (x, y, z) in layout.items():
        objs = import_fbx(os.path.join(KENNEY, "reindeer.fbx"))
        for o in objs: unparent_keep(o)
        d = join(objs, nm)
        apply_xform(d); d.location = (0, 0, 0)
        M = Matrix.Translation((x, y, z)) @ Matrix.Rotation(PITCH, 4, 'X') @ Matrix.Scale(RS, 4)
        d.data.transform(M)
        deer_M[nm] = M
        mn, mx = world_bbox(d)
        set_origin(d, (mn + mx) / 2)        # origin = body centre (bbox centre)
        deer[nm] = d
    # local attach points on the Kenney reindeer (unscaled, -Y forward)
    L_COLLAR = Vector((0, -0.18, 0.62))
    L_HEAD = Vector((0, -0.38, 0.8))
    L_NOSE = Vector((0, -0.47, 0.8))

    # red nose for front-left
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.075)
    nose = mesh_obj("nose", bm, NOSE)
    nose.data.transform(Matrix.Translation(deer_M["Reindeer_FL"] @ L_NOSE))
    d = deer["Reindeer_FL"]
    nose.data.transform(Matrix.Translation(-d.matrix_world.translation))
    nose.matrix_world = d.matrix_world.copy()
    bpy.ops.object.select_all(action='DESELECT'); nose.select_set(True); d.select_set(True)
    bpy.context.view_layer.objects.active = d; bpy.ops.object.join()

    # ---------------- harness
    hp = []
    col = {k: deer_M[k] @ L_COLLAR for k in deer_M}
    head = {k: deer_M[k] @ L_HEAD for k in deer_M}
    shaft_start = Vector((0, -1.6, 0.6))
    front_yoke = (col["Reindeer_FL"] + col["Reindeer_FR"]) / 2
    back_yoke = (col["Reindeer_BL"] + col["Reindeer_BR"]) / 2
    # centre pole: sleigh -> back yoke -> front yoke
    hp.append(tube("pole", [shaft_start, Vector((0, back_yoke.y, back_yoke.z - 0.15)), Vector((0, front_yoke.y, front_yoke.z - 0.15))], 0.045, DARK, sides=6))
    for a, b in (("Reindeer_BL", "Reindeer_BR"), ("Reindeer_FL", "Reindeer_FR")):
        yk = (col[a] + col[b]) / 2
        hp.append(strap("yoke", col[a], col[b], 0.035, GOLD, sides=6))
        hp.append(strap("yokepost", Vector((0, yk.y, yk.z - 0.15)), yk, 0.03, DARK))
    for k in deer_M:
        # collar ring around the neck
        bm = bmesh.new()
        bmesh.ops.create_circle(bm, cap_ends=False, segments=10, radius=1.0)
        ring = [v.co.copy() for v in bm.verts]; bm.free()
        M = deer_M[k] @ Matrix.Translation(L_COLLAR) @ Matrix.Rotation(math.radians(-25), 4, 'X') @ Matrix.Rotation(math.radians(90), 4, 'X')
        pts = [M @ Vector((p.x * 0.17, 0, p.y * 0.17)) for p in ring] + [M @ Vector((ring[0].x * 0.17, 0, ring[0].y * 0.17))]
        hp.append(tube("collar", pts, 0.03, GOLD))
    # traces from sleigh front corners to back reindeer collars, back collar side -> front collar
    # traces run along both flanks of every reindeer (rear flank -> front flank -> collar)
    L_FLANK_R = Vector((0.0, 0.3, 0.42)); L_FLANK_F = Vector((0.0, -0.12, 0.45)); FLANK_X = 0.27
    pole_mid = Vector((0, back_yoke.y - 0.05, back_yoke.z - 0.15))
    for b, f in (("Reindeer_BL", "Reindeer_FL"), ("Reindeer_BR", "Reindeer_FR")):
        sx = 1 if layout[b][0] > 0 else -1
        for k, start in ((b, None), (f, pole_mid)):
            for side in (-1, 1):
                fr = deer_M[k] @ (L_FLANK_R + Vector((side * FLANK_X, 0, 0)))
                ff = deer_M[k] @ (L_FLANK_F + Vector((side * FLANK_X, 0, 0)))
                cc = deer_M[k] @ (L_COLLAR + Vector((side * 0.12, 0, -0.1)))
                st = start if start is not None else Vector((sx * (0.62 if side == sx else 0.3), -1.62, 0.6))
                hp.append(tube("trace", [st, fr, ff, cc], 0.022, DARK))
    # reins from Santa's hands to the back reindeer heads, then on to the front heads
    for b, f in (("Reindeer_BL", "Reindeer_FL"), ("Reindeer_BR", "Reindeer_FR")):
        sx = 1 if layout[b][0] > 0 else -1
        # Santa's local +Y arm maps to world +X after the -90deg Z rotation
        hand = hands[1] if sx > 0 else hands[-1]
        hp.append(tube("rein", [hand, (hand + head[b]) / 2 + Vector((0, 0, 0.25)), head[b]], 0.018, GOLD))
        hp.append(tube("rein2", [head[b], (head[b] + head[f]) / 2 + Vector((0, 0, 0.25)), head[f]], 0.018, GOLD))
    harness = join(hp, "Harness")

    # ---------------- pivot: bbox centre of the Sleigh (centre of volume approx)
    mn, mx = world_bbox(sleigh)
    pivot = (mn + mx) / 2
    print("SLEIGH bbox", tuple(mn), tuple(mx), "pivot (design space)", tuple(pivot))
    meshes = [sleigh, santa, harness] + list(deer.values())
    for o in meshes:
        o.location = o.location - pivot
    bpy.context.view_layer.update()
    # put Santa's origin at his hips on the seat, sleigh/harness origin at pivot
    set_origin(santa, santa_origin - pivot)
    for o in [sleigh, harness]:
        set_origin(o, Vector((0, 0, 0)))
    for o in meshes:
        triangulate(o); flat(o)

    # unify Kenney materials -> "Kenney"
    km = None
    for m in list(bpy.data.materials):
        if m.name.startswith("colormap"):
            if km is None: km = m; km.name = "Kenney"
    for o in meshes:
        for i, m in enumerate(o.data.materials):
            if m and m.name.startswith("colormap"): o.data.materials[i] = km
        o.data.validate()
    for m in list(bpy.data.materials):
        if m.name.startswith("colormap") and m.users == 0: bpy.data.materials.remove(m)

    # ---------------- root + attach points
    root = link(bpy.data.objects.new("PlayerVisual", None))
    def empty(name, loc, size=0.3):
        e = link(bpy.data.objects.new(name, None)); e.empty_display_size = size; e.location = Vector(loc) - pivot
        return e
    att = [empty("Attach_GiftDrop", (0, 1.15, 0.2)),
           empty("Attach_BoostFX", (0, 2.1, 0.6)),
           empty("Attach_CameraTarget", (0, 0, SEAT_TOP + 1.5)),
           empty("Attach_Lantern", (0, -1.75, 1.3))]
    for o in meshes + att:
        o.parent = root; o.matrix_parent_inverse = Matrix.Identity(4)
    sleigh_obj = sleigh

    # ---------------- Santa texture -> PNG
    img = None
    for n in smat.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image: img = n.image
    if img:
        img.save(filepath=OUT_TEX)
        # re-point the material at the saved PNG so the FBX references/embeds Santa_Albedo.png
        new_img = bpy.data.images.load(OUT_TEX, check_existing=False)
        new_img.name = "Santa_Albedo"
        for n in smat.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image is img: n.image = new_img
        bpy.data.images.remove(img)
        print("Saved texture", OUT_TEX, tuple(new_img.size))

    # ---------------- report
    bpy.context.view_layer.update()
    print("=== BUILD REPORT (pivot shift applied) pivot design z =", round(pivot.z, 3))
    for o in [root] + meshes + att:
        mnb, mxb = (world_bbox(o) if o.type == 'MESH' else (o.matrix_world.translation, o.matrix_world.translation))
        print("OBJ %-20s loc=(%.2f, %.2f, %.2f) dims=(%.2f, %.2f, %.2f) tris=%s mats=%s" % (
            o.name, *o.matrix_world.translation, *(mxb - mnb),
            tris(o) if o.type == 'MESH' else '-', [m.name for m in o.data.materials] if o.type == 'MESH' else '-'))
    allmn = Vector([min(world_bbox(o)[0][i] for o in meshes) for i in range(3)])
    allmx = Vector([max(world_bbox(o)[1][i] for o in meshes) for i in range(3)])
    print("TEAM bbox", tuple(round(v, 3) for v in allmn), tuple(round(v, 3) for v in allmx), "size", tuple(round(v, 3) for v in allmx - allmn))

    # ---------------- export
    bpy.ops.object.select_all(action='DESELECT')
    for o in [root] + meshes + att: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             path_mode='COPY', embed_textures=True, mesh_smooth_type='FACE')
    print("Exported", OUT_FBX)
    return pivot

# ---------------------------------------------------------------- renders
def render_views():
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'TEXTURE'
    sc.display.shading.show_shadows = True
    sc.display.shading.show_cavity = True
    sc.render.resolution_x = 1280; sc.render.resolution_y = 720
    sc.world = sc.world or bpy.data.worlds.new("W")
    cam = link(bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam")))
    cam.data.lens = 40
    sc.camera = cam
    os.makedirs(RENDER_DIR, exist_ok=True)
    views = {"player_34front": ((-7.5, -11.0, 4.5), (0, -2.8, 0.6)),
             "player_side": ((13.5, -2.6, 1.6), (0, -2.6, 0.5)),
             "player_rear_chase": ((0, 8.5, 4.2), (0, -2.5, 0.4)),
             "player_santa_close": ((-3.2, -3.8, 2.4), (0, 0, 0.6))}
    for name, (loc, tgt) in views.items():
        cam.location = loc
        cam.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(RENDER_DIR, name + ".png")
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)

def verify():
    reset()
    bpy.ops.import_scene.fbx(filepath=OUT_FBX)
    print("=== VERIFY re-import of", OUT_FBX)
    for o in sorted(bpy.data.objects, key=lambda o: o.name):
        if o.type == 'MESH':
            mn, mx = world_bbox(o); d = mx - mn
        else:
            d = Vector((0, 0, 0))
        p = o.matrix_world.translation
        print("VER %-20s %-6s parent=%-14s pos=(%.3f, %.3f, %.3f) dims=(%.3f, %.3f, %.3f) %s" % (
            o.name, o.type, o.parent.name if o.parent else '-', p.x, p.y, p.z, d.x, d.y, d.z,
            ("tris=%d mats=%s" % (tris(o), [m.name for m in o.data.materials])) if o.type == 'MESH' else ''))
    for im in bpy.data.images: print("VER IMG", im.name, tuple(im.size), im.filepath)
    if DO_RENDER:
        global RENDER_DIR
        RENDER_DIR = os.path.join(RENDER_DIR, "reimport"); render_views()

build()
if DO_RENDER: render_views()
if DO_VERIFY: verify()
