"""Build realistic-proportion, smooth-subdivided martial character base meshes:
(g1) wusong (1.80m): lean broad-shouldered martial artist, cross-collar linen tunic,
     rolled sleeves, vermilion waist sash with hanging tails, left-hip wine gourd
     (Socket_HipGourd) with waist cord, leather forearm bracers, seamless wrist-to-fist
     articulation, slate trousers, wrapped boots, hair topknot & trailing headband.
(g2) jiangmenshen (2.08m): towering barrel-chested sumo/brawler build (~1.38x shoulder width),
     shaved head, bare muscular chest & arms with natural elbow bend & heavy fists,
     dark indigo sleeveless open vest, studded leather belt over dark-red sash with
     hanging tails, wide trousers, wrapped puttees & straw-leather boots.

Coordinate convention:
- Blender +Z up, +Y forward -> glTF/Three.js +Y up, -Z forward.
- Clean named pivot hierarchy (`Pelvis`, `Head`, `LeftArm`, `RightArm`, `LeftLeg`, `RightLeg`,
  `Socket_HipGourd`) so web-character-lab/app.js animates all 6 combat poses accurately.
"""

from __future__ import annotations

import math
import sys
from pathlib import Path

import bpy

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from common import (
    create_box,
    create_cylinder,
    create_lathe,
    create_loft,
    create_tube_along_points,
    create_uv_sphere,
    export_asset,
    get_palette,
    make_empty,
    reset_scene,
)


def _sculpt_profile(obj_name: str, deform_fn) -> None:
    """Apply subtle organic muscle/cloth-drape sculpting without changing exact overall height."""
    obj = bpy.data.objects.get(obj_name)
    if obj is None or obj.type != "MESH":
        return
    me = obj.data
    zs = [v.co.z for v in me.vertices]
    zmin, zmax = min(zs), max(zs)
    dz = max(zmax - zmin, 1e-5)
    for v in me.vertices:
        t = (v.co.z - zmin) / dz
        deform_fn(v.co, t)
    me.update()
    for poly in me.polygons:
        poly.use_smooth = True


def _build_humanoid_rig(
    name: str,
    root_obj: bpy.types.Object,
    height: float,
    shoulder_w: float,
    hip_w: float,
) -> bpy.types.Object:
    """Add a 19-bone Unity Humanoid-compatible reference Armature (hidden in viewport/render)."""
    arm_data = bpy.data.armatures.new(f"{name}_Data")
    arm_obj = bpy.data.objects.new(name, arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    arm_obj.parent = root_obj
    arm_obj.show_in_front = True
    arm_obj.hide_render = True

    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def add_bone(bname: str, head, tail, parent=None, connect: bool = False):
        b = eb.new(bname)
        b.head = head
        b.tail = tail
        if parent is not None:
            b.parent = parent
            b.use_connect = connect
        return b

    h = height
    hips = add_bone("Hips", (0.0, 0.0, h * 0.51), (0.0, 0.0, h * 0.58))
    spine = add_bone("Spine", (0.0, 0.0, h * 0.58), (0.0, 0.0, h * 0.69), hips, True)
    chest = add_bone("Chest", (0.0, 0.0, h * 0.69), (0.0, 0.0, h * 0.80), spine, True)
    neck = add_bone("Neck", (0.0, 0.0, h * 0.80), (0.0, 0.0, h * 0.86), chest, True)
    add_bone("Head", (0.0, 0.0, h * 0.86), (0.0, 0.0, h * 1.00), neck, True)

    for side, sx in [("Left", -1.0), ("Right", 1.0)]:
        sh = add_bone(f"{side}Shoulder", (sx * 0.04, 0.0, h * 0.79), (sx * shoulder_w, 0.0, h * 0.78), chest, False)
        ua = add_bone(f"{side}UpperArm", (sx * shoulder_w, 0.0, h * 0.78), (sx * (shoulder_w + 0.06), 0.01, h * 0.61), sh, True)
        la = add_bone(f"{side}LowerArm", (sx * (shoulder_w + 0.06), 0.01, h * 0.61), (sx * (shoulder_w + 0.07), 0.07, h * 0.45), ua, True)
        add_bone(f"{side}Hand", (sx * (shoulder_w + 0.07), 0.07, h * 0.45), (sx * (shoulder_w + 0.08), 0.09, h * 0.39), la, True)

        ul = add_bone(f"{side}UpperLeg", (sx * hip_w, 0.0, h * 0.50), (sx * hip_w, 0.01, h * 0.27), hips, False)
        ll = add_bone(f"{side}LowerLeg", (sx * hip_w, 0.01, h * 0.27), (sx * hip_w, -0.01, h * 0.05), ul, True)
        add_bone(f"{side}Foot", (sx * hip_w, -0.01, h * 0.05), (sx * hip_w, 0.14, h * 0.01), ll, True)

    bpy.ops.object.mode_set(mode="OBJECT")
    arm_obj.hide_viewport = True
    return arm_obj


def _add_sculpted_fist(
    name: str,
    wrist_xyz: tuple[float, float, float],
    sx: int,
    scale: float,
    mat: bpy.types.Material,
    parent: bpy.types.Object,
) -> None:
    """Create a seamless sculpted martial fist (wrist bridge + palm + curled fingers + thumb)."""
    wx, wy, wz = wrist_xyz
    s = scale
    # Continuous wrist-to-palm bridge (overlaps forearm end cleanly with zero gap)
    palm_rings = [
        ((wx, wy, wz + 0.025 * s), 0.036 * s, 0.032 * s),
        ((wx, wy + 0.010 * s, wz - 0.015 * s), 0.042 * s, 0.036 * s),
        ((wx, wy + 0.018 * s, wz - 0.058 * s), 0.044 * s, 0.038 * s),
        ((wx, wy + 0.012 * s, wz - 0.092 * s), 0.034 * s, 0.030 * s),
    ]
    create_loft(f"{name}_Palm", palm_rings, segments=14, mat=mat, parent=parent, subsurf=1)

    # Curled knuckle ridge on front/bottom of fist
    create_box(
        f"{name}_Knuckles",
        size=(0.068 * s, 0.046 * s, 0.052 * s),
        location=(wx - sx * 0.006 * s, wy + 0.028 * s, wz - 0.064 * s),
        rotation=(0.25, 0.0, 0.0),
        mat=mat,
        bevel=0.012 * s,
        parent=parent,
        smooth=True,
    )

    # Thumb tucked along the inner-front side of the fist
    create_tube_along_points(
        f"{name}_Thumb",
        [
            (wx - sx * 0.026 * s, wy + 0.018 * s, wz - 0.018 * s),
            (wx - sx * 0.038 * s, wy + 0.042 * s, wz - 0.042 * s),
            (wx - sx * 0.018 * s, wy + 0.050 * s, wz - 0.062 * s),
        ],
        radius=[0.016 * s, 0.015 * s, 0.013 * s],
        segments=8,
        closed=False,
        mat=mat,
        parent=parent,
    )


def _add_hip_gourd(parent: bpy.types.Object, pal: dict[str, bpy.types.Material]) -> None:
    """Attach Wu Song's signature amber wine gourd at Socket_HipGourd (outer front-left hip = -X, +Y)."""
    socket = make_empty("Socket_HipGourd", location=(-0.242, 0.052, -0.025), parent=parent)
    socket.rotation_euler = (0.18, -0.34, 0.22)

    gourd_profile = [
        (0.028, -0.175),
        (0.066, -0.150),
        (0.092, -0.105),
        (0.096, -0.055),
        (0.074, -0.008),
        (0.038, 0.025),
        (0.056, 0.070),
        (0.058, 0.112),
        (0.032, 0.145),
        (0.019, 0.165),
    ]
    create_lathe("HipGourd_Body", gourd_profile, segments=24, mat=pal["gourd_amber"], parent=socket, cap_bottom=True, cap_top=True)
    create_cylinder("HipGourd_Stopper", 0.013, 0.017, 0.028, segments=12, location=(0.0, 0.0, 0.176), mat=pal["cork"], parent=socket)

    # Double red cord wrapped around pinched waist of gourd + hanging tether to waist sash
    for idx, zc in enumerate([0.020, 0.032]):
        pts = [(0.043 * math.cos(2 * math.pi * i / 20), 0.043 * math.sin(2 * math.pi * i / 20), zc) for i in range(20)]
        create_tube_along_points(f"HipGourd_Cord_{idx}", pts, radius=0.006, segments=8, closed=True, mat=pal["red_cord"], parent=socket)

    # Visible tether cord tying the gourd waist to Wu Song's left waist sash
    create_tube_along_points(
        "HipGourd_SashTether",
        [(-0.220, 0.052, 0.00), (-0.185, 0.085, 0.030), (-0.145, 0.125, 0.035)],
        radius=0.007,
        segments=8,
        closed=False,
        mat=pal["red_cord"],
        parent=parent,
    )


def build_wusong() -> dict[str, object]:
    """Build Wu Song (exact 1.80m tall, athletic build, matching wusong-turnaround.jpg)."""
    reset_scene()
    pal = get_palette()
    root = make_empty("WuSong_Root")

    # Pelvis pivot at Z = 0.94m (total height = 1.80m)
    pelvis = make_empty("Pelvis", location=(0.0, 0.0, 0.94), parent=root)

    # 1. Torso: cross-collar coarse linen tunic (粗麻素白短打) with athletic V-taper
    torso_rings = [
        ((0.0, 0.0, -0.20), 0.212, 0.142),
        ((0.0, 0.0, -0.17), 0.210, 0.142),
        ((0.0, 0.0, -0.08), 0.192, 0.136),
        ((0.0, 0.0, 0.02), 0.165, 0.124),   # cinched waist
        ((0.0, 0.0, 0.14), 0.188, 0.136),   # ribcage
        ((0.0, 0.0, 0.29), 0.228, 0.148),   # athletic chest
        ((0.0, 0.0, 0.43), 0.240, 0.136),   # broad shoulders
        ((0.0, 0.0, 0.50), 0.172, 0.110),   # trapezius / collar base
        ((0.0, 0.0, 0.54), 0.080, 0.080),   # neck opening
    ]
    create_loft("WuSong_TunicTorso", torso_rings, segments=24, mat=pal["linen_tunic"], parent=pelvis, subsurf=1)

    # Exposed V-neck chest skin + cross-collar lapel bands
    create_loft(
        "WuSong_ChestV",
        [
            ((0.0, 0.118, 0.35), 0.044, 0.032),
            ((0.0, 0.108, 0.45), 0.068, 0.045),
            ((0.0, 0.075, 0.54), 0.062, 0.055),
        ],
        segments=16,
        mat=pal["skin_wusong"],
        parent=pelvis,
        subsurf=1,
    )
    create_tube_along_points(
        "WuSong_Lapel_L",
        [(-0.075, 0.095, 0.52), (-0.042, 0.144, 0.38), (0.045, 0.148, 0.20), (0.105, 0.128, 0.04)],
        radius=0.018,
        segments=8,
        mat=pal["linen_tunic"],
        parent=pelvis,
    )
    create_tube_along_points(
        "WuSong_Lapel_R",
        [(0.075, 0.095, 0.52), (0.045, 0.142, 0.38), (0.005, 0.144, 0.27)],
        radius=0.018,
        segments=8,
        mat=pal["linen_tunic"],
        parent=pelvis,
    )

    # 2. Vermilion-red layered waist sash (朱红腰带) + front-left knot & 2 hanging cloth tails
    sash_rings = [
        ((0.0, 0.0, -0.025), 0.184, 0.142),
        ((0.0, 0.0, 0.025), 0.180, 0.138),
        ((0.0, 0.0, 0.085), 0.182, 0.140),
    ]
    create_loft("WuSong_WaistSash", sash_rings, segments=24, mat=pal["sash_red"], parent=pelvis, subsurf=1)
    create_uv_sphere("WuSong_SashKnot", radius=0.042, scale=(1.1, 0.85, 0.9), location=(-0.09, 0.145, 0.02), mat=pal["sash_red"], parent=pelvis)
    for idx, (dx, length) in enumerate([(-0.022, 0.34), (0.028, 0.26)]):
        create_box(
            f"WuSong_SashTail_{idx}",
            size=(0.052, 0.016, length),
            location=(-0.09 + dx, 0.158, 0.01 - length * 0.5),
            rotation=(0.05, dx * 2.0, 0.0),
            mat=pal["sash_red"],
            bevel=0.004,
            parent=pelvis,
        )

    # Left hip gourd (clearly visible from front/left 3/4 and OTS)
    _add_hip_gourd(pelvis, pal)

    # 3. Head pivot (Z = 0.52 relative to pelvis -> world 1.46m; top of hair bun = 1.80m)
    head = make_empty("Head", location=(0.0, 0.0, 0.52), parent=pelvis)
    create_cylinder("WuSong_Neck", 0.058, 0.053, 0.11, segments=16, location=(0.0, 0.0, 0.055), mat=pal["skin_wusong"], parent=head)
    head_rings = [
        ((0.0, 0.015, 0.095), 0.044, 0.054),  # chin
        ((0.0, 0.012, 0.135), 0.068, 0.082),  # jaw
        ((0.0, 0.005, 0.185), 0.078, 0.095),  # cheekbones
        ((0.0, 0.000, 0.235), 0.082, 0.100),  # brow
        ((0.0, -0.005, 0.282), 0.074, 0.092), # upper skull
        ((0.0, -0.008, 0.308), 0.044, 0.054), # crown
    ]
    create_loft("WuSong_HeadMesh", head_rings, segments=20, mat=pal["skin_wusong"], parent=head, subsurf=1)
    create_box("WuSong_Nose", (0.018, 0.024, 0.042), (0.0, 0.097, 0.184), rotation=(-0.18, 0.0, 0.0), mat=pal["skin_wusong"], bevel=0.006, parent=head, smooth=True)
    # Fierce twin angled martial eyebrows (sword brows 剑眉)
    for side, sx, rz in [("L", -0.028, -0.22), ("R", 0.028, 0.22)]:
        create_box(
            f"WuSong_Eyebrow_{side}",
            size=(0.036, 0.010, 0.009),
            location=(sx, 0.098, 0.214),
            rotation=(0.0, 0.0, rz),
            mat=pal["hair_dark"],
            bevel=0.002,
            parent=head,
            smooth=True,
        )
    for sx in (-1, 1):
        create_uv_sphere(f"WuSong_Ear_{sx:+d}", radius=0.018, scale=(0.45, 0.85, 1.35), location=(sx * 0.082, -0.005, 0.185), mat=pal["skin_wusong"], parent=head)
    # Hair cap & topknot bun reaching Z = 1.800m (0.94 + 0.52 + 0.312 + 0.028 = 1.800)
    create_uv_sphere("WuSong_HairCap", radius=0.086, scale=(0.98, 1.12, 0.80), location=(0.0, -0.010, 0.252), mat=pal["hair_dark"], parent=head)
    create_uv_sphere("WuSong_HairBun", radius=0.032, scale=(1.0, 1.0, 0.88), location=(0.0, -0.018, 0.312), mat=pal["hair_dark"], parent=head)
    hb_rings = [
        ((0.0, -0.003, 0.220), 0.088, 0.105),
        ((0.0, -0.003, 0.258), 0.087, 0.104),
    ]
    create_loft("WuSong_Headband", hb_rings, segments=24, mat=pal["headband_grey"], parent=head, cap_start=False, cap_end=False)
    for sx in (-1, 1):
        create_box(
            f"WuSong_HeadbandTie_{sx:+d}",
            size=(0.026, 0.012, 0.15),
            location=(sx * 0.018, -0.112, 0.172),
            rotation=(-0.15, sx * 0.12, 0.0),
            mat=pal["headband_grey"],
            bevel=0.003,
            parent=head,
        )

    # 4. Left & Right Arms: natural martial elbow bend (+Y forward flexion) + seamless wrist-to-fist
    for side_name, sx in [("LeftArm", -1), ("RightArm", 1)]:
        arm = make_empty(side_name, location=(sx * 0.220, 0.0, 0.42), parent=pelvis)
        # Rolled-up linen sleeve (blends cleanly from shoulder into upper arm)
        sleeve_rings = [
            ((0.0, 0.0, 0.035), 0.076, 0.076),
            ((sx * 0.022, 0.002, -0.07), 0.075, 0.075),
            ((sx * 0.034, 0.006, -0.20), 0.068, 0.068),
            ((sx * 0.036, 0.008, -0.245), 0.074, 0.074),  # rolled cuff lip
        ]
        create_loft(f"WuSong_{side_name}_Sleeve", sleeve_rings, segments=16, mat=pal["linen_tunic"], parent=arm, subsurf=1)
        # Continuous bare lower bicep -> bent elbow -> muscular forearm -> wrist
        forearm_rings = [
            ((sx * 0.034, 0.006, -0.22), 0.056, 0.056),
            ((sx * 0.036, 0.012, -0.32), 0.051, 0.051),  # elbow joint
            ((sx * 0.035, 0.036, -0.43), 0.052, 0.050),  # upper forearm curving forward
            ((sx * 0.032, 0.068, -0.55), 0.040, 0.038),  # wrist
            ((sx * 0.031, 0.078, -0.585), 0.037, 0.034), # wrist-palm overlap
        ]
        create_loft(f"WuSong_{side_name}_Skin", forearm_rings, segments=16, mat=pal["skin_wusong"], parent=arm, subsurf=1)
        # Weathered leather wrapped bracer (护腕) hugging forearm curve
        bracer_rings = [
            ((sx * 0.035, 0.034, -0.42), 0.056, 0.054),
            ((sx * 0.033, 0.054, -0.50), 0.049, 0.047),
            ((sx * 0.032, 0.069, -0.555), 0.044, 0.042),
        ]
        create_loft(f"WuSong_{side_name}_Bracer", bracer_rings, segments=16, mat=pal["leather_dark"], parent=arm, subsurf=1)
        # Seamless sculpted martial fist (no gap!)
        _add_sculpted_fist(f"WuSong_{side_name}_Fist", (sx * 0.031, 0.076, -0.582), sx, 1.0, pal["skin_wusong"], arm)

    # 5. Left & Right Legs (pivoted at hips Z = 0.94, boots resting cleanly at Z = 0.0)
    for side_name, sx in [("LeftLeg", -1), ("RightLeg", 1)]:
        leg = make_empty(side_name, location=(sx * 0.115, 0.0, 0.94), parent=root)
        trouser_rings = [
            ((0.0, 0.0, 0.02), 0.105, 0.105),
            ((sx * 0.01, 0.0, -0.18), 0.114, 0.112),
            ((sx * 0.01, 0.0, -0.38), 0.106, 0.104),
            ((sx * 0.01, 0.0, -0.48), 0.088, 0.088),
        ]
        create_loft(f"WuSong_{side_name}_Trousers", trouser_rings, segments=18, mat=pal["trousers_slate"], parent=leg, subsurf=1)
        shin_rings = [
            ((sx * 0.01, 0.0, -0.46), 0.078, 0.080),
            ((sx * 0.01, -0.005, -0.64), 0.070, 0.074),
            ((sx * 0.01, 0.0, -0.84), 0.056, 0.060),
        ]
        create_loft(f"WuSong_{side_name}_Puttee", shin_rings, segments=16, mat=pal["boot_wrap"], parent=leg, subsurf=1)
        boot_rings = [
            ((sx * 0.01, 0.025, -0.94), 0.060, 0.132),
            ((sx * 0.01, 0.025, -0.89), 0.058, 0.125),
            ((sx * 0.01, 0.008, -0.84), 0.055, 0.075),
        ]
        create_loft(f"WuSong_{side_name}_Boot", boot_rings, segments=16, mat=pal["leather_dark"], parent=leg, subsurf=1)

    # Sculpt subtle heroic V-taper, tunic hem folds, trouser drapery & calf flares
    def _ws_tunic(co, t):
        fold = 1.0 + (0.042 * (1.0 - t / 0.28) * math.sin(math.atan2(co.y, co.x) * 7.0) if t < 0.28 else 0.0)
        cinch = 1.0 - 0.06 * math.exp(-((t - 0.34) / 0.14) ** 2)
        co.x *= fold * cinch
        co.y *= fold * cinch

    _sculpt_profile("WuSong_TunicTorso", _ws_tunic)
    for side_name in ("LeftLeg", "RightLeg"):
        _sculpt_profile(
            f"WuSong_{side_name}_Trousers",
            lambda co, t: (
                setattr(co, "x", co.x * (1.0 + 0.035 * math.sin(math.atan2(co.y, co.x) * 5.0 + t * 7.0))),
                setattr(co, "y", co.y * (1.0 + 0.035 * math.sin(math.atan2(co.y, co.x) * 5.0 + t * 7.0))),
            ),
        )
        _sculpt_profile(
            f"WuSong_{side_name}_Puttee",
            lambda co, t: (
                setattr(co, "x", co.x * (1.0 + 0.10 * math.exp(-((t - 0.68) / 0.22) ** 2))),
                setattr(co, "y", co.y * (1.0 + 0.10 * math.exp(-((t - 0.68) / 0.22) ** 2))),
            ),
        )

    _build_humanoid_rig("Rig_WuSong", root, height=1.80, shoulder_w=0.22, hip_w=0.115)
    return export_asset("wusong")


def build_jiangmenshen() -> dict[str, object]:
    """Build Jiang Menshen (exact 2.08m tall, barrel-chested brawler build, matching jiangmenshen-turnaround.jpg)."""
    reset_scene()
    pal = get_palette()
    root = make_empty("JiangMenShen_Root")

    # Pelvis pivot at Z = 1.08m (total height = 2.08m)
    pelvis = make_empty("Pelvis", location=(0.0, 0.0, 1.08), parent=root)

    # 1. Massive barrel torso (bare muscular chest + heavy brawler belly)
    bare_torso_rings = [
        ((0.0, 0.0, -0.04), 0.240, 0.190),
        ((0.0, 0.03, 0.08), 0.252, 0.212),
        ((0.0, 0.02, 0.24), 0.272, 0.205),
        ((0.0, 0.025, 0.42), 0.305, 0.212),
        ((0.0, 0.005, 0.56), 0.325, 0.185),
        ((0.0, -0.01, 0.65), 0.215, 0.142),
        ((0.0, -0.01, 0.70), 0.115, 0.108),
    ]
    create_loft("Jiang_BareTorso", bare_torso_rings, segments=24, mat=pal["skin_jiang"], parent=pelvis, subsurf=1)

    # 2. Dark indigo sleeveless open-front vest (深靛青无袖短褂)
    for sx in (-1, 1):
        side_vest_rings = [
            ((sx * 0.195, -0.01, -0.24), 0.115, 0.215),
            ((sx * 0.195, -0.01, -0.20), 0.115, 0.215),
            ((sx * 0.205, 0.00, 0.02), 0.118, 0.228),
            ((sx * 0.218, 0.00, 0.24), 0.124, 0.226),
            ((sx * 0.232, 0.00, 0.44), 0.132, 0.224),
            ((sx * 0.225, -0.01, 0.58), 0.128, 0.198),
            ((sx * 0.165, -0.01, 0.65), 0.105, 0.155),
        ]
        create_loft(f"Jiang_VestPanel_{sx:+d}", side_vest_rings, segments=18, mat=pal["indigo_vest"], parent=pelvis, subsurf=1)
    create_loft(
        "Jiang_VestBack",
        [
            ((0.0, -0.105, -0.24), 0.265, 0.125),
            ((0.0, -0.105, -0.20), 0.265, 0.125),
            ((0.0, -0.105, 0.16), 0.285, 0.130),
            ((0.0, -0.095, 0.50), 0.315, 0.128),
            ((0.0, -0.065, 0.64), 0.220, 0.105),
        ],
        segments=18,
        mat=pal["indigo_vest"],
        parent=pelvis,
        subsurf=1,
    )

    # 3. Dark-red waist sash + wide studded leather belt + hanging sash tails
    create_loft(
        "Jiang_WaistSash",
        [
            ((0.0, 0.015, -0.05), 0.268, 0.222),
            ((0.0, 0.018, 0.02), 0.272, 0.226),
            ((0.0, 0.015, 0.10), 0.270, 0.224),
        ],
        segments=24,
        mat=pal["sash_dark_red"],
        parent=pelvis,
        subsurf=1,
    )
    create_loft(
        "Jiang_LeatherBelt",
        [
            ((0.0, 0.018, -0.015), 0.278, 0.232),
            ((0.0, 0.018, 0.065), 0.278, 0.232),
        ],
        segments=24,
        mat=pal["leather_dark"],
        parent=pelvis,
    )
    stud_count = 16
    for i in range(stud_count):
        ang = 2.0 * math.pi * i / stud_count
        sx_p = 0.282 * math.cos(ang)
        sy_p = 0.018 + 0.236 * math.sin(ang)
        create_uv_sphere(f"Jiang_BeltStud_{i}", radius=0.014, location=(sx_p, sy_p, 0.025), mat=pal["bronze_stud"], parent=pelvis)
    create_uv_sphere("Jiang_SashKnot", radius=0.052, scale=(1.1, 0.9, 0.9), location=(-0.05, 0.235, 0.015), mat=pal["sash_dark_red"], parent=pelvis)
    for idx, (dx, length) in enumerate([(-0.028, 0.36), (0.030, 0.31)]):
        create_box(
            f"Jiang_SashTail_{idx}",
            size=(0.062, 0.020, length),
            location=(-0.05 + dx, 0.245, 0.00 - length * 0.5),
            rotation=(0.06, dx * 1.8, 0.0),
            mat=pal["sash_dark_red"],
            bevel=0.005,
            parent=pelvis,
        )

    # 4. Head pivot (Z = 0.65 relative to pelvis -> world 1.73m; crown reaches 2.08m)
    head = make_empty("Head", location=(0.0, 0.0, 0.65), parent=pelvis)
    create_cylinder("Jiang_Neck", 0.088, 0.082, 0.11, segments=16, location=(0.0, 0.0, 0.05), mat=pal["skin_jiang"], parent=head)
    head_rings = [
        ((0.0, 0.020, 0.095), 0.065, 0.072),
        ((0.0, 0.015, 0.145), 0.095, 0.102),
        ((0.0, 0.008, 0.205), 0.100, 0.112),
        ((0.0, 0.005, 0.265), 0.104, 0.116),
        ((0.0, -0.005, 0.320), 0.092, 0.104),
        ((0.0, -0.008, 0.350), 0.052, 0.060),  # 1.08 + 0.65 + 0.35 = 2.08m
    ]
    create_loft("Jiang_HeadMesh", head_rings, segments=20, mat=pal["skin_jiang"], parent=head, subsurf=1)
    create_box("Jiang_Brow", (0.114, 0.020, 0.022), (0.0, 0.103, 0.255), mat=pal["skin_jiang"], bevel=0.008, parent=head, smooth=True)
    for side, sx, rz in [("L", -0.038, 0.20), ("R", 0.038, -0.20)]:
        create_box(
            f"Jiang_Eyebrow_{side}",
            size=(0.048, 0.014, 0.013),
            location=(sx, 0.109, 0.258),
            rotation=(0.0, 0.0, rz),
            mat=pal["hair_dark"],
            bevel=0.003,
            parent=head,
            smooth=True,
        )
    create_uv_sphere(
        "Jiang_Beard",
        radius=0.095,
        scale=(0.98, 0.94, 0.52),
        location=(0.0, 0.044, 0.138),
        mat=pal["hair_dark"],
        parent=head,
    )
    create_box("Jiang_Nose", (0.026, 0.024, 0.044), (0.0, 0.110, 0.208), rotation=(-0.15, 0.0, 0.0), mat=pal["skin_jiang"], bevel=0.009, parent=head, smooth=True)
    for sx in (-1, 1):
        create_uv_sphere(f"Jiang_Ear_{sx:+d}", radius=0.022, scale=(0.45, 0.85, 1.35), location=(sx * 0.104, -0.004, 0.205), mat=pal["skin_jiang"], parent=head)
    create_uv_sphere("Jiang_Buzzcut", radius=0.098, scale=(1.02, 1.12, 0.70), location=(0.0, -0.012, 0.285), mat=pal["hair_dark"], parent=head)

    # 5. Massive bare muscular arms with natural martial elbow bend & seamless heavy brawler fists
    for side_name, sx in [("LeftArm", -1), ("RightArm", 1)]:
        arm = make_empty(side_name, location=(sx * 0.322, 0.0, 0.53), parent=pelvis)
        arm_rings = [
            ((0.0, 0.0, 0.05), 0.088, 0.090),
            ((sx * 0.024, 0.002, -0.02), 0.108, 0.105),  # deltoid
            ((sx * 0.042, 0.010, -0.18), 0.098, 0.100),  # thick bicep
            ((sx * 0.048, 0.018, -0.35), 0.084, 0.084),  # elbow joint
            ((sx * 0.046, 0.054, -0.50), 0.088, 0.086),  # massive forearm curving forward
            ((sx * 0.042, 0.092, -0.64), 0.062, 0.060),  # thick wrist
            ((sx * 0.040, 0.104, -0.68), 0.056, 0.054),  # wrist-palm overlap
        ]
        create_loft(f"Jiang_{side_name}_Mesh", arm_rings, segments=18, mat=pal["skin_jiang"], parent=arm, subsurf=1)
        _add_sculpted_fist(f"Jiang_{side_name}_Fist", (sx * 0.040, 0.102, -0.678), sx, 1.38, pal["skin_jiang"], arm)

    # 6. Heavy sturdy legs (pivoted at hips Z = 1.08, boots resting cleanly at Z = 0.0)
    for side_name, sx in [("LeftLeg", -1), ("RightLeg", 1)]:
        leg = make_empty(side_name, location=(sx * 0.165, 0.0, 1.08), parent=root)
        trouser_rings = [
            ((0.0, 0.0, 0.02), 0.148, 0.148),
            ((sx * 0.015, 0.0, -0.22), 0.162, 0.158),
            ((sx * 0.015, 0.0, -0.44), 0.150, 0.146),
            ((sx * 0.015, 0.0, -0.56), 0.120, 0.118),
        ]
        create_loft(f"Jiang_{side_name}_Trousers", trouser_rings, segments=18, mat=pal["trousers_brown"], parent=leg, subsurf=1)
        shin_rings = [
            ((sx * 0.015, 0.0, -0.54), 0.104, 0.106),
            ((sx * 0.015, -0.005, -0.74), 0.094, 0.098),
            ((sx * 0.015, 0.0, -0.96), 0.076, 0.080),
        ]
        create_loft(f"Jiang_{side_name}_Puttee", shin_rings, segments=16, mat=pal["boot_wrap"], parent=leg, subsurf=1)
        boot_rings = [
            ((sx * 0.015, 0.032, -1.08), 0.082, 0.162),
            ((sx * 0.015, 0.032, -1.02), 0.078, 0.154),
            ((sx * 0.015, 0.010, -0.96), 0.074, 0.095),
        ]
        create_loft(f"Jiang_{side_name}_Boot", boot_rings, segments=16, mat=pal["leather_dark"], parent=leg, subsurf=1)

    # Sculpt barrel chest, pectoral flare, deltoid/bicep bulk & vest cloth ripple
    def _jm_torso(co, t):
        pec = 1.0 + 0.07 * math.exp(-((t - 0.72) / 0.18) ** 2)
        if co.y > 0.0 and 0.55 < t < 0.85:
            co.y += 0.018 * math.sin((t - 0.55) / 0.30 * math.pi)
        co.x *= pec

    _sculpt_profile("Jiang_BareTorso", _jm_torso)
    for side_name in ("LeftArm", "RightArm"):
        _sculpt_profile(
            f"Jiang_{side_name}_Mesh",
            lambda co, t: (
                setattr(co, "x", co.x * (1.0 + 0.09 * math.exp(-((t - 0.84) / 0.15) ** 2) + 0.07 * math.exp(-((t - 0.58) / 0.16) ** 2))),
                setattr(co, "y", co.y * (1.0 + 0.09 * math.exp(-((t - 0.84) / 0.15) ** 2) + 0.07 * math.exp(-((t - 0.58) / 0.16) ** 2))),
            ),
        )
    for vn in ("Jiang_VestPanel_-1", "Jiang_VestPanel_+1", "Jiang_VestBack"):
        _sculpt_profile(
            vn,
            lambda co, t: (
                setattr(co, "x", co.x * (1.0 + 0.032 * (1.0 - t) * math.sin(math.atan2(co.y, co.x) * 6.0 + t * 5.0))),
                setattr(co, "y", co.y * (1.0 + 0.032 * (1.0 - t) * math.sin(math.atan2(co.y, co.x) * 6.0 + t * 5.0))),
            ),
        )

    _build_humanoid_rig("Rig_JiangMenshen", root, height=2.08, shoulder_w=0.32, hip_w=0.165)
    return export_asset("jiangmenshen")


def build_all_characters() -> list[dict[str, object]]:
    return [
        build_wusong(),
        build_jiangmenshen(),
    ]


if __name__ == "__main__":
    results = build_all_characters()
    for r in results:
        print(f"[CHAR] {r['name']}: {r['tris']} tris, H={r['height_m']}m, GLB {r['glb_bytes']:,} B")
