"""Background studio and round-trip checks. Run with blender -b -P .../mpfb_qa.py."""

import bpy, os, json, math
from mathutils import Vector
from pathlib import Path

Q = Path("/tmp/shuihu_char_qa")
Q.mkdir(exist_ok=True)
assets = Path(__file__).resolve().parents[1]
quick = os.getenv("FAST")


def load(names, fmt="blend"):
    assert bpy.app.background
    bpy.ops.wm.read_homefile(use_empty=True)
    rigs = []
    for name in names:
        if fmt == "blend":
            with bpy.data.libraries.load(str(assets / "blend" / (name + "_mpfb.blend"))) as (a, b):
                b.objects = a.objects
            for o in b.objects:
                bpy.context.collection.objects.link(o)
        else:
            f = str(assets / "exports/mpfb_preview" / (name + "." + fmt))
            if fmt == "glb":
                bpy.ops.import_scene.gltf(filepath=f)
            else:
                bpy.ops.import_scene.fbx(filepath=f)
        bpy.context.view_layer.update()
        r = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE" and o not in rigs)
        rigs.append(r)
        meshes = [o for o in r.children_recursive if o.type == "MESH"]
        zs = [(o.matrix_world @ v.co).z for o in meshes for v in o.data.vertices]
        bad = sum(
            abs(sum(g.weight for g in v.groups) - 1) > 0.0001 for o in meshes for v in o.data.vertices
        )
        mats = set(m for o in meshes for m in o.data.materials)
        images = set(
            n.image
            for m in mats
            if m.node_tree
            for n in m.node_tree.nodes
            if n.type == "TEX_IMAGE" and n.image
        )
        data = dict(
            verts=sum(len(o.data.vertices) for o in meshes),
            tris=sum(len(o.data.loop_triangles) for o in meshes),
            bones=len(r.data.bones),
            height=max(zs) - min(zs),
            min_z=min(zs),
            bad_weights=bad,
            materials=len(mats),
            maps=len(images),
            missing=[i.name for i in images if not i.size[0]],
            socket=[o.name for o in r.children_recursive if "Socket" in o.name],
            dimensions=sorted(set(i.size[0] for i in images)),
        )
        print("METRICS", name, fmt, data, flush=True)
        (Q / (name + "_" + fmt + ".json")).write_text(json.dumps(data, indent=2))
        assert data["bones"] == 64 and bad == 0 and not data["missing"]
        assert abs(data["height"] - (1.8 if name == "wusong" else 2.08)) < 1e-4 and abs(min(zs)) < 1e-4
        assert 20000 <= data["tris"] <= 50000 and data["dimensions"] == (
            [1024, 2048] if fmt == "blend" else [512, 1024]
        )
        if fmt in ("glb", "fbx"):
            assert 9 <= data["maps"] < (24 if name == "wusong" else 21)
            assert Path(f).stat().st_size <= (8000000 if fmt == "glb" else 15000000)
            for m in mats:
                if not any(n.type == "TEX_IMAGE" for n in m.node_tree.nodes):
                    continue
                bs = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
                for key in ("Base Color", "Normal", "Roughness"):
                    assert bs.inputs[key].is_linked, (m.name, key, fmt)
        else:
            assert data["maps"] == (24 if name == "wusong" else 21)
        if name == "wusong":
            assert "Socket_HipGourd" in data["socket"]
    return rigs


def studio():
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 3 if quick else 8
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 3
    sc.world = bpy.data.worlds.new("Dusk")
    sc.world.color = (0.29, 0.27, 0.25)
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, -0.002))
    m = bpy.data.materials.new("Ground")
    m.diffuse_color = (0.205, 0.188, 0.168, 1)
    bpy.context.object.data.materials.append(m)
    for loc, power, size, c in [
        ((-2, -3, 3.6), 320, 2.4, (1, 0.87, 0.73)),
        ((2, -2, 2), 110, 1.8, (0.76, 0.84, 1)),
        ((1, 2, 3.1), 390, 1.5, (1, 0.89, 0.74)),
    ]:
        bpy.ops.object.light_add(type="AREA", location=loc)
        l = bpy.context.object
        l.data.energy = power
        l.data.size = size
        l.data.color = c
        l.rotation_euler = (Vector((0, 0, 1.15)) - l.location).to_track_quat("-Z", "Y").to_euler()
    bpy.ops.object.camera_add()
    sc.camera = bpy.context.object
    return sc


def render(sc, label, target, span, angle=0, pair=False):
    cam = sc.camera
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = span
    d = Vector((math.sin(angle), -math.cos(angle), 0.037 if "face" not in label else 0.004))
    cam.location = Vector(target) + d * 5
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    sc.render.resolution_x = 1920 if pair else 1200
    sc.render.resolution_y = 1440 if pair else 1500
    sc.render.resolution_percentage = 42 if quick else 100
    sc.render.filepath = str(Q / (label + ".png"))
    bpy.ops.render.render(write_still=True)


names = ["wusong", "jiangmenshen"]


def singles():
    for n in names:
        r = load([n])[0]
        sc = studio()
        eye = r.matrix_world @ r.data.bones["mixamorig:LeftEye"].head_local
        h = 1.8 if n == "wusong" else 2.08
        for key, a in [
            ("front", 0),
            ("face", 0.12),
            ("34", 0.69),
            ("side", math.pi / 2),
            ("back", math.pi),
        ]:
            if quick and key == "front":
                continue
            if key == "face":
                render(sc, n + "_" + key, (0, 0.068, eye.z - 0.012), 0.413, a)
            else:
                render(sc, n + "_" + key, (0, 0.08, h * 0.5), h * 1.11, a)


singles()


def guard(r, side):
    def bone(k):
        return r.pose.bones["mixamorig:" + k]

    def turn(k, q):
        b = bone(k)
        mat = b.matrix.copy()
        rot = q.to_matrix().to_4x4() @ mat
        rot.translation = mat.translation
        b.matrix = rot
        bpy.context.view_layer.update()

    def aim(k, v):
        b = bone(k)
        turn(k, (b.tail - b.head).rotation_difference(Vector(v)))

    for s, p in [(1, "Left"), (-1, "Right")]:
        lead = s == side
        aim(p + "UpLeg", (s * 0.21, -0.44 if lead else 0.16, -1))
        aim(p + "Leg", (s * 0.11, 0.04 if lead else 0.42, -1))
        # Keep soles level when the lower leg swings.
        foot = bone(p + "Foot")
        mat = foot.bone.matrix_local.copy()
        mat.translation = foot.head
        foot.matrix = mat
        bpy.context.view_layer.update()
        aim(p + "Arm", (s * 0.36, -0.88 if lead else -0.4, -0.54 if lead else -0.9))
        aim(p + "ForeArm", (-s * 0.46, -0.85 if lead else -0.42, 0.78 if lead else 1.1))
        hand = p + "Hand"
        palm = bone(hand + "Middle1").head - bone(hand).head
        fore = bone(p + "ForeArm")
        turn(hand, palm.rotation_difference(fore.tail - fore.head))
        axis = (bone(hand + "Index1").head - bone(hand + "Pinky1").head).normalized()
        direction = (bone(hand + "Middle1").head - bone(hand).head).normalized()
        if s > 0:
            axis = -axis
        inward = axis.cross(direction).normalized()
        for finger in ("Index", "Middle", "Ring", "Pinky"):
            for j, deg in enumerate((82, 162, 226)):
                rad = math.radians(deg)
                aim(hand + finger + str(j + 1), direction * math.cos(rad) + inward * math.sin(rad))
        thumb = bone(hand + "Thumb1")
        turn(
            hand + "Thumb1",
            (thumb.tail - thumb.head).rotation_difference(
                (bone(hand + "Index2").head - thumb.head).normalized()
            ),
        )
        for j in range(2):
            aim(
                hand + "Thumb" + str(j + 2),
                bone(hand + "Middle2").head - bone(hand + "Thumb" + str(j + 2)).head,
            )
    dg = bpy.context.evaluated_depsgraph_get()
    z = min(
        (o.matrix_world @ v.co).z
        for o in r.children_recursive
        if o.type == "MESH"
        for v in o.evaluated_get(dg).data.vertices
    )
    r.location.z -= z
    bpy.context.view_layer.update()


for fmt in ("blend", "glb", "fbx"):
    rigs = load(names, fmt)
    if fmt == "fbx":
        continue
    for i, r in enumerate(rigs):
        r.location.x += -0.752 if i == 0 else 0.695
    sc = studio()
    render(sc, "pair_lineup" if fmt == "blend" else "glb_reimport_check", (0, 0.08, 1.04), 3.08, 0, True)
    if fmt == "glb":
        for i, r in enumerate(rigs):
            eye = r.matrix_world @ r.data.bones["mixamorig:LeftEye"].head_local
            x = r.location.x
            r.location.x = 0
            render(sc, names[i] + "_glb_face", (0, 0.068, eye.z - 0.012), 0.413, 0.12)
            r.location.x = x
    if fmt == "blend":
        for i, r in enumerate(rigs):
            guard(r, 1 if not i else -1)
            r.rotation_euler.z = (1 if not i else -1) * 0.44
            r.location.x += 0.16 if not i else -0.16
        render(sc, "pair_posed", (0, 0, 1.01), 2.99, 0.04, True)

        render(sc, "pair_posed_back", (0, 0, 1.01), 2.99, math.pi, True)
