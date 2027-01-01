"""Run blender -b --python-exit-code 1 -P blender-assets/scripts/build_mpfb_characters.py"""

from __future__ import annotations

import math
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

from bl_ext.user_default.mpfb.services.humanservice import HumanService
from bl_ext.user_default.mpfb.services.locationservice import LocationService
from bl_ext.user_default.mpfb.services.targetservice import TargetService

SCRIPT_DIR = Path(__file__).resolve().parent
PROJECT_ROOT = SCRIPT_DIR.parent.parent
OUT_BLEND_DIR = PROJECT_ROOT / "blender-assets" / "blend"

import numpy as np
import sys
from math import sin, cos, pi, exp, sqrt

OUT = PROJECT_ROOT / "blender-assets/exports/mpfb_preview"
TEX = PROJECT_ROOT / "blender-assets/textures/characters"
baked = set()


def _reset_scene():
    assert bpy.app.background, "Use background Blender only"
    bpy.ops.wm.read_homefile(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0


def _strip_helpers_and_finalize_scale(
    rig: bpy.types.Object, body: bpy.types.Object, target_h: float
) -> tuple[Vector, Vector]:
    """Remove helper geometry, scale cleanly to target_h, ground Z=0, return (mins, maxs)."""
    # Bake all MPFB2 morph shape keys straight into base mesh so v.co == evaluated world position 100%!
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = body
    body.select_set(True)
    if body.data.shape_keys is not None:
        bpy.ops.object.shape_key_remove(all=True, apply_mix=True)

    # Clear helper geometry while still matching exact bone rest frame
    for mod in list(body.modifiers):
        if mod.type == "MASK":
            body.modifiers.remove(mod)

    bpy.ops.object.mode_set(mode="EDIT")
    bm = bmesh.from_edit_mesh(body.data)
    dlayer = bm.verts.layers.deform.active
    helper_idxs = {
        body.vertex_groups[g].index for g in ("HelperGeometry", "JointCubes") if g in body.vertex_groups
    }
    if dlayer is not None and helper_idxs:
        to_del = [v for v in bm.verts if any(i in v[dlayer] for i in helper_idxs)]
        if to_del:
            bmesh.ops.delete(bm, geom=to_del, context="VERTS")
    bmesh.update_edit_mesh(body.data)
    bpy.ops.object.mode_set(mode="OBJECT")

    for p in body.data.polygons:
        p.use_smooth = True

    # Measure TRUE evaluated height (including Armature rest pose!)
    dg = bpy.context.evaluated_depsgraph_get()
    eb = body.evaluated_get(dg)
    em = eb.to_mesh()
    ezs = [(eb.matrix_world @ v.co).z for v in em.vertices]
    eb.to_mesh_clear()
    cur_h = max(ezs) - min(ezs)
    ratio = target_h / max(cur_h, 1e-5)
    rig.scale = (ratio, ratio, ratio)
    bpy.context.view_layer.update()

    # Apply scale cleanly to rig & body (unit scale 1.0 everywhere)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bpy.context.view_layer.update()

    # Ground precisely to Z=0 and center X/Y using TRUE evaluated depsgraph bounds
    dg = bpy.context.evaluated_depsgraph_get()
    eb = body.evaluated_get(dg)
    em = eb.to_mesh()
    pts = [eb.matrix_world @ v.co for v in em.vertices]
    eb.to_mesh_clear()
    mins = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    maxs = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    shift = Vector((-(mins.x + maxs.x) * 0.5, -(mins.y + maxs.y) * 0.5, -mins.z))
    rig.location += shift
    bpy.context.view_layer.update()

    # Align raw body vertex coords with rig world transform by baking Rig location=0? No, just re-read evaluated bounds!
    dg = bpy.context.evaluated_depsgraph_get()
    eb = body.evaluated_get(dg)
    em = eb.to_mesh()
    pts = [eb.matrix_world @ v.co for v in em.vertices]
    eb.to_mesh_clear()
    mins = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    maxs = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mins, maxs


def _build_character(is_wusong: bool) -> dict[str, object]:
    _reset_scene()
    name = "wusong" if is_wusong else "jiangmenshen"
    target_h = 1.80 if is_wusong else 2.08

    macro = TargetService.get_default_macro_info_dict()
    if is_wusong:
        macro.update(
            {
                "gender": 1.0,
                "age": 0.54,
                "muscle": 0.88,
                "weight": 0.35,
                "height": 0.62,
                "proportions": 0.72,
                "race": {"asian": 0.92, "caucasian": 0.06, "african": 0.02},
            }
        )
    else:
        macro.update(
            {
                "gender": 1.0,
                "age": 0.62,
                "muscle": 1.0,
                "weight": 0.78,
                "height": 0.96,
                "proportions": 0.80,
                "race": {"asian": 0.88, "caucasian": 0.08, "african": 0.04},
            }
        )

    body = HumanService.create_human(
        mask_helpers=True,
        detailed_helpers=True,
        extra_vertex_groups=True,
        feet_on_ground=False,
        scale=0.1,
        macro_detail_dict=macro,
    )
    body.name = f"{name}_Body"

    td = Path(LocationService.get_mpfb_data()) / "targets"
    targets = (
        [
            ("chin/chin-bones-incr.target.gz", 0.55),
            ("cheek/l-cheek-bones-incr.target.gz", 0.35),
            ("cheek/r-cheek-bones-incr.target.gz", 0.35),
            ("eyebrows/eyebrows-angle-down.target.gz", 0.50),
            ("arms/l-lowerarm-muscle-incr.target.gz", 0.70),
            ("arms/r-lowerarm-muscle-incr.target.gz", 0.70),
            ("stomach/stomach-tone-incr.target.gz", 0.85),
        ]
        if is_wusong
        else [
            ("chin/chin-bones-incr.target.gz", 0.90),
            ("head/head-age-incr.target.gz", 0.40),
            ("eyebrows/eyebrows-angle-down.target.gz", 0.90),
            ("arms/l-lowerarm-muscle-incr.target.gz", 0.95),
            ("arms/r-lowerarm-muscle-incr.target.gz", 0.95),
            ("legs/l-lowerleg-muscle-incr.target.gz", 0.80),
            ("legs/r-lowerleg-muscle-incr.target.gz", 0.80),
        ]
    )
    targets += [
        ("nose/nose-scale-depth-incr.target.gz", 0.58),
        ("head/head-square.target.gz", 0.25 if is_wusong else 0.45),
        ("mouth/mouth-scale-horiz-incr.target.gz", 0.46),
        ("mouth/mouth-angles-down.target.gz", 0.24 if is_wusong else 0.52),
        ("chin/chin-prominent-incr.target.gz", 0.28),
        ("eyes/l-eye-bag-incr.target.gz", 0.45),
        ("eyes/r-eye-bag-incr.target.gz", 0.45),
    ]
    for rel, w in targets:
        fp = td / rel
        if fp.exists():
            TargetService.load_target(body, str(fp), weight=w)
    body.data.update()

    bpy.context.view_layer.objects.active = body
    bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
    bpy.context.view_layer.update()
    rig = HumanService.add_builtin_rig(body, "mixamo_unity", import_weights=True)
    rig.name = f"{name}_Rig"

    mins, maxs = _strip_helpers_and_finalize_scale(rig, body, target_h)

    global R, B, W, H, M, head, hips
    R, B, W, H, M = rig, body, is_wusong, target_h, {}
    head = "Head"
    hips = "Hips"
    if not W:
        # Broaden mandible, traps and pectorals. Expand each arm about its own axis.
        for v in B.data.vertices:
            p = B.matrix_world @ v.co
            x, y, z = p
            a = abs(x)

            def bell(k):
                return exp(-k * k)

            v.co.x += x * 0.109 * bell((z - 1.861) / 0.057) * bell((y - 0.04) / 0.1)
            if a < 0.26:
                v.co.x += x * 0.105 * bell((z - 1.55) / 0.24) * bell(a / 0.225)
                v.co.y += (y - 0.135) * 0.175 * bell((z - 1.49) / 0.23)
                v.co.z += 0.035 * bell((z - 1.756) / 0.061) * bell((a - 0.111) / 0.063)
            if a > 0.22:
                s = "Left" if x > 0 else "Right"
                for k, j in [("Arm", "ForeArm"), ("ForeArm", "Hand")]:
                    A, D = joint(s + k), joint(s + j) - joint(s + k)
                    t = (p - A).dot(D) / D.length_squared
                    if 0 < t < 1:
                        off = p - A - D * t
                        if off.length < 0.123:
                            v.co += off * (0.24 * sin(pi * t) ** 0.65)
        B.data.update()
    material("Dermis", (161, 108, 78) if W else (155, 101, 74), 0.68, body=B)
    B.data.materials.clear()
    B.data.materials.append(M["Dermis"])
    for key, color in dict(
        Linen=(181, 161, 133) if W else (52, 54, 59),
        Edge=(146, 126, 100) if W else (68, 65, 62),
        Pants=(58, 62, 64) if W else (61, 49, 42),
        Binding=(97, 81, 65),
        Hide=(62, 40, 29),
        Sash=(118, 40, 29),
        Wine=(136, 74, 30),
    ).items():
        if key == "Wine" and not W:
            continue
        material(key, color, 0.49 if key in ("Hide", "Wine") else 0.86)
    for k, c in dict(
        Brass=(0.42, 0.217, 0.065),
        Ink=(0.008, 0.005, 0.004),
        Lock=(0.019, 0.011, 0.008),
        Iris=(0.033, 0.014, 0.006),
        Pupil=(0.003, 0.002, 0.002),
        Ivory=(0.35, 0.296, 0.241),
        Glint=(0.9, 0.84, 0.7),
    ).items():
        material(k, c, 0.37 if k in ("Iris", "Brass") else 0.62, flat=True)
    costume()
    portrait()
    finish(name)


def joint(k):
    return R.matrix_world @ R.data.bones["mixamorig:" + k].head_local


def material(key, color, rough, body=None, flat=False):
    prefix = ("wu_" if W else "jiang_") + key
    mat = M[key] = bpy.data.materials.new(prefix)
    mat.use_nodes = True
    nt = mat.node_tree
    bs = nt.nodes.get("Principled BSDF")
    bs.inputs["Roughness"].default_value = rough
    bs.inputs["Metallic"].default_value = 0.72 if key == "Brass" else 0
    if flat:
        bs.inputs["Base Color"].default_value = (*color, 1)
        return
    if key not in ("Dermis", "Edge", "Linen", "Pants"):
        prefix = key
    if prefix not in baked:
        bake(TEX, prefix, color, rough, body, W)
        baked.add(prefix)
    for i, (suffix, socket) in enumerate(
        [("BaseColor", "Base Color"), ("Roughness", "Roughness"), ("Normal", "Normal")]
    ):
        node = nt.nodes.new("ShaderNodeTexImage")
        node.location = (-850, 480 - i * 390)
        node.image = bpy.data.images.load(str(TEX / (prefix + "_" + suffix + ".png")), check_existing=True)
        if i:
            node.image.colorspace_settings.name = "Non-Color"
        if i == 2:
            bump = nt.nodes.new("ShaderNodeNormalMap")
            bump.location = (-480, -300)
            nt.links.new(node.outputs[0], bump.inputs["Color"])
            node = bump
        nt.links.new(node.outputs[0], bs.inputs[socket])


def mix(a, b, t):
    t = min(1, max(0, t))
    return {a: 1 - t, b: t}


def spine(p):
    z = p[2]
    for a, b in [("Hips", "Spine"), ("Spine", "Spine1"), ("Spine1", "Spine2")]:
        if z <= joint(b).z:
            return mix(a, b, (z - joint(a).z) / (joint(b).z - joint(a).z))
    return "Spine2"


def grid(label, rows, mat, bind, loop=True, flip=False, repeats=(1, 1), cap=False):
    m, n = len(rows), len(rows[0])
    faces = []
    uv = []
    for j in range(m - 1):
        for i in range(n if loop else n - 1):
            a = j * n + i
            b = j * n + (i + 1) % n
            f = (a, b, b + n, a + n)
            t = [
                (x * repeats[0] / (n if loop else n - 1), y * repeats[1] / (m - 1))
                for x, y in [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            ]
            faces.append(f[::-1] if flip else f)
            uv.extend(t[::-1] if flip else t)
    if cap:
        for j in (0, m - 1):
            f = list(range(j * n, j * n + n))
            if (j == 0) != flip:
                f.reverse()
            faces.append(f)
            uv.extend([(0.5 + 0.48 * sin(i * 2 * pi / n), 0.5 + 0.48 * cos(i * 2 * pi / n)) for i in f])
    mesh = bpy.data.meshes.new(label)
    pts = [Vector(p) for row in rows for p in row]
    mesh.from_pydata([p - R.location for p in pts], [], faces)
    layer = mesh.uv_layers.new()
    layer.data.foreach_set("uv", np.array(uv, "f").ravel())
    mesh.materials.append(M[mat])
    for f in mesh.polygons:
        f.use_smooth = len(f.vertices) == 4
    o = bpy.data.objects.new(label, mesh)
    bpy.context.collection.objects.link(o)
    o.parent = R
    for i, p in enumerate(pts):
        w = bind(p) if callable(bind) else bind
        if isinstance(w, str):
            w = {w: 1}
        for k, v in w.items():
            if v > 0:
                key = "mixamorig:" + k
                (o.vertex_groups.get(key) or o.vertex_groups.new(name=key)).add([i], v, "REPLACE")
    o.modifiers.new("Skin", "ARMATURE").object = R
    return o


def angles(n):
    return [i * 2 * pi / n for i in range(n)]


def tube(label, path, r, mat, bind, n=6):
    pts = list(map(Vector, path))
    rows = []
    u = None
    for i, p in enumerate(pts):
        d = (pts[min(len(pts) - 1, i + 1)] - pts[max(0, i - 1)]).normalized()
        if u is None:
            u = d.orthogonal().normalized()
        v = d.cross(u).normalized()
        u = v.cross(d)
        rad = r[i] if isinstance(r, list) else r
        rows.append([p + float(rad) * (u * cos(a) + v * sin(a)) for a in angles(n)])
    return grid(label, rows, mat, bind, cap=True)


def oval(label, c, r, mat, bind, n=12, m=7):
    x, y, z = c
    w, d, h = r
    return grid(
        label,
        [
            [(x + w * cos(t) * sin(a), y - d * cos(t) * cos(a), z + h * sin(t)) for a in angles(n)]
            for t in np.linspace(-1.51, 1.51, m)
        ],
        mat,
        bind,
        cap=True,
    )


def costume():
    # All tailoring dimensions below in metres in neutral A pose.
    K = 1 if W else 1.166
    Y = 0.119 if W else 0.136
    waist = 1.095 if W else 1.292
    for sign, side in [(1, "Left"), (-1, "Right")]:
        thigh, shin, foot = [side + k for k in ("UpLeg", "Leg", "Foot")]
        A, J, F = map(joint, (thigh, shin, foot))

        def leg(p):
            z = p[2]
            if z > A.z - 0.06:
                return mix(thigh, hips, (z - A.z + 0.06) / 0.13)
            if z > J.z - 0.105:
                return mix(shin, thigh, (z - J.z + 0.105) / 0.21)
            return mix(foot, shin, (z - F.z + 0.04) / 0.09)

        def legpos(z):
            return (
                J + (A - J) * ((z - J.z) / (A.z - J.z))
                if z > J.z
                else F + (J - F) * ((z - F.z) / (J.z - F.z))
            )

        def legrow(z, w, d, phase, n=20):
            p = legpos(z * K)
            return [
                (
                    p.x + K * (w + 0.005 * sin(7 * a + phase)) * sin(a),
                    p.y - K * (d + 0.006 * cos(6 * a + phase)) * cos(a),
                    p.z + 0.008 * K * sin(3 * a + phase),
                )
                for a in angles(n)
            ]

        rows = []
        for i, (z, w, d) in enumerate(
            [
                (0.385, 0.062, 0.066),
                (0.414, 0.074, 0.074),
                (0.438, 0.091, 0.096),
                (0.456, 0.099, 0.102),
                (0.472, 0.089, 0.09),
                (0.497, 0.101, 0.1),
                (0.521, 0.095, 0.097),
                (0.55, 0.105, 0.102),
                (0.62, 0.102, 0.11),
                (0.716, 0.111, 0.118),
                (0.806, 0.119, 0.122),
                (0.91, 0.101, 0.105),
                (0.98, 0.079, 0.091),
                (1.047, 0.071, 0.08),
            ]
        ):
            rows.append(legrow(z, w, d, i * 0.67))
        grid("Gathered trousers", rows, "Pants", leg, repeats=(2, 2))
        grid(
            "Calf cloth",
            [
                legrow(z, w, w * 1.07, i * 0.23, 16)
                for i, (z, w) in enumerate(
                    [
                        (0.05, 0.061),
                        (0.12, 0.061),
                        (0.19, 0.057),
                        (0.29, 0.071),
                        (0.355, 0.08),
                        (0.402, 0.079),
                        (0.432, 0.084),
                    ]
                )
            ],
            "Binding",
            leg,
        )
        for direction in (1, -1):
            points = []
            for i in range(67):
                a = direction * i * 2 * pi / 14
                z = 0.097 + i * 0.00499
                p = legpos(z * K)
                r = K * (0.005 if direction == 1 else 0) + K * np.interp(
                    z, [0.09, 0.18, 0.33, 0.426], [0.066, 0.063, 0.085, 0.089]
                )
                points.append(p + Vector((r * sin(a), -1.07 * r * cos(a), 0)))
            tube("Puttee ties", points, 0.005 * K, "Hide" if direction < 0 else "Binding", leg, 4)

        def shoe(z, w, l, y):
            return [
                (F.x + K * w * sin(a) * (1 + 0.11 * cos(a)), F.y + K * (y - l * cos(a)), K * z)
                for a in angles(20)
            ]

        grid(
            "Stacked sole",
            [
                shoe(z, w, l, -0.057)
                for z, w, l in [
                    (0, 0.069, 0.148),
                    (0.008, 0.076, 0.157),
                    (0.026, 0.075, 0.156),
                    (0.032, 0.072, 0.154),
                ]
            ],
            "Hide",
            foot,
            cap=True,
        )
        grid(
            "Cloth shoe",
            [
                shoe(*row)
                for row in [
                    (0.024, 0.073, 0.154, -0.057),
                    (0.046, 0.074, 0.15, -0.058),
                    (0.064, 0.068, 0.145, -0.058),
                    (0.079, 0.061, 0.116, -0.035),
                    (0.104, 0.058, 0.078, -0.007),
                    (0.132, 0.056, 0.062, 0),
                ]
            ],
            "Binding",
            foot,
        )
        for j in range(3):
            for s in (-1, 1):
                tube(
                    "Cross lacing",
                    [
                        (
                            F.x + K * 0.059 * t,
                            F.y + K * (-0.141 + 0.036 * j + s * t * 0.032),
                            K * (0.086 + 0.013 * j - 0.039 * t * t + 0.009 * s * t),
                        )
                        for t in np.linspace(-1, 1, 8)
                    ],
                    0.005 * K,
                    "Hide",
                    foot,
                    6,
                )
        upper, lower, hand = [side + k for k in ("Arm", "ForeArm", "Hand")]
        A, E, F = map(joint, (upper, lower, hand))

        def arm(p):
            d = (p - E).dot((F - A).normalized())
            if d < -0.175:
                return mix(upper, "Spine2", (-d - 0.175) / 0.147)
            return mix(upper, lower, (d + 0.075) / 0.15)

        def sleeve(t, r):
            p = E + (E - A) * t if t < 0 else E + (F - E) * t
            d = (E - A).normalized().lerp((F - E).normalized(), max(0, min(1, 0.5 + t * 2))).normalized()
            u = Vector((0, -1, 0)).cross(d).normalized()
            v = d.cross(u)
            return [
                p
                + (r + 0.004 * sin(7 * a + 4 * t)) * (u * cos(a) + v * sin(a))
                + 0.006 * sin(a * 3 + t) * d
                for a in angles(18)
            ]

        if W:
            grid(
                "Rolled linen sleeve",
                [
                    sleeve(t, r)
                    for t, r in [
                        (-1.23, 0.039),
                        (-1.08, 0.067),
                        (-1, 0.083),
                        (-0.8, 0.102),
                        (-0.58, 0.096),
                        (-0.4, 0.09),
                        (-0.3, 0.102),
                        (-0.23, 0.089),
                        (-0.15, 0.098),
                        (-0.08, 0.086),
                        (0.04, 0.09),
                        (0.12, 0.082),
                        (0.17, 0.084),
                        (0.22, 0.076),
                    ]
                ],
                "Linen",
                arm,
            )
            grid(
                "Turnback",
                [
                    sleeve(t, r)
                    for t, r in [
                        (0.04, 0.092),
                        (0.08, 0.099),
                        (0.145, 0.093),
                        (0.17, 0.097),
                        (0.212, 0.092),
                        (0.24, 0.081),
                        (0.231, 0.037),
                    ]
                ],
                "Edge",
                arm,
            )
            grid(
                "Wrist wrap",
                [
                    sleeve(t, r)
                    for t, r in [(0.46, 0.048), (0.52, 0.05), (0.72, 0.042), (0.91, 0.036), (0.99, 0.034)]
                ],
                "Hide",
                lower,
            )
            for s in (-1, 1):
                path = []
                for i in range(51):
                    t = 0.47 + i * 0.01
                    path.append(sleeve(t, 0.054 - 0.035 * (t - 0.47))[s * i % 18])
                tube("Crossed wrist cords", path, 0.006, "Binding", lower, 4)
    grid(
        "Trouser seat",
        [
            [(K * w * sin(a), Y - K * d * cos(a), K * z) for a in angles(28)]
            for z, w, d in [
                (0.884, 0.145, 0.105),
                (0.938, 0.181, 0.113),
                (1.023, 0.177, 0.128),
                (1.082, 0.163, 0.121),
            ]
        ],
        "Pants",
        hips,
    )
    torso(K, Y, waist)


def torso(K, Y, Z):
    # Continuous panel from one front edge around back to opposite facing.
    def coat(p):
        t = max(0, min(0.69, (1.031 - p.z / K) * 3.45))
        if t:
            side = "Left" if p.x > 0 else "Right"
            return mix(hips, side + "UpLeg", t * min(1, abs(p.x) / 0.08))
        return spine(p)

    rows = []
    left = []
    right = []
    stations = [
        (0.81, 0.236, 0.165, 0.17),
        (0.84, 0.235, 0.164, 0.17),
        (0.93, 0.221, 0.158, 0.165),
        (1.014, 0.199, 0.14, 0.135),
        (1.05, 0.177, 0.125, 0.32),
        (1.12, 0.173, 0.122, 0.34),
        (1.145, 0.18, 0.13, 0.42),
        (1.165, 0.19, 0.139, 0.48),
        (1.22, 0.178, 0.132, 0.54),
        (1.29, 0.188, 0.144, 0.57),
        (1.35, 0.203, 0.15, 0.58),
        (1.411, 0.217, 0.143, 0.56),
        (1.462, 0.22, 0.119, 0.50),
        (1.498, 0.201, 0.086, 0.43),
        (1.531, 0.139, 0.066, 0.58),
        (1.548, 0.086, 0.062, 0.9),
    ]
    levels = []
    for low, high in zip(stations, stations[1:]):
        levels.extend([low, tuple((a + b) * 0.5 for a, b in zip(low, high))])
    for i, (z, w, d, gap) in enumerate(levels + [stations[-1]]):
        if W:
            gap = max(0, (z - 1.308) * 2.39)
        row = []
        for a in np.linspace(gap, 2 * pi - gap, 57):
            f = 0.007 * sin(a * 13 + z * 5) + 0.004 * cos(a * 23 - z * 11) + 0.004 * sin(9 * a + z * 22)
            # Bias folds radiating from belt tension, broken up at the side seams.
            if z > 1.128:
                f += 0.009 * sin(17 * a + 32 * z + sin(a * 3)) * exp(-(((z - 1.182) / 0.087) ** 2))
                f += 0.006 * cos(24 * a - 7 * z) * exp(-(((z - 1.38) / 0.16) ** 2))
            else:
                f += 0.005 * sin(16 * a + 6 * z)
            if 1.04 < z < 1.145:
                f *= 0.26
            x = (w + f) * sin(a)
            y = Y / K - (d + f) * cos(a)
            if W and gap == 0 and a > 6.28:
                x = 0
            if z < 1.04:
                w0, d0, q = (
                    np.interp(z, [0.81, 0.84, 0.93, 1.014, 1.04], [0.262, 0.259, 0.24, 0.203, 0.174]),
                    np.interp(z, [0.81, 0.84, 0.93, 1.014, 1.04], [0.181, 0.18, 0.164, 0.144, 0.126]),
                    0.56,
                )
                x = (w0 + f) * math.copysign(abs(sin(a)) ** q, sin(a))
                y = Y / K - (d0 + f) * math.copysign(abs(cos(a)) ** q, cos(a)) + 0.016 * (1.04 - z) / 0.23
            if not W and 1.15 < z <= 1.29:
                y -= (0.031 + 0.038 * sin(a) ** 2) * max(0, cos(a)) * min(1, (z - 1.15) / 0.134)
            if not W and z >= 1.29:
                y += 0.031 * max(0, -cos(a))
            zz = (
                z
                + 0.032 * abs(sin(a)) ** 160 * max(0, (0.9 - z) / 0.09)
                + 0.006 * sin(5 * a + 8 * z)
                + 0.003 * sin(12 * a)
            )
            if z > 1.46:
                zz -= 0.025 * sin(a) ** 2
            if z > 1.44:
                blend = min(1, (z - 1.44) / 0.06)
                zz += blend * (0.021 if W else 0.026)
                if not W:
                    x *= 1 + 0.055 * blend
            if not W and z > 1.29:
                y -= (
                    0.031 * max(0, cos(a))
                    + 0.013 * exp(-(((z - 1.33) / 0.13) ** 2)) * max(0, sin(a) ** 2) * max(0, cos(a)) * 3
                )
            row.append(Vector((x * K, y * K, zz * K)))
        rows.append(row)
        left.append(row[0])
        right.append(row[-1])
    rows_hem = rows[0]
    grid("Cross collar" if W else "Open coat", rows, "Linen", coat, False, repeats=(3, 2))
    for sign, path in [(1, left), (-1, right)]:
        if W:
            path = path[18:]
            if sign < 0:
                path = [
                    Vector((0.143, 0.017, 1.141)),
                    Vector((0.118, -0.004, 1.16)),
                    Vector((0.067, -0.026, 1.222)),
                ] + path
        border = []
        for i, p in enumerate(path):
            q = p.copy()
            q.y -= 0.006 * K
            if W and sign < 0:
                q.y -= 0.009
            if W and sign > 0 and i == 0:
                q.x = -0.008
            border.append(
                [
                    q + Vector((sign * K * t, -0.005 * K * sin(t * 86), 0.001))
                    for t in [-0.006, 0, 0.018, 0.034]
                ]
            )
        grid("Bound lapel", border, "Edge", coat, False, sign < 0)
        tube("Lapel welt", [a[0] for a in border], 0.005 * K, "Linen", coat, 6)
        if not W:
            # Split armhole into front and back flanges and join at shoulder.
            panel = []
            for t in np.linspace(-1.71, 1.74, 15):
                panel.append(
                    [
                        Vector(
                            (
                                sign * K * (0.123 - 0.066 * cos(t) + u * (0.063 + 0.091 * cos(t))),
                                Y + K * (0.124 - 0.045 * u) * sin(t) + 0.014 + 0.015 * max(0, sin(t)),
                                K * (1.359 + (0.237 - 0.069 * u) * cos(t) + 0.004 * sin(21 * u + t)),
                            )
                        )
                        for u in np.linspace(0, 1, 9)
                    ]
                )
            grid("Shoulder yoke", panel, "Linen", spine, False, sign < 0)
            tube("Frayed edge", [r[-1] for r in panel], 0.006, "Edge", spine)
            for i, r in enumerate(panel[1:-1]):
                tube(
                    "Raw thread",
                    [r[-1], r[-1] + Vector((0.011 * sign, 0.006 * sin(i), -0.013 - 0.008 * sin(i)))],
                    [0.003, 0.0006],
                    "Edge",
                    spine,
                    4,
                )
    if not W:
        # Back yoke from collar to armholes, cupped over the trapezius.
        rows = []
        for z, w, d in [
            (1.364, 0.148, 0.136),
            (1.413, 0.171, 0.155),
            (1.47, 0.192, 0.144),
            (1.51, 0.193, 0.116),
            (1.541, 0.18, 0.089),
            (1.568, 0.16, 0.095),
            (1.585, 0.117, 0.066),
        ]:
            rows.append(
                [
                    (
                        u * w * K,
                        Y + K * (d - 0.043 * u * u + 0.004 * sin(17 * u + z * 11)),
                        K * (z - 0.027 * u * u),
                    )
                    for u in np.linspace(-1, 1, 19)
                ]
            )
        grid("Back yoke", rows, "Linen", spine, False, True)
    tube("Hem piping", rows_hem, 0.0036 * K, "Edge", coat, 5)

    # Belt backing, edge piping, two bias-cut wraps and asymmetric falling ends.
    def belt(a, z, r=0):
        return Vector((K * (0.19 + r) * sin(a), Y - K * (0.146 + r) * cos(a), Z + K * z))

    grid(
        "Belt foundation",
        [
            [belt(a, z, r) for a in angles(40)]
            for z, r in [(-0.057, -0.008), (-0.054, 0.003), (0.052, 0.003), (0.056, -0.006)]
        ],
        "Sash" if W else "Hide",
        hips,
    )
    for z in (-0.05, 0.048):
        tube("Belt welt", [belt(a, z, 0.004) for a in np.linspace(0, 2 * pi, 41)], 0.005 * K, "Hide", hips)
    if not W:
        for a in angles(20):
            oval("Hammered brass", belt(a, 0.007, 0.006), (0.011, 0.011, 0.011), "Brass", hips, 8, 5)
    for i in range(3 if W else 2):
        z = (-0.032 + i * 0.034) if W else (-0.034 if i == 0 else 0.045)
        grid(
            "Bias wrap",
            [
                [
                    belt(
                        a,
                        z + t + 0.015 * sin(2 * a + i * 2) + 0.006 * sin(5 * a),
                        0.01 + 0.005 * i + 0.004 * cos(t * 90),
                    )
                    for a in angles(40)
                ]
                for t in [-0.015, 0, 0.014]
            ],
            "Sash",
            hips,
        )
    knot = belt(-0.32, -0.004, 0.033)
    oval("Sash knot", knot, (0.043 * K, 0.029 * K, 0.033 * K), "Sash", hips)
    for s in (-1, 1):
        rows = []
        for t in np.linspace(0, 1, 13):
            rows.append(
                [
                    knot
                    + K
                    * Vector(
                        (
                            s * (0.012 + 0.042 * t) + 0.052 * u + 0.011 * sin(t * 5),
                            -0.018 - 0.057 * sin(2 * t) - 0.009 * s + 0.009 * cos(7 * u + t * 6),
                            -(0.31 - 0.045 * s) * t + 0.015 * u * s,
                        )
                    )
                    for u in np.linspace(-0.5, 0.5, 6)
                ]
            )
        grid("Sash end", rows, "Sash", hips, False)
    if W:
        c = Vector((0.284, -0.01, 0.909))
        grid(
            "Aged calabash",
            [
                [(c.x + r * sin(a), c.y - r * cos(a), c.z + z) for a in angles(20)]
                for z, r in [
                    (-0.079, 0.021),
                    (-0.07, 0.05),
                    (-0.049, 0.069),
                    (-0.016, 0.08),
                    (0.012, 0.078),
                    (0.045, 0.06),
                    (0.061, 0.032),
                    (0.073, 0.029),
                    (0.093, 0.047),
                    (0.12, 0.051),
                    (0.144, 0.041),
                    (0.161, 0.018),
                    (0.183, 0.015),
                ]
            ],
            "Wine",
            hips,
            cap=True,
        )
        oval("Stopper", c + Vector((0, 0, 0.186)), (0.019, 0.019, 0.015), "Hide", hips)
        for z, r in [(0.068, 0.033), (0.078, 0.036), (0.17, 0.018)]:
            tube(
                "Hemp collar",
                [c + Vector((r * sin(a), -r * cos(a), z)) for a in np.linspace(0, 2 * pi, 21)],
                0.005,
                "Hide",
                hips,
            )
        anchor = belt(1.04, 0.045, 0.013)
        for s in (-1, 1):
            tube(
                "Hemp sling",
                [
                    belt(0.96 + s * 0.06, 0.044, -0.01),
                    anchor + Vector((s * 0.009, 0, 0)),
                    anchor + Vector((0.028, -0.012, 0.001)),
                    c + Vector((-0.025, s * 0.031, 0.117)),
                    c + Vector((0, s * 0.033, 0.073)),
                ],
                0.006,
                "Hide",
                hips,
                8,
            )
        o = bpy.data.objects.new("Socket_HipGourd", None)
        bpy.context.collection.objects.link(o)
        o.parent = R
        o.parent_type = "BONE"
        o.parent_bone = "mixamorig:Hips"
        bpy.context.view_layer.update()
        from mathutils import Matrix

        o.matrix_world = Matrix.Translation(anchor)
        o.empty_display_size = 0.025


def portrait():
    from mathutils.bvhtree import BVHTree

    tree = BVHTree.FromPolygons(
        [B.matrix_world @ v.co for v in B.data.vertices], [p.vertices[:] for p in B.data.polygons]
    )

    def skin(x, z):
        p = tree.ray_cast((x, -0.3, z), (0, 1, 0))[0]
        return p.y if p else 0

    for s, side in [(1, "Left"), (-1, "Right")]:
        bone = side + "Eye"
        a = joint(bone)
        z = a.z - 0.0021
        x = s * (0.0358 if W else 0.0381)
        y = a.y + 0.00065
        # Concentric rings share vertices at iris boundaries, avoiding coplanar discs.
        rows = []
        for t in (0.018, 0.14, 0.258, 0.38, 0.47, 0.52, 0.69, 0.9, 1.17, 1.47, 1.93, 2.55, 3.08):
            row = []
            for a0 in angles(24):
                dx = 0.017 * sin(t) * cos(a0)
                row.append((x + dx, y - 0.017 * cos(t) + s * dx * 0.24, z + 0.016 * sin(t) * sin(a0)))
            rows.append(row)
        eye = grid("Eye", rows, "Ivory", bone, flip=True, cap=True)
        for k in ("Pupil", "Iris", "Ink"):
            eye.data.materials.append(M[k])
        for f in eye.data.polygons:
            f.material_index = (
                1 if f.index < 48 or f.index == 288 else 2 if f.index < 96 else 3 if f.index < 120 else 0
            )
        oval(
            "Catchlight",
            (x - 0.0023, y - 0.01665 - s * 0.00054, z + 0.0024),
            (0.00073, 0.00046, 0.00073),
            "Glint",
            bone,
            8,
            4,
        )
        for j in range(1):
            path = []
            r = []
            for t in np.linspace(0, 1, 13):
                xx = s * (0.011 + t * (0.054 if W else 0.049))
                zz = (
                    z
                    + (0.012 if W else 0.009)
                    + (0.012 if W else 0.014) * sin(t * 1.94)
                    - 0.008 * t**6
                    + 0.0034 * j
                )
                path.append((xx, skin(xx, zz) - 0.001, zz))
                r.append(
                    (0.0044 if W else 0.0052)
                    * (0.3 + 0.8 * sin(pi * (t * 0.87 + 0.11)))
                    * (1 - 0.78 * t**5)
                )
            tube("Brow", path, r, "Ink", head, 8)
        path = []
        for t in np.linspace(-1, 1, 13):
            xx = x + s * 0.014 * t
            zz = z + 0.005 * (1 - t * t) + 0.002 * t
            path.append(
                (
                    xx,
                    min(
                        skin(xx, zz),
                        y - 0.017 * sqrt(max(0, 1 - (t * 0.78) ** 2 - ((zz - z) / 0.016) ** 2)),
                    )
                    - 0.0004,
                    zz,
                )
            )
        tube("Upper lash", path, 0.00075, "Ink", head, 5)
    if not W:
        return
    # Gathered hair follows the cranium, converging into a wrapped topknot.
    for i, a in enumerate(angles(34)):
        path = []
        for t in np.linspace(0, 1, 10):
            b = a + 0.31 * t
            p = Vector((0.09 * sin(b), 0.098 - 0.112 * cos(b), 1.700 + 0.042 * cos(b))).lerp(
                Vector((0.023 * sin(b), 0.126 - 0.024 * cos(b), 1.805)), t
            )
            q, n, _, _ = tree.find_nearest(p)
            path.append(q + n * (0.003 + 0.003 * sin(t * pi)) if t < 0.89 else p)
        tube(
            "Swept hair",
            path,
            [0.009, 0.01, 0.011, 0.011, 0.011, 0.01, 0.009, 0.008, 0.006, 0.004],
            "Lock" if i % 5 == 0 else "Ink",
            head,
            5,
        )
    for s in (-1, 1):
        for i in range(4):
            tube(
                "Temple lock",
                [
                    (s * (0.076 + 0.001 * i), 0.039 + i * 0.006, 1.732),
                    (s * (0.079 + 0.001 * i), 0.044 + i * 0.007, 1.687),
                    (s * 0.079, 0.051 + i * 0.007, 1.65),
                    (s * (0.073 + 0.002 * i), 0.05 + i * 0.006, 1.609 + 0.007 * sin(i)),
                ],
                [0.005, 0.005, 0.004, 0.0007],
                "Ink",
                head,
                5,
            )
    grid(
        "Flax headband",
        [
            [
                ((0.093 + r) * sin(a), 0.095 - (0.121 + r) * cos(a), 1.750 + z + 0.006 * cos(a))
                for a in angles(36)
            ]
            for z, r in [
                (-0.024, 0.001),
                (-0.022, 0.004),
                (-0.014, 0.003),
                (-0.011, 0.005),
                (0.006, 0.003),
                (0.018, 0.003),
                (0.022, 0.001),
            ]
        ],
        "Binding",
        head,
    )
    for i in range(5):
        tube(
            "Coiled topknot",
            [
                (0.038 * sin(a), 0.127 + 0.037 * cos(a), 1.793 + i * 0.0118 + 0.0073 * sin(a * 2 + i * 0.6))
                for a in np.linspace(0, 2 * pi, 17)
            ],
            0.009,
            "Ink" if i % 3 else "Lock",
            head,
            5,
        )
    oval("Knot core", (0, 0.127, 1.823), (0.039, 0.039, 0.032), "Ink", head)
    oval("Band knot", (0, 0.218, 1.742), (0.033, 0.021, 0.021), "Binding", head)
    for s in (-1, 1):
        grid(
            "Band tails",
            [
                [
                    (
                        s * (0.009 + 0.033 * t) + u,
                        0.22 + 0.012 * sin(t * 4),
                        1.743 - 0.145 * t + 0.012 * s * t,
                    )
                    for u in [-0.017, 0, 0.017]
                ]
                for t in np.linspace(0, 1, 8)
            ],
            "Binding",
            head,
            False,
        )


def finish(name):
    from mathutils import Matrix

    bm = bmesh.new()
    bm.from_mesh(B.data)

    def covered(v):
        x, y, z = B.matrix_world @ v.co
        x = abs(x)
        if z < (0.99 if W else 1.18) and x < 0.35:
            return True
        if not W and y > 0.147 and z < 1.814 and x < 0.199:
            return True
        if not W and x < 0.207 and z < 1.244:
            return True

        if W and x < 0.325 and z < 1.505 and (x > 0.129 or y > 0.126 or z < 1.248):
            return True
        return False

    bmesh.ops.delete(bm, geom=[v for v in bm.verts if covered(v)], context="VERTS")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(B.data)
    bm.free()
    valid = set(R.data.bones.keys())
    for g in list(B.vertex_groups)[::-1]:
        if g.name not in valid:
            B.vertex_groups.remove(g)
    for v in B.data.vertices:
        weights = sorted([(g.weight, g.group) for g in v.groups], reverse=True)
        total = sum(w for w, i in weights[:4])
        for w, i in weights[4:]:
            B.vertex_groups[i].remove([v.index])
        for w, i in weights[:4]:
            if total:
                B.vertex_groups[i].add([v.index], w / total, "REPLACE")
        if not total:
            B.vertex_groups["mixamorig:Head"].add([v.index], 1, "REPLACE")
    bpy.context.view_layer.update()
    objects = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    top = max((o.matrix_world @ v.co).z for o in objects for v in o.data.vertices)
    factor = H / top
    R.data.transform(Matrix.Scale(factor, 4))
    R.location *= factor
    for o in objects:
        o.data.transform(Matrix.Scale(factor, 4))
    if W:
        bpy.data.objects["Socket_HipGourd"].location *= factor
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = R
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT_BLEND_DIR / (name + "_mpfb.blend")), compress=True)
    bpy.ops.export_scene.gltf(
        filepath=str(OUT / (name + ".glb")),
        export_format="GLB",
        export_animations=False,
        export_extras=True,
    )
    bpy.ops.export_scene.fbx(
        filepath=str(OUT / (name + ".fbx")),
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="COPY",
        embed_textures=True,
        use_mesh_modifiers=False,
    )


if __name__ == "__main__":
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(SCRIPT_DIR))
    from mpfb_bake import bake

    for p in (OUT, TEX, OUT_BLEND_DIR):
        p.mkdir(parents=True, exist_ok=True)
    for w in (True, False):
        _build_character(w)
