"""Build M3 expansion assets for 《行者》:
1. qimei_staff: Wu Song's signature 1.85m iron-bound hardwood staff (齐眉哨棒)
2. xingzhe_blade: 0.95m Song-dynasty broadsword/jiedao (行者戒刀) with brass guard & wrapped hilt
3. wine_stall_awning: 4.2m 「无三不过望」 street tea/wine stall (bamboo awning, counter, jars, bowls, banner)
"""

from __future__ import annotations

import math
import sys
from pathlib import Path

import bmesh
import bpy

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from common import (
    PROJECT_ROOT,
    assign_mat,
    create_box,
    create_cylinder,
    create_lathe,
    create_loft,
    create_tube_along_points,
    create_uv_sphere,
    export_asset,
    get_palette,
    link_obj,
    make_empty,
    reset_scene,
    set_smooth,
)

TEXTURES_DIR = PROJECT_ROOT / "blender-assets" / "textures"


def _make_mat(name: str, color, roughness: float = 0.65, metallic: float = 0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = color
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    return m


def _make_packed_banner_mat(name: str, path: Path):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.85
    if path.exists():
        img = bpy.data.images.load(str(path), check_existing=True)
        img.name = f"Tex_{name}"
        img.pack()
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        tex.extension = "CLIP"
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return m


def build_qimei_staff() -> dict[str, object]:
    """1.85m hardwood eyebrow-height martial staff with iron ferrules & hemp grip wrap."""
    reset_scene()
    pal = get_palette()
    root = make_empty("QimeiStaff_Root")
    staff_wood = _make_mat("Staff_Hardwood", (0.34, 0.21, 0.11, 1.0), roughness=0.58)
    hemp_wrap = _make_mat("Staff_HempWrap", (0.64, 0.54, 0.36, 1.0), roughness=0.88)

    # Vertical along Z (0..1.85m) so ground-to-height matches conventions
    create_cylinder("Staff_Shaft", 0.022, 0.020, 1.81, segments=16, location=(0.0, 0.0, 0.925), mat=staff_wood, parent=root)

    # Iron butt cap, tip cap, and 2 reinforcement ferrules
    for tag, z, h, r in [
        ("TipCap", 1.835, 0.030, 0.023),
        ("BotCap", 0.018, 0.036, 0.025),
        ("Ferrule_Upper", 1.38, 0.032, 0.024),
        ("Ferrule_Lower", 0.48, 0.032, 0.024),
    ]:
        create_cylinder(f"Staff_{tag}", r, r * 0.96, h, segments=16, location=(0.0, 0.0, z), mat=pal["iron_dark"], parent=root)

    # Central braided hemp grip wraps
    for i in range(9):
        zc = 0.78 + i * 0.036
        create_cylinder(f"Staff_GripRing_{i}", 0.025, 0.025, 0.024, segments=14, location=(0.0, 0.0, zc), mat=hemp_wrap, parent=root)

    return export_asset("qimei_staff")


def build_xingzhe_blade() -> dict[str, object]:
    """0.95m Song-dynasty jiedao/broadsword (行者戒刀) with curved thick spine blade, brass guard & cord hilt."""
    reset_scene()
    pal = get_palette()
    root = make_empty("XingzheBlade_Root")
    steel_mat = _make_mat("Blade_ForgedSteel", (0.64, 0.66, 0.69, 1.0), roughness=0.26, metallic=0.92)
    brass_mat = _make_mat("Blade_AgedBrass", (0.72, 0.54, 0.24, 1.0), roughness=0.34, metallic=0.86)
    cord_mat = _make_mat("Blade_GripCord", (0.48, 0.14, 0.12, 1.0), roughness=0.82)

    # Pommel ring + handle (z=0.0..0.24)
    create_cylinder("Blade_Pommel", 0.026, 0.022, 0.04, segments=14, location=(0.0, 0.0, 0.02), mat=brass_mat, parent=root)
    create_cylinder("Blade_Hilt", 0.017, 0.019, 0.20, segments=12, location=(0.0, 0.0, 0.14), mat=cord_mat, parent=root)
    for i in range(7):
        create_cylinder(f"Blade_HiltBand_{i}", 0.020, 0.020, 0.014, segments=12, location=(0.0, 0.0, 0.065 + i * 0.026), mat=pal["leather_dark"], parent=root)

    # Brass oval guard (护手)
    create_box("Blade_Guard", (0.115, 0.056, 0.022), (0.0, 0.0, 0.252), mat=brass_mat, bevel=0.008, parent=root, smooth=True)
    create_cylinder("Blade_Habaki", 0.026, 0.024, 0.035, segments=12, location=(0.0, 0.0, 0.278), mat=brass_mat, parent=root)

    # Gently curved broad willow-leaf steel blade (z=0.28..0.95)
    mesh = bpy.data.meshes.new("Blade_Steel")
    bm = bmesh.new()
    segs = 12
    rings = []
    for i in range(segs + 1):
        t = i / segs
        z = 0.28 + t * 0.67
        curve_y = 0.038 * (t ** 2.1)
        width_y = 0.036 + 0.022 * math.sin(t * math.pi * 0.85) if t < 0.9 else 0.056 * ((1.0 - t) / 0.1 + 0.08)
        thick_x = 0.009 * (1.0 - 0.55 * t)
        # 4-point asymmetric diamond cross section (thick spine at -Y, razor edge at +Y)
        v_back_l = bm.verts.new((-thick_x, curve_y - width_y * 0.45, z))
        v_back_r = bm.verts.new((thick_x, curve_y - width_y * 0.45, z))
        v_mid_r = bm.verts.new((thick_x * 0.85, curve_y + width_y * 0.08, z))
        v_edge = bm.verts.new((0.0, curve_y + width_y * 0.62, z))
        v_mid_l = bm.verts.new((-thick_x * 0.85, curve_y + width_y * 0.08, z))
        rings.append([v_back_l, v_back_r, v_mid_r, v_edge, v_mid_l])

    for i in range(segs):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(5):
            kn = (k + 1) % 5
            bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    blade_obj = bpy.data.objects.new("Blade_Steel", mesh)
    link_obj(blade_obj, root)
    assign_mat(blade_obj, steel_mat)
    set_smooth(blade_obj, False)

    return export_asset("xingzhe_blade")


def build_wine_stall_awning() -> dict[str, object]:
    """4.2m 「无三不过望」 street tea/wine stall kit (bamboo frame, sloped cloth canopy, counter, jars, banner)."""
    reset_scene()
    pal = get_palette()
    root = make_empty("WineStall_Root")
    canopy_mat = _make_mat("Stall_CanopyHemp", (0.72, 0.63, 0.46, 1.0), roughness=0.90)
    banner_mat = _make_packed_banner_mat("Wusan_Banner_Mat", TEXTURES_DIR / "wusan_banner.png")

    # 4 bamboo corner poles (front taller for shed slope)
    for tag, x, y, h in [
        ("FL", -1.9, -0.85, 2.75),
        ("FR", 1.9, -0.85, 2.75),
        ("BL", -1.9, 0.85, 2.25),
        ("BR", 1.9, 0.85, 2.25),
    ]:
        create_cylinder(f"Stall_Pole_{tag}", 0.045, 0.038, h, segments=10, location=(x, y, h * 0.5), mat=pal["bamboo"], parent=root)

    # Crossbeams
    create_cylinder("Stall_Beam_Front", 0.036, 0.036, 4.2, segments=10, location=(0.0, -0.85, 2.72), rotation=(0.0, math.pi * 0.5, 0.0), mat=pal["bamboo"], parent=root)
    create_cylinder("Stall_Beam_Back", 0.036, 0.036, 4.2, segments=10, location=(0.0, 0.85, 2.22), rotation=(0.0, math.pi * 0.5, 0.0), mat=pal["bamboo"], parent=root)

    # Sloped hemp cloth awning roof
    create_box("Stall_Canopy", (4.35, 2.25, 0.05), (0.0, 0.0, 2.52), rotation=(-0.28, 0.0, 0.0), mat=canopy_mat, bevel=0.01, parent=root)
    # Front drooping eaves valance
    create_box("Stall_Valance", (4.35, 0.03, 0.34), (0.0, -1.06, 2.60), mat=pal["banner_red"], parent=root)

    # Wooden serving counter + legs
    create_box("Stall_CounterTop", (3.2, 0.72, 0.06), (0.0, -0.35, 0.92), mat=pal["wood_aged"], bevel=0.01, parent=root)
    create_box("Stall_CounterFront", (3.08, 0.05, 0.84), (0.0, -0.66, 0.46), mat=pal["wood_dark"], parent=root)
    for sx in (-1.45, 1.45):
        create_box(f"Stall_CounterSide_{sx:+.2f}", (0.06, 0.64, 0.88), (sx, -0.35, 0.44), mat=pal["wood_dark"], parent=root)

    # 3 ceramic bowls & 2 wine jugs on counter
    porcelain = _make_mat("Stall_Bowl", (0.76, 0.72, 0.62, 1.0), roughness=0.28)
    for i, bx in enumerate([-0.9, -0.62, -0.34]):
        create_lathe(
            f"Stall_Bowl_{i}",
            [(0.04, 0.0), (0.06, 0.025), (0.082, 0.072), (0.072, 0.074), (0.032, 0.012)],
            segments=14,
            mat=porcelain,
            parent=root,
            cap_bottom=True,
        ).location = (bx, -0.32, 0.95)
    for i, jx in enumerate([0.75, 1.12]):
        create_lathe(
            f"Stall_WineJug_{i}",
            [(0.06, 0.0), (0.12, 0.09), (0.13, 0.19), (0.07, 0.28), (0.08, 0.31), (0.055, 0.31)],
            segments=16,
            mat=pal["vat_glaze"],
            parent=root,
            cap_bottom=True,
        ).location = (jx, -0.32, 0.95)

    # Projecting pole + hanging 「无三不过望」 vertical hemp banner
    create_cylinder("Stall_BannerPole", 0.024, 0.020, 0.85, segments=8, location=(2.25, -0.85, 2.74), rotation=(0.0, math.pi * 0.5, 0.0), mat=pal["bamboo"], parent=root)
    banner = create_box("Stall_WusanBanner", (0.58, 0.022, 1.54), (2.34, -0.85, 1.94), mat=banner_mat, parent=root)
    me = banner.data
    xs = [v.co.x for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    dx = max(max(xs) - min(xs), 1e-5)
    dz = max(max(zs) - min(zs), 1e-5)
    uv_layer = me.uv_layers.active or me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        is_back = poly.normal.y > 0.3
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            u = (co.x - min(xs)) / dx
            if is_back:
                u = 1.0 - u
            v = (co.z - min(zs)) / dz
            uv_layer.data[li].uv = (u, v)

    return export_asset("wine_stall_awning")


def build_all_m3_extras() -> list[dict[str, object]]:
    return [
        build_qimei_staff(),
        build_xingzhe_blade(),
        build_wine_stall_awning(),
    ]


if __name__ == "__main__":
    import json
    from common import EXPORT_DIR
    out = build_all_m3_extras()
    manifest_path = EXPORT_DIR / "manifest.json"
    existing = json.loads(manifest_path.read_text(encoding="utf-8")) if manifest_path.exists() else []
    new_names = {r["name"] for r in out}
    merged = [x for x in existing if x.get("name") not in new_names] + out
    manifest_path.write_text(json.dumps(merged, indent=2, ensure_ascii=False), encoding="utf-8")
    for r in out:
        print(f"[M3] {r['name']}: H={r['height_m']}m, {r['tris']} tris, GLB {r['glb_bytes']:,} B")
