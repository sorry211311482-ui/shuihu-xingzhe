"""Build realistic-proportion, smooth-subdivided martial character base meshes:
(g1) wusong (1.80m): lean broad-shouldered martial artist, cross-collar linen tunic,
     rolled sleeves, vermilion waist sash with hanging tails, left-hip wine gourd
     (Socket_HipGourd), leather forearm bracers, slate trousers, wrapped boots,
     hair topknot & trailing headband.
(g2) jiangmenshen (2.08m): towering barrel-chested sumo/brawler build (~1.38x shoulder width),
     shaved head, bare muscular chest & arms, dark indigo sleeveless open vest,
     studded leather belt over dark-red sash with hanging tails, wide trousers,
     wrapped puttees & straw-leather boots.

Coordinate convention:
- Blender +Z up, +Y forward -> glTF/Three.js +Y up, -Z forward.
- Clean named pivot hierarchy (`Pelvis`, `Head`, `LeftArm`, `RightArm`, `LeftLeg`, `RightLeg`,
  `Socket_HipGourd`) so web-character-lab/app.js animates all 6 combat poses directly.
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
    add_subsurf,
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


def _add_hip_gourd(parent: bpy.types.Object, pal: dict[str, bpy.types.Material]) -> None:
    """Attach Wu Song's signature amber wine gourd at Socket_HipGourd (left hip = -X)."""
    socket = make_empty("Socket_HipGourd", location=(-0.225, -0.02, -0.04), parent=parent)
    socket.rotation_euler = (0.12, -0.26, 0.15)

    gourd_profile = [
        (0.024, -0.15),
        (0.056, -0.13),
        (0.078, -0.09),
        (0.082, -0.05),
        (0.064, -0.01),
        (0.032, 0.02),
        (0.048, 0.06),
        (0.050, 0.095),
        (0.028, 0.125),
        (0.016, 0.142),
    ]
    create_lathe("HipGourd_Body", gourd_profile, segments=24, mat=pal["gourd_amber"], parent=socket, cap_bottom=True, cap_top=True)
    create_cylinder("HipGourd_Stopper", 0.011, 0.014, 0.024, segments=12, location=(0.0, 0.0, 0.152), mat=pal["cork"], parent=socket)

    # Red cord around waist of gourd
    pts = [(0.036 * math.cos(2 * math.pi * i / 20), 0.036 * math.sin(2 * math.pi * i / 20), 0.022) for i in range(20)]
    create_tube_along_points("HipGourd_Cord", pts, radius=0.005, segments=8, closed=True, mat=pal["red_cord"], parent=socket)


def build_wusong() -> dict[str, object]:
    """Build Wu Song (1.80m tall, athletic build, matching wusong-turnaround.jpg)."""
    reset_scene()
    pal = get_palette()
    root = make_empty("WuSong_Root")

    # Pelvis pivot at Z = 0.94m (total height = 1.80m)
    pelvis = make_empty("Pelvis", location=(0.0, 0.0, 0.94), parent=root)

    # 1. Torso: cross-collar coarse linen tunic (粗麻素白短打) with athletic V-taper
    torso_rings = [
        ((0.0, 0.0, -0.20), 0.215, 0.145),  # crisp flared tunic hem mid-thigh
        ((0.0, 0.0, -0.17), 0.212, 0.145),
        ((0.0, 0.0, -0.08), 0.195, 0.138),
        ((0.0, 0.0, 0.02), 0.168, 0.126),   # narrow cinched waist
        ((0.0, 0.0, 0.14), 0.188, 0.136),   # ribcage
        ((0.0, 0.0, 0.29), 0.228, 0.148),   # athletic chest
        ((0.0, 0.0, 0.43), 0.242, 0.138),   # broad shoulders
        ((0.0, 0.0, 0.50), 0.175, 0.112),   # trapezius / collar base
        ((0.0, 0.0, 0.54), 0.082, 0.082),   # neck opening
    ]
    create_loft("WuSong_TunicTorso", torso_rings, segments=24, mat=pal["linen_tunic"], parent=pelvis, subsurf=1)

    # Exposed V-neck chest skin + cross-collar lapel bands
    create_loft(
        "WuSong_ChestV",
        [
            ((0.0, 0.115, 0.36), 0.045, 0.032),
            ((0.0, 0.105, 0.45), 0.068, 0.045),
            ((0.0, 0.075, 0.54), 0.062, 0.055),
        ],
        segments=16,
        mat=pal["skin_wusong"],
        parent=pelvis,
        subsurf=1,
    )
    # Crossed lapel folds (left over right)
    create_tube_along_points(
        "WuSong_Lapel_L",
        [(-0.075, 0.095, 0.52), (-0.042, 0.142, 0.38), (0.045, 0.148, 0.20), (0.105, 0.128, 0.04)],
        radius=0.018,
        segments=8,
        mat=pal["linen_tunic"],
        parent=pelvis,
    )
    create_tube_along_points(
        "WuSong_Lapel_R",
        [(0.075, 0.095, 0.52), (0.045, 0.140, 0.38), (0.005, 0.142, 0.27)],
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

    # Left hip gourd
    _add_hip_gourd(pelvis, pal)

    # 3. Head pivot (neck at Z = 0.52 relative to pelvis -> world 1.46m; top of head ~1.76m, bun ~1.80m)
    head = make_empty("Head", location=(0.0, 0.0, 0.52), parent=pelvis)
    # Neck
    create_cylinder("WuSong_Neck", 0.058, 0.054, 0.11, segments=16, location=(0.0, 0.0, 0.055), mat=pal["skin_wusong"], parent=head)
    # Sculpted realistic head loft (chin to crown)
    head_rings = [
        ((0.0, 0.015, 0.095), 0.042, 0.052),  # chin
        ((0.0, 0.012, 0.135), 0.068, 0.082),  # jaw
        ((0.0, 0.005, 0.185), 0.078, 0.095),  # cheekbones
        ((0.0, 0.000, 0.235), 0.082, 0.100),  # brow
        ((0.0, -0.005, 0.285), 0.075, 0.092), # upper skull
        ((0.0, -0.008, 0.315), 0.045, 0.055), # crown
    ]
    create_loft("WuSong_HeadMesh", head_rings, segments=20, mat=pal["skin_wusong"], parent=head, subsurf=1)
    # Nose bridge & brow definition
    create_box("WuSong_Nose", (0.020, 0.028, 0.044), (0.0, 0.098, 0.185), rotation=(-0.18, 0.0, 0.0), mat=pal["skin_wusong"], bevel=0.007, parent=head, smooth=True)
    # Hair cap & topknot bun (发髻) reaching 1.80m
    create_uv_sphere("WuSong_HairCap", radius=0.086, scale=(0.98, 1.12, 0.82), location=(0.0, -0.010, 0.255), mat=pal["hair_dark"], parent=head)
    create_uv_sphere("WuSong_HairBun", radius=0.036, scale=(1.0, 1.0, 0.88), location=(0.0, -0.018, 0.338), mat=pal["hair_dark"], parent=head)
    # Dark grey cloth headband (抹额) + 2 trailing ties behind head
    hb_rings = [
        ((0.0, -0.003, 0.222), 0.088, 0.105),
        ((0.0, -0.003, 0.262), 0.087, 0.104),
    ]
    create_loft("WuSong_Headband", hb_rings, segments=24, mat=pal["headband_grey"], parent=head, cap_start=False, cap_end=False)
    for sx in (-1, 1):
        create_box(
            f"WuSong_HeadbandTie_{sx:+d}",
            size=(0.026, 0.012, 0.15),
            location=(sx * 0.018, -0.112, 0.175),
            rotation=(-0.15, sx * 0.12, 0.0),
            mat=pal["headband_grey"],
            bevel=0.003,
            parent=head,
        )

    # 4. Left & Right Arms (pivoted at shoulders, extending downward -Z in Blender = -Y in Three.js)
    for side_name, sx in [("LeftArm", -1), ("RightArm", 1)]:
        arm = make_empty(side_name, location=(sx * 0.222, 0.0, 0.42), parent=pelvis)
        # Rolled-up linen sleeve (shoulder to mid-bicep)
        sleeve_rings = [
            ((0.0, 0.0, 0.03), 0.078, 0.078),
            ((sx * 0.020, 0.0, -0.07), 0.076, 0.076),
            ((sx * 0.032, 0.0, -0.21), 0.068, 0.068),
            ((sx * 0.035, 0.0, -0.25), 0.075, 0.075),  # rolled cuff lip
        ]
        create_loft(f"WuSong_{side_name}_Sleeve", sleeve_rings, segments=16, mat=pal["linen_tunic"], parent=arm, subsurf=1)
        # Muscular bare lower bicep & forearm
        forearm_rings = [
            ((sx * 0.032, 0.0, -0.24), 0.056, 0.056),
            ((sx * 0.034, 0.0, -0.34), 0.050, 0.050),  # elbow
            ((sx * 0.036, 0.01, -0.44), 0.052, 0.050), # upper forearm
            ((sx * 0.036, 0.015, -0.58), 0.038, 0.036), # wrist
        ]
        create_loft(f"WuSong_{side_name}_Skin", forearm_rings, segments=16, mat=pal["skin_wusong"], parent=arm, subsurf=1)
        # Weathered leather wrapped bracer (护腕)
        bracer_rings = [
            ((sx * 0.036, 0.012, -0.43), 0.055, 0.053),
            ((sx * 0.036, 0.015, -0.56), 0.044, 0.042),
        ]
        create_loft(f"WuSong_{side_name}_Bracer", bracer_rings, segments=16, mat=pal["leather_dark"], parent=arm, subsurf=1)
        # Sculpted martial fist/hand
        create_uv_sphere(
            f"WuSong_{side_name}_Hand",
            radius=0.044,
            scale=(0.82, 1.05, 1.25),
            location=(sx * 0.036, 0.022, -0.635),
            mat=pal["skin_wusong"],
            parent=arm,
        )

    # 5. Left & Right Legs (pivoted at hips Z = 0.94, extending down to Z = 0.0)
    for side_name, sx in [("LeftLeg", -1), ("RightLeg", 1)]:
        leg = make_empty(side_name, location=(sx * 0.115, 0.0, 0.94), parent=root)
        # Loose slate-grey martial trousers (冷灰扎裤)
        trouser_rings = [
            ((0.0, 0.0, 0.02), 0.105, 0.105),
            ((sx * 0.01, 0.0, -0.18), 0.115, 0.112),  # baggy thigh
            ((sx * 0.01, 0.0, -0.38), 0.108, 0.106),  # knee gather
            ((sx * 0.01, 0.0, -0.48), 0.088, 0.088),  # tucked into puttees
        ]
        create_loft(f"WuSong_{side_name}_Trousers", trouser_rings, segments=18, mat=pal["trousers_slate"], parent=leg, subsurf=1)
        # Wrapped shin puttees (麻布裹靴)
        shin_rings = [
            ((sx * 0.01, 0.0, -0.46), 0.078, 0.080),
            ((sx * 0.01, -0.005, -0.64), 0.070, 0.074),
            ((sx * 0.01, 0.0, -0.84), 0.056, 0.060),
        ]
        create_loft(f"WuSong_{side_name}_Puttee", shin_rings, segments=16, mat=pal["boot_wrap"], parent=leg, subsurf=1)
        # Martial cloth-leather boot resting cleanly at Z = 0 (-0.94 relative to hip)
        boot_rings = [
            ((sx * 0.01, 0.025, -0.94), 0.060, 0.132),
            ((sx * 0.01, 0.025, -0.89), 0.058, 0.125),
            ((sx * 0.01, 0.008, -0.84), 0.055, 0.075),
        ]
        create_loft(f"WuSong_{side_name}_Boot", boot_rings, segments=16, mat=pal["leather_dark"], parent=leg, subsurf=1)

    return export_asset("wusong")


def build_jiangmenshen() -> dict[str, object]:
    """Build Jiang Menshen (2.08m tall, barrel-chested brawler build, matching jiangmenshen-turnaround.jpg)."""
    reset_scene()
    pal = get_palette()
    root = make_empty("JiangMenShen_Root")

    # Pelvis pivot at Z = 1.08m (total height = 2.08m)
    pelvis = make_empty("Pelvis", location=(0.0, 0.0, 1.08), parent=root)

    # 1. Massive barrel torso (bare chest + heavy belly, broad flat muscular pecs)
    bare_torso_rings = [
        ((0.0, 0.0, -0.04), 0.240, 0.190),  # heavy waist
        ((0.0, 0.03, 0.08), 0.252, 0.212),  # protruding brawler belly
        ((0.0, 0.02, 0.24), 0.272, 0.205),  # lower chest
        ((0.0, 0.025, 0.42), 0.305, 0.212), # broad barrel chest
        ((0.0, 0.005, 0.56), 0.325, 0.185), # massive shoulders (~0.65m wide!)
        ((0.0, -0.01, 0.65), 0.215, 0.142), # thick trapezius
        ((0.0, -0.01, 0.70), 0.115, 0.108), # thick bull neck base
    ]
    create_loft("Jiang_BareTorso", bare_torso_rings, segments=24, mat=pal["skin_jiang"], parent=pelvis, subsurf=1)

    # 2. Dark indigo sleeveless open-front vest (深靛青无袖短褂) cleanly wrapping shoulders & sides
    # while leaving the broad center chest (x in [-0.12, +0.12]) bare!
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
    # Solid vest back joining left and right panels smoothly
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

    # 3. Dark-red waist sash (暗朱腰巾) + wide studded leather belt (钉扣宽皮带)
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
    # Bronze rivets/studs around the leather belt
    stud_count = 16
    for i in range(stud_count):
        ang = 2.0 * math.pi * i / stud_count
        sx_p = 0.282 * math.cos(ang)
        sy_p = 0.018 + 0.236 * math.sin(ang)
        create_uv_sphere(f"Jiang_BeltStud_{i}", radius=0.014, location=(sx_p, sy_p, 0.025), mat=pal["bronze_stud"], parent=pelvis)
    # Front red sash knot & hanging tails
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
        ((0.0, 0.020, 0.095), 0.065, 0.072),  # heavy square chin
        ((0.0, 0.015, 0.145), 0.095, 0.102),  # broad jaw
        ((0.0, 0.008, 0.205), 0.100, 0.112),  # cheeks
        ((0.0, 0.005, 0.265), 0.104, 0.116),  # prominent brow
        ((0.0, -0.005, 0.320), 0.092, 0.104), # skull
        ((0.0, -0.008, 0.350), 0.052, 0.060), # crown (1.08 + 0.65 + 0.35 = 2.08m!)
    ]
    create_loft("Jiang_HeadMesh", head_rings, segments=20, mat=pal["skin_jiang"], parent=head, subsurf=1)
    # Heavy brow ridge & nose (proportionally integrated)
    create_box("Jiang_Brow", (0.118, 0.022, 0.022), (0.0, 0.104, 0.255), mat=pal["skin_jiang"], bevel=0.008, parent=head, smooth=True)
    create_box("Jiang_Nose", (0.026, 0.026, 0.044), (0.0, 0.112, 0.208), rotation=(-0.15, 0.0, 0.0), mat=pal["skin_jiang"], bevel=0.009, parent=head, smooth=True)
    # Buzzcut hair cap
    create_uv_sphere("Jiang_Buzzcut", radius=0.098, scale=(1.02, 1.12, 0.72), location=(0.0, -0.012, 0.290), mat=pal["hair_dark"], parent=head)

    # 5. Massive bare muscular arms (pivoted at shoulders, integrated deltoid-to-bicep loft)
    for side_name, sx in [("LeftArm", -1), ("RightArm", 1)]:
        arm = make_empty(side_name, location=(sx * 0.325, 0.0, 0.53), parent=pelvis)
        # Integrated deltoid + bicep + forearm loft (smooth muscular transition)
        arm_rings = [
            ((0.0, 0.0, 0.05), 0.085, 0.088),
            ((sx * 0.022, 0.0, -0.02), 0.106, 0.104),    # rounded deltoid
            ((sx * 0.038, 0.005, -0.18), 0.098, 0.100),  # thick bicep
            ((sx * 0.044, 0.005, -0.35), 0.082, 0.082),  # elbow
            ((sx * 0.048, 0.015, -0.49), 0.088, 0.086),  # massive forearm
            ((sx * 0.050, 0.022, -0.66), 0.062, 0.060),  # thick wrist
        ]
        create_loft(f"Jiang_{side_name}_Mesh", arm_rings, segments=18, mat=pal["skin_jiang"], parent=arm, subsurf=1)
        # Heavy brawler fist
        create_uv_sphere(
            f"Jiang_{side_name}_Fist",
            radius=0.066,
            scale=(0.95, 1.05, 1.18),
            location=(sx * 0.050, 0.030, -0.73),
            mat=pal["skin_jiang"],
            parent=arm,
        )

    # 6. Heavy sturdy legs (pivoted at hips Z = 1.08, extending down to Z = 0.0)
    for side_name, sx in [("LeftLeg", -1), ("RightLeg", 1)]:
        leg = make_empty(side_name, location=(sx * 0.165, 0.0, 1.08), parent=root)
        # Wide earthy-brown brawler trousers
        trouser_rings = [
            ((0.0, 0.0, 0.02), 0.148, 0.148),
            ((sx * 0.015, 0.0, -0.22), 0.162, 0.158),
            ((sx * 0.015, 0.0, -0.44), 0.150, 0.146),
            ((sx * 0.015, 0.0, -0.56), 0.120, 0.118),
        ]
        create_loft(f"Jiang_{side_name}_Trousers", trouser_rings, segments=18, mat=pal["trousers_brown"], parent=leg, subsurf=1)
        # Wrapped puttees (绑腿)
        shin_rings = [
            ((sx * 0.015, 0.0, -0.54), 0.104, 0.106),
            ((sx * 0.015, -0.005, -0.74), 0.094, 0.098),
            ((sx * 0.015, 0.0, -0.96), 0.076, 0.080),
        ]
        create_loft(f"Jiang_{side_name}_Puttee", shin_rings, segments=16, mat=pal["boot_wrap"], parent=leg, subsurf=1)
        # Sturdy straw-leather boots resting at Z = 0 (-1.08 relative to hip)
        boot_rings = [
            ((sx * 0.015, 0.032, -1.08), 0.082, 0.162),
            ((sx * 0.015, 0.032, -1.02), 0.078, 0.154),
            ((sx * 0.015, 0.010, -0.96), 0.074, 0.095),
        ]
        create_loft(f"Jiang_{side_name}_Boot", boot_rings, segments=16, mat=pal["leather_dark"], parent=leg, subsurf=1)

    return export_asset("jiangmenshen")


def build_all_characters() -> list[dict[str, object]]:
    return [
        build_wusong(),
        build_jiangmenshen(),
    ]


if __name__ == "__main__":
    results = build_all_characters()
    for r in results:
        print(f"[CHAR] {r['name']}: {r['tris']} tris, GLB {r['glb_bytes']:,} B")
