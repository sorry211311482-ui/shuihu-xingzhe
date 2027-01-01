"""Build Kuaihuolin interactive props:
(a) wine_vat_intact & wine_vat_broken (1.15m tall, glazed earthenware, rolled lip, hemp rope)
(b) wine_jar (red cloth seal + hemp rope)
(c) wooden_stool (mortise-tenon splayed legs + beveled plank)
(d) baxian_table (with two coarse stoneware bowls)
(e) wine_gourd (red cord + segmented bamboo handle)
"""

from __future__ import annotations

import math
import sys
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from common import (
    add_bevel,
    assign_mat,
    create_box,
    create_cylinder,
    create_lathe,
    create_tube_along_points,
    create_uv_sphere,
    export_asset,
    get_palette,
    link_obj,
    make_empty,
    reset_scene,
    set_smooth,
)


def _add_vat_rope(parent: bpy.types.Object, pal: dict[str, bpy.types.Material], broken: bool = False) -> None:
    """Twisted hemp rope wrapped around the wine vat shoulder with front knot & hanging ends."""
    for idx, (z_off, r_off) in enumerate([(0.955, 0.425), (0.980, 0.416)]):
        pts = []
        steps = 40
        for i in range(steps):
            ang = 2.0 * math.pi * i / steps
            # Slight organic sag
            sag = -0.008 * math.sin(ang * 2.0)
            pts.append((r_off * math.cos(ang), r_off * math.sin(ang), z_off + sag))
        create_tube_along_points(
            f"VatRope_Loop_{idx}",
            pts,
            radius=0.014,
            segments=10,
            closed=True,
            mat=pal["hemp_rope"],
            parent=parent,
        )

    # Knot on front-left shoulder (-Y is front toward camera in Blender -> +Z in glTF,
    # or +Y is forward; place knot at -Y/+X so visible from front)
    knot_ang = -math.pi * 0.65 if broken else -math.pi * 0.55
    kx = 0.43 * math.cos(knot_ang)
    ky = 0.43 * math.sin(knot_ang)
    create_uv_sphere(
        "VatRope_Knot",
        radius=0.028,
        scale=(1.2, 1.0, 0.85),
        location=(kx, ky, 0.962),
        mat=pal["hemp_rope"],
        parent=parent,
    )

    # Two hanging rope tails draping down the shoulder
    for side, da in [(-1, -0.14), (1, 0.16)]:
        ang = knot_ang + da
        tail_pts = [
            (kx, ky, 0.955),
            (0.455 * math.cos(ang * 0.98), 0.455 * math.sin(ang * 0.98), 0.89),
            (0.485 * math.cos(ang), 0.485 * math.sin(ang), 0.78),
            (0.500 * math.cos(ang + side * 0.05), 0.500 * math.sin(ang + side * 0.05), 0.67),
        ]
        create_tube_along_points(
            f"VatRope_Tail_{'L' if side < 0 else 'R'}",
            tail_pts,
            radius=[0.013, 0.012, 0.011, 0.009],
            segments=8,
            closed=False,
            mat=pal["hemp_rope"],
            parent=parent,
        )


def build_wine_vat_intact() -> dict[str, object]:
    reset_scene()
    pal = get_palette()
    root = make_empty("WineVat_Intact_Root")

    # 1.15m tall thick-walled earthenware profile (outer wall up to rolled lip, then inner cavity down)
    profile = [
        (0.32, 0.00),
        (0.35, 0.06),
        (0.41, 0.20),
        (0.47, 0.38),
        (0.505, 0.58),
        (0.495, 0.74),
        (0.445, 0.88),
        (0.390, 0.99),
        (0.365, 1.05),
        # Rolled lip (卷口)
        (0.405, 1.08),
        (0.425, 1.12),
        (0.410, 1.15),
        (0.365, 1.15),
        (0.335, 1.12),
        # Inner wall descending
        (0.330, 1.04),
        (0.395, 0.86),
        (0.450, 0.58),
        (0.360, 0.22),
        (0.280, 0.06),
    ]
    create_lathe(
        "WineVat_Body",
        profile,
        segments=36,
        mat=pal["vat_glaze"],
        parent=root,
        cap_bottom=True,
        cap_top=False,
    )

    # Dark amber wine surface inside
    create_cylinder(
        "WineVat_WineSurface",
        radius_bottom=0.415,
        radius_top=0.415,
        depth=0.02,
        segments=28,
        location=(0.0, 0.0, 0.82),
        mat=pal["wine_liquid"],
        parent=root,
    )

    _add_vat_rope(root, pal, broken=False)
    return export_asset("wine_vat_intact")


def _create_curved_shard(
    name: str,
    arc_rad: float,
    radius: float,
    height: float,
    thickness: float,
    location: tuple[float, float, float],
    rotation: tuple[float, float, float],
    pal: dict[str, bpy.types.Material],
    parent: bpy.types.Object,
) -> bpy.types.Object:
    """Create a realistic curved broken ceramic vat shard with glazed exterior & terracotta edge."""
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    segs = 6
    outer_bot, outer_top, inner_bot, inner_top = [], [], [], []
    for s in range(segs + 1):
        u = s / segs
        ang = (u - 0.5) * arc_rad
        jagged_h = height * (0.72 + 0.28 * math.sin(u * math.pi) + 0.08 * math.cos(u * 9.0))
        ro = radius
        ri = max(0.05, radius - thickness)
        outer_bot.append(bm.verts.new((ro * math.cos(ang), ro * math.sin(ang), 0.0)))
        outer_top.append(bm.verts.new((ro * math.cos(ang), ro * math.sin(ang), jagged_h)))
        inner_bot.append(bm.verts.new((ri * math.cos(ang), ri * math.sin(ang), 0.0)))
        inner_top.append(bm.verts.new((ri * math.cos(ang), ri * math.sin(ang), jagged_h)))

    for s in range(segs):
        f1 = bm.faces.new((outer_bot[s], outer_bot[s + 1], outer_top[s + 1], outer_top[s]))
        f1.material_index = 0
        f2 = bm.faces.new((inner_bot[s + 1], inner_bot[s], inner_top[s], inner_top[s + 1]))
        f2.material_index = 0
        f3 = bm.faces.new((outer_top[s], outer_top[s + 1], inner_top[s + 1], inner_top[s]))
        f3.material_index = 1
        f4 = bm.faces.new((outer_bot[s + 1], outer_bot[s], inner_bot[s], inner_bot[s + 1]))
        f4.material_index = 1

    f_l = bm.faces.new((outer_bot[0], outer_top[0], inner_top[0], inner_bot[0]))
    f_l.material_index = 1
    f_r = bm.faces.new((outer_top[-1], outer_bot[-1], inner_bot[-1], inner_top[-1]))
    f_r.material_index = 1

    # Recenter around shard centroid, apply rotation, and snap lowest vertex cleanly onto ground (z >= 0.005)
    center = sum((v.co for v in bm.verts), Vector((0.0, 0.0, 0.0))) / len(bm.verts)
    for v in bm.verts:
        v.co -= center

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    obj.rotation_euler = rotation
    rot_mat = obj.rotation_euler.to_matrix()
    min_world_z = min((rot_mat @ v.co).z for v in mesh.vertices)
    obj.location = (location[0], location[1], max(location[2], -min_world_z + 0.005))
    link_obj(obj, parent)
    obj.data.materials.append(pal["vat_glaze"])
    obj.data.materials.append(pal["vat_clay_edge"])
    set_smooth(obj, True)
    return obj


def build_wine_vat_broken() -> dict[str, object]:
    reset_scene()
    pal = get_palette()
    root = make_empty("WineVat_Broken_Root")

    # Dramatically shattered vat: entire upper-front & sides blown out so it is unmistakably broken
    # from every camera angle (OTS, top-down, close-ups). Back wall rises jaggedly to ~0.74m,
    # front wall shattered down to ~0.22m exposing hollow interior & thick terracotta fracture rim.
    outer_profile = [
        (0.32, 0.00),
        (0.35, 0.06),
        (0.41, 0.20),
        (0.46, 0.34),
        (0.495, 0.48),
        (0.505, 0.60),
        (0.495, 0.72),
        (0.460, 0.84),
    ]
    wall_t = 0.046
    segs = 36

    # Front faces -Y in Blender (= +Z in Three.js, directly toward the OTS camera!)
    front_ang = -math.pi * 0.55

    def is_breached(ang: float, z: float) -> bool:
        d = (ang - front_ang + math.pi) % (2.0 * math.pi) - math.pi
        # Low jagged rim in front (z ~ 0.18..0.28), rising toward back (z ~ 0.68..0.82)
        jagged = 0.055 * math.sin(ang * 7.0 + 0.4) + 0.035 * math.cos(ang * 13.0)
        z_floor = 0.19 + 0.56 * ((abs(d) / math.pi) ** 1.15) + jagged
        return z > z_floor

    mesh = bpy.data.meshes.new("WineVat_BrokenBody")
    bm = bmesh.new()

    outer_rings = []
    inner_rings = []
    for r, z in outer_profile:
        oring = []
        iring = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            vo = bm.verts.new((r * math.cos(ang), r * math.sin(ang), z))
            ri = max(0.05, r - wall_t)
            vi = bm.verts.new((ri * math.cos(ang), ri * math.sin(ang), max(0.05, z)))
            oring.append(vo)
            iring.append(vi)
        outer_rings.append(oring)
        inner_rings.append(iring)

    kept = [[False] * segs for _ in range(len(outer_profile) - 1)]
    for i in range(len(outer_profile) - 1):
        z_mid = 0.5 * (outer_profile[i][1] + outer_profile[i + 1][1])
        for s in range(segs):
            ang = 2.0 * math.pi * (s + 0.5) / segs
            if not is_breached(ang, z_mid):
                kept[i][s] = True
                sn = (s + 1) % segs
                f_out = bm.faces.new((outer_rings[i][s], outer_rings[i][sn], outer_rings[i + 1][sn], outer_rings[i + 1][s]))
                f_out.material_index = 0
                f_in = bm.faces.new((inner_rings[i][sn], inner_rings[i][s], inner_rings[i + 1][s], inner_rings[i + 1][sn]))
                f_in.material_index = 0

    f_bot = bm.faces.new(list(reversed(outer_rings[0])))
    f_bot.material_index = 0
    f_bot_in = bm.faces.new(inner_rings[0])
    f_bot_in.material_index = 0

    rows = len(outer_profile) - 1
    for i in range(rows):
        for s in range(segs):
            if not kept[i][s]:
                continue
            sn = (s + 1) % segs
            if i == rows - 1 or not kept[i + 1][s]:
                f = bm.faces.new((outer_rings[i + 1][s], outer_rings[i + 1][sn], inner_rings[i + 1][sn], inner_rings[i + 1][s]))
                f.material_index = 1
            if i > 0 and not kept[i - 1][s]:
                f = bm.faces.new((outer_rings[i][sn], outer_rings[i][s], inner_rings[i][s], inner_rings[i][sn]))
                f.material_index = 1
            sp = (s - 1) % segs
            if not kept[i][sp]:
                f = bm.faces.new((outer_rings[i][s], outer_rings[i + 1][s], inner_rings[i + 1][s], inner_rings[i][s]))
                f.material_index = 1
            if not kept[i][sn]:
                f = bm.faces.new((outer_rings[i + 1][sn], outer_rings[i][sn], inner_rings[i][sn], inner_rings[i + 1][sn]))
                f.material_index = 1

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    body_obj = bpy.data.objects.new("WineVat_BrokenBody", mesh)
    link_obj(body_obj, root)
    body_obj.data.materials.append(pal["vat_glaze"])
    body_obj.data.materials.append(pal["vat_clay_edge"])
    set_smooth(body_obj, True)

    # Snapped hemp rope draped across the broken lower wall & ground
    snapped_rope_pts = [
        (-0.48, 0.22, 0.54),
        (-0.52, -0.05, 0.40),
        (-0.50, -0.34, 0.22),
        (-0.58, -0.52, 0.03),
        (-0.42, -0.74, 0.02),
    ]
    create_tube_along_points("VatRope_Snapped", snapped_rope_pts, radius=0.015, segments=8, closed=False, mat=pal["hemp_rope"], parent=root)

    # Residual amber wine pooled inside the broken bottom
    create_cylinder(
        "VatWine_InteriorPool",
        radius_bottom=0.36,
        radius_top=0.37,
        depth=0.02,
        segments=24,
        location=(0.0, 0.0, 0.16),
        mat=pal["wine_liquid"],
        parent=root,
    )

    # 10 large curved earthenware shards scattered clearly on the ground around the front & sides
    shard_specs = [
        (0.72, 0.46, 0.34, 0.042, (-0.18, -0.72, 0.065), (1.38, 0.15, 0.45)),
        (0.65, 0.48, 0.30, 0.040, (0.42, -0.66, 0.058), (1.42, -0.18, -0.85)),
        (0.58, 0.44, 0.28, 0.038, (-0.64, -0.56, 0.052), (1.35, 0.22, 1.30)),
        (0.55, 0.45, 0.25, 0.036, (0.76, -0.36, 0.048), (1.48, -0.12, -1.60)),
        (0.52, 0.42, 0.22, 0.035, (0.14, -0.96, 0.045), (1.44, 0.10, 2.25)),
        (0.48, 0.40, 0.22, 0.034, (-0.48, -0.98, 0.044), (1.36, -0.20, 0.90)),
        (0.46, 0.42, 0.20, 0.034, (0.56, -0.94, 0.042), (1.46, 0.14, -2.40)),
        (0.44, 0.40, 0.18, 0.032, (-0.82, -0.18, 0.040), (1.40, 0.12, 2.75)),
        (0.40, 0.38, 0.16, 0.030, (0.28, -0.54, 0.038), (1.45, -0.08, 0.15)),
        (0.38, 0.38, 0.16, 0.030, (-0.30, -0.52, 0.038), (1.38, 0.18, -1.15)),
    ]
    for idx, (arc, rad, h, thick, loc, rot) in enumerate(shard_specs):
        _create_curved_shard(f"VatShard_{idx}", arc, rad, h, thick, loc, rot, pal, root)

    # Flowing amber wine spill pouring out over the front broken lip into the wet zone
    pour_pts = [
        (-0.04, -0.24, 0.18),
        (-0.08, -0.44, 0.14),
        (-0.10, -0.60, 0.05),
        (-0.12, -0.78, 0.015),
    ]
    create_tube_along_points(
        "VatWine_Stream",
        pour_pts,
        radius=[0.11, 0.12, 0.14, 0.22],
        segments=12,
        closed=False,
        mat=pal["wine_liquid"],
        parent=root,
    )
    create_cylinder(
        "VatWine_Puddle",
        radius_bottom=0.82,
        radius_top=0.80,
        depth=0.012,
        segments=32,
        location=(-0.08, -0.78, 0.008),
        mat=pal["wine_liquid"],
        parent=root,
    )

    return export_asset("wine_vat_broken")


def build_wine_jar() -> dict[str, object]:
    reset_scene()
    pal = get_palette()
    root = make_empty("WineJar_Root")

    # 0.46m tall stoneware wine jar
    jar_profile = [
        (0.115, 0.00),
        (0.135, 0.04),
        (0.175, 0.13),
        (0.195, 0.23),
        (0.180, 0.31),
        (0.138, 0.37),
        (0.118, 0.41),
        (0.126, 0.44),
        (0.115, 0.455),
    ]
    create_lathe(
        "WineJar_Body",
        jar_profile,
        segments=32,
        mat=pal["jar_clay"],
        parent=root,
        cap_bottom=True,
        cap_top=True,
    )

    # Pleated vermilion-red cloth seal draped over mouth and neck
    mesh = bpy.data.meshes.new("WineJar_RedClothSeal")
    bm = bmesh.new()
    segs = 48
    rings = []
    cloth_levels = [
        (0.001, 0.468, 0.0),
        (0.075, 0.467, 0.0),
        (0.128, 0.458, 0.002),
        (0.132, 0.425, 0.004),
        (0.124, 0.395, 0.005),  # pinched by rope
        (0.155, 0.355, 0.014),  # flaring pleated skirt
        (0.195, 0.305, 0.022),  # scalloped cloth hem
    ]
    for r, z, wave in cloth_levels:
        ring = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            rr = r + wave * math.sin(ang * 7.0 + 0.5)
            zz = z + (wave * 0.85 * math.cos(ang * 7.0) if wave > 0.01 else 0.0)
            ring.append(bm.verts.new((rr * math.cos(ang), rr * math.sin(ang), zz)))
        rings.append(ring)

    for i in range(len(rings) - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((rings[i][s], rings[i][sn], rings[i + 1][sn], rings[i + 1][s]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    cloth_obj = bpy.data.objects.new("WineJar_RedClothSeal", mesh)
    link_obj(cloth_obj, root)
    assign_mat(cloth_obj, pal["red_cloth"])
    set_smooth(cloth_obj, True)

    # Double hemp rope around the neck + knot + tails
    for idx, z_r in enumerate([0.392, 0.406]):
        pts = [(0.130 * math.cos(2 * math.pi * i / 32), 0.130 * math.sin(2 * math.pi * i / 32), z_r) for i in range(32)]
        create_tube_along_points(f"WineJar_Rope_{idx}", pts, radius=0.0075, segments=8, closed=True, mat=pal["hemp_rope"], parent=root)

    create_uv_sphere("WineJar_RopeKnot", radius=0.015, location=(0.06, -0.122, 0.398), mat=pal["hemp_rope"], parent=root)
    for side, dx in [(-1, -0.025), (1, 0.035)]:
        pts = [
            (0.06, -0.122, 0.395),
            (0.06 + dx * 1.1, -0.155, 0.355),
            (0.06 + dx * 1.7, -0.185, 0.305),
        ]
        create_tube_along_points(f"WineJar_RopeTail_{side}", pts, radius=0.006, segments=8, closed=False, mat=pal["hemp_rope"], parent=root)

    return export_asset("wine_jar")


def build_wooden_stool() -> dict[str, object]:
    reset_scene()
    pal = get_palette()
    root = make_empty("WoodenStool_Root")

    # Thick beveled plank seat (0.48m x 0.30m x 0.055m at z=0.452)
    create_box(
        "Stool_Seat",
        size=(0.48, 0.30, 0.055),
        location=(0.0, 0.0, 0.4525),
        mat=pal["wood_aged"],
        bevel=0.010,
        parent=root,
        smooth=True,
    )

    # Mortise-tenon peg caps visible on top of seat (matching props reference)
    for sx in (-0.155, 0.155):
        for sy in (-0.082, 0.082):
            create_box(
                f"Stool_Tenon_{sx:+.2f}_{sy:+.2f}",
                size=(0.032, 0.026, 0.006),
                location=(sx, sy, 0.481),
                mat=pal["wood_dark"],
                bevel=0.002,
                parent=root,
            )

    # 4 splayed legs (outward tilt ~7 deg)
    leg_len = 0.445
    tilt_x = math.radians(6.5)
    tilt_y = math.radians(7.5)
    for ix, sx in enumerate((-1, 1)):
        for iy, sy in enumerate((-1, 1)):
            create_box(
                f"Stool_Leg_{ix}_{iy}",
                size=(0.050, 0.044, leg_len),
                location=(sx * 0.180, sy * 0.105, leg_len * 0.5),
                rotation=(sy * tilt_x, -sx * tilt_y, 0.0),
                mat=pal["wood_aged"],
                bevel=0.005,
                parent=root,
            )

    # Staggered mortise-and-tenon horizontal stretchers (lower front/back, higher left/right)
    for sy in (-1, 1):
        create_box(
            f"Stool_Stretcher_FB_{sy:+d}",
            size=(0.39, 0.032, 0.042),
            location=(0.0, sy * 0.116, 0.135),
            mat=pal["wood_dark"],
            bevel=0.004,
            parent=root,
        )
    for sx in (-1, 1):
        create_box(
            f"Stool_Stretcher_LR_{sx:+d}",
            size=(0.032, 0.225, 0.042),
            location=(sx * 0.192, 0.0, 0.195),
            mat=pal["wood_dark"],
            bevel=0.004,
            parent=root,
        )

    return export_asset("wooden_stool")


def build_baxian_table() -> dict[str, object]:
    reset_scene()
    pal = get_palette()
    root = make_empty("BaxianTable_Root")

    # Tabletop 1.20m x 1.20m x 0.058m at z=0.771 (top surface at z=0.80m)
    create_box(
        "Table_Top",
        size=(1.20, 1.20, 0.058),
        location=(0.0, 0.0, 0.771),
        mat=pal["wood_aged"],
        bevel=0.009,
        parent=root,
        smooth=True,
    )

    # Subtle plank seam grooves via slightly raised plank strips
    for idx, y_pos in enumerate((-0.36, 0.0, 0.36)):
        create_box(
            f"Table_Plank_{idx}",
            size=(1.12, 0.34, 0.008),
            location=(0.0, y_pos, 0.800),
            mat=pal["wood_aged"],
            bevel=0.003,
            parent=root,
        )

    # 4 sturdy square legs
    leg_off = 0.49
    for ix, sx in enumerate((-1, 1)):
        for iy, sy in enumerate((-1, 1)):
            create_box(
                f"Table_Leg_{ix}_{iy}",
                size=(0.082, 0.082, 0.755),
                location=(sx * leg_off, sy * leg_off, 0.3775),
                mat=pal["wood_dark"],
                bevel=0.006,
                parent=root,
            )

    # Upper apron rails (束腰横枨) + lower stretchers
    for z_rail, h_rail, thick in [(0.685, 0.068, 0.042), (0.545, 0.042, 0.036)]:
        for sy in (-1, 1):
            create_box(
                f"Table_Rail_X_{z_rail:.2f}_{sy:+d}",
                size=(0.94, thick, h_rail),
                location=(0.0, sy * leg_off, z_rail),
                mat=pal["wood_dark"],
                bevel=0.004,
                parent=root,
            )
        for sx in (-1, 1):
            create_box(
                f"Table_Rail_Y_{z_rail:.2f}_{sx:+d}",
                size=(thick, 0.94, h_rail),
                location=(sx * leg_off, 0.0, z_rail),
                mat=pal["wood_dark"],
                bevel=0.004,
                parent=root,
            )

    # Two coarse stoneware bowls resting on the tabletop (z=0.804)
    bowl_profile = [
        (0.042, 0.000),
        (0.045, 0.012),
        (0.072, 0.030),
        (0.095, 0.058),
        (0.104, 0.082),
        (0.098, 0.084),
        (0.088, 0.058),
        (0.062, 0.026),
        (0.032, 0.014),
    ]
    create_lathe(
        "Table_Bowl_A",
        bowl_profile,
        segments=28,
        mat=pal["bowl_ceramic"],
        location=(-0.18, -0.06, 0.804),
        parent=root,
        cap_bottom=True,
        cap_top=False,
    )
    create_lathe(
        "Table_Bowl_B",
        [(r * 0.92, z * 0.92) for r, z in bowl_profile],
        segments=28,
        mat=pal["bowl_ceramic"],
        location=(0.21, 0.14, 0.804),
        parent=root,
        cap_bottom=True,
        cap_top=False,
    )

    return export_asset("baxian_table")


def build_wine_gourd() -> dict[str, object]:
    reset_scene()
    pal = get_palette()
    root = make_empty("WineGourd_Root")

    # 0.36m tall organic double-bulb bottle gourd
    gourd_profile = [
        (0.035, 0.000),
        (0.078, 0.020),
        (0.104, 0.062),
        (0.108, 0.104),
        (0.092, 0.145),
        (0.060, 0.178),
        (0.044, 0.198),  # pinched waist
        (0.056, 0.222),
        (0.066, 0.252),
        (0.058, 0.285),
        (0.034, 0.312),
        (0.021, 0.332),
        (0.024, 0.342),
        (0.018, 0.344),
    ]
    create_lathe(
        "WineGourd_Body",
        gourd_profile,
        segments=32,
        mat=pal["gourd_amber"],
        parent=root,
        cap_bottom=True,
        cap_top=True,
    )

    # Wooden cork stopper
    create_cylinder(
        "WineGourd_Stopper",
        radius_bottom=0.015,
        radius_top=0.019,
        depth=0.032,
        segments=16,
        location=(0.0, 0.0, 0.354),
        mat=pal["cork"],
        parent=root,
    )

    # Red braided cord wrapped 3 times around the pinched waist + knot + tassels
    for idx, z_c in enumerate([0.190, 0.198, 0.206]):
        pts = [(0.049 * math.cos(2 * math.pi * i / 28), 0.049 * math.sin(2 * math.pi * i / 28), z_c) for i in range(28)]
        create_tube_along_points(f"Gourd_RedCord_{idx}", pts, radius=0.0045, segments=8, closed=True, mat=pal["red_cord"], parent=root)

    create_uv_sphere("Gourd_CordKnot", radius=0.011, location=(0.052, 0.0, 0.198), mat=pal["red_cord"], parent=root)
    for dy in (-0.010, 0.012):
        tail_pts = [
            (0.052, dy * 0.4, 0.194),
            (0.085, dy * 1.1, 0.155),
            (0.108, dy * 1.4, 0.105),
            (0.104, dy * 1.6, 0.065),
        ]
        create_tube_along_points(f"Gourd_CordTail_{dy:+.3f}", tail_pts, radius=0.004, segments=8, closed=False, mat=pal["red_cord"], parent=root)

    # Segmented curved bamboo handle arching from neck to waist
    handle_pts = [
        (0.022, 0.0, 0.336),
        (0.062, 0.0, 0.326),
        (0.095, 0.0, 0.295),
        (0.104, 0.0, 0.252),
        (0.086, 0.0, 0.214),
        (0.054, 0.0, 0.198),
    ]
    create_tube_along_points(
        "Gourd_BambooHandle",
        handle_pts,
        radius=0.0075,
        segments=10,
        closed=False,
        mat=pal["bamboo"],
        parent=root,
    )
    # Bamboo node rings along the handle
    for idx, pt in enumerate(handle_pts[1:-1]):
        create_uv_sphere(
            f"Gourd_BambooNode_{idx}",
            radius=0.010,
            scale=(1.0, 1.0, 0.65),
            location=pt,
            mat=pal["bamboo"],
            parent=root,
        )

    return export_asset("wine_gourd")


def build_all_props() -> list[dict[str, object]]:
    return [
        build_wine_vat_intact(),
        build_wine_vat_broken(),
        build_wine_jar(),
        build_wooden_stool(),
        build_baxian_table(),
        build_wine_gourd(),
    ]


if __name__ == "__main__":
    results = build_all_props()
    for r in results:
        print(f"[PROP] {r['name']}: {r['tris']} tris, GLB {r['glb_bytes']:,} B")
