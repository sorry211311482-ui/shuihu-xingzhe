"""Build Kuaihuolin Northern Song Dynasty architecture:
(f1) zuixianju_gatehouse: modular tavern gatehouse with upturned flying eaves,
     timber corridor columns, wooden railings, ribbed ceramic tile roof, plaque, and 3 red wine banners.
(f2) arena_pillar: hard-cover timber pillar with carved stone column base & capital.
"""

from __future__ import annotations

import math
import sys
from pathlib import Path

import bpy
import bmesh

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from common import (
    PROJECT_ROOT,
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

TEXTURES_DIR = PROJECT_ROOT / "blender-assets" / "textures"


def _make_packed_image_mat(
    name: str,
    image_path: Path,
    roughness: float = 0.45,
    metallic: float = 0.0,
    coat_weight: float = 0.0,
) -> bpy.types.Material:
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat_weight
    if image_path.exists():
        img = bpy.data.images.load(str(image_path), check_existing=True)
        img.name = f"Tex_{name}"
        img.pack()
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        tex.extension = "CLIP"
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def _make_emissive_mat(
    name: str,
    base_color: tuple[float, float, float, float],
    emission_color: tuple[float, float, float, float],
    emission_strength: float,
    roughness: float = 0.65,
) -> bpy.types.Material:
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = base_color
    bsdf.inputs["Roughness"].default_value = roughness
    if "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = emission_color
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def _create_textured_plaque_face(
    name: str,
    width: float,
    height: float,
    location: tuple[float, float, float],
    rotation: tuple[float, float, float],
    mat: bpy.types.Material,
    parent: bpy.types.Object,
) -> bpy.types.Object:
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    v0 = bm.verts.new((-width * 0.5, 0.0, -height * 0.5))
    v1 = bm.verts.new((width * 0.5, 0.0, -height * 0.5))
    v2 = bm.verts.new((width * 0.5, 0.0, height * 0.5))
    v3 = bm.verts.new((-width * 0.5, 0.0, height * 0.5))
    face = bm.faces.new((v0, v1, v2, v3))
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for loop, uv in zip(face.loops, [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]):
        loop[uv_layer].uv = uv
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    link_obj(obj, parent)
    obj.location = location
    obj.rotation_euler = rotation
    assign_mat(obj, mat)
    return obj


def _apply_banner_planar_uv(obj: bpy.types.Object) -> None:
    """Assign upright XZ UVs on both front (-Y) and back (+Y) faces so 「酒」 reads cleanly from either side."""
    me = obj.data
    xs = [v.co.x for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    xmin, xmax = min(xs), max(xs)
    zmin, zmax = min(zs), max(zs)
    dx = max(xmax - xmin, 1e-5)
    dz = max(zmax - zmin, 1e-5)
    uv_layer = me.uv_layers.active or me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        is_back = poly.normal.y > 0.3
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            u = (co.x - xmin) / dx
            if is_back:
                u = 1.0 - u
            v = (co.z - zmin) / dz
            uv_layer.data[li].uv = (u, v)


def _create_stone_pillar_base(
    name: str,
    location: tuple[float, float, float],
    scale: float,
    pal: dict[str, bpy.types.Material],
    parent: bpy.types.Object,
) -> bpy.types.Object:
    """Two-tier Northern Song stone column plinth (square base + drum/lotus stone)."""
    grp = make_empty(name, location=location, parent=parent)
    # Lower square stone plinth
    create_box(
        f"{name}_Plinth",
        size=(1.12 * scale, 1.12 * scale, 0.22 * scale),
        location=(0.0, 0.0, 0.11 * scale),
        mat=pal["stone_dark"],
        bevel=0.025 * scale,
        parent=grp,
    )
    # Sculpted drum base (石柱础)
    drum_profile = [
        (0.54 * scale, 0.22 * scale),
        (0.56 * scale, 0.28 * scale),
        (0.52 * scale, 0.38 * scale),
        (0.45 * scale, 0.45 * scale),
        (0.42 * scale, 0.48 * scale),
    ]
    create_lathe(
        f"{name}_Drum",
        drum_profile,
        segments=16,
        mat=pal["stone_grey"],
        parent=grp,
        cap_bottom=True,
        cap_top=True,
    )
    return grp


def build_arena_pillar() -> dict[str, object]:
    """5.2m tall hard-cover arena timber pillar with carved stone base & Song capital."""
    reset_scene()
    pal = get_palette()
    root = make_empty("ArenaPillar_Root")

    _create_stone_pillar_base("Pillar_StoneBase", (0.0, 0.0, 0.0), scale=1.0, pal=pal, parent=root)

    # Iron reinforcement band at column foot
    create_cylinder(
        "Pillar_IronCollar",
        radius_bottom=0.435,
        radius_top=0.430,
        depth=0.16,
        segments=24,
        location=(0.0, 0.0, 0.56),
        mat=pal["iron_dark"],
        parent=root,
    )

    # Main tapered timber shaft (from z=0.48 to z=4.75)
    create_cylinder(
        "Pillar_Shaft",
        radius_bottom=0.415,
        radius_top=0.380,
        depth=4.27,
        segments=24,
        location=(0.0, 0.0, 0.48 + 4.27 * 0.5),
        mat=pal["wood_dark"],
        parent=root,
    )

    # Simplified Song Dougong capital (柱头斗拱)
    create_box("Pillar_Cap_Lower", (0.92, 0.92, 0.16), (0.0, 0.0, 4.82), mat=pal["wood_lacquer"], bevel=0.015, parent=root)
    create_box("Pillar_Cap_CrossA", (1.28, 0.30, 0.18), (0.0, 0.0, 4.98), mat=pal["wood_aged"], bevel=0.012, parent=root)
    create_box("Pillar_Cap_CrossB", (0.30, 1.28, 0.18), (0.0, 0.0, 4.98), mat=pal["wood_aged"], bevel=0.012, parent=root)
    create_box("Pillar_Cap_Top", (1.16, 1.16, 0.14), (0.0, 0.0, 5.13), mat=pal["wood_dark"], bevel=0.015, parent=root)

    return export_asset("arena_pillar")


def _build_curved_song_roof(
    name: str,
    width: float,
    depth: float,
    base_z: float,
    ridge_h: float,
    pal: dict[str, bpy.types.Material],
    parent: bpy.types.Object,
) -> None:
    """Create a Northern Song curved hip-and-gable roof with upturned flying eaves (飞檐翘角) and tile ribs."""
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()

    nx = 24
    ny = 12
    half_w = width * 0.5
    half_d = depth * 0.5

    grid_verts = []
    for ix in range(nx + 1):
        u = (ix / nx) * 2.0 - 1.0  # -1..1 along X
        x = u * half_w
        row = []
        for iy in range(ny + 1):
            v = (iy / ny) * 2.0 - 1.0  # -1..1 along Y
            y = v * half_d
            # Concave Song roof slope from ridge (v=0) to eaves (|v|=1)
            slope = (1.0 - abs(v)) ** 1.45
            # Upturned flying eave corners (飞檐翘角) strongest where |u| and |v| approach 1
            corner_lift = 0.58 * (abs(u) ** 3.2) * (abs(v) ** 2.0)
            # Slight graceful curve along ridge ends too
            ridge_lift = 0.16 * (abs(u) ** 2.6) * (1.0 - abs(v))
            z = base_z + ridge_h * slope + corner_lift + ridge_lift
            row.append(bm.verts.new((x, y, z)))
        grid_verts.append(row)

    for ix in range(nx):
        for iy in range(ny):
            v00 = grid_verts[ix][iy]
            v10 = grid_verts[ix + 1][iy]
            v11 = grid_verts[ix + 1][iy + 1]
            v01 = grid_verts[ix][iy + 1]
            bm.faces.new((v00, v10, v11, v01))

    # Give roof deck thickness via solidify-like extrusion downward
    geom = bmesh.ops.extrude_face_region(bm, geom=bm.faces[:])
    extruded_verts = [g for g in geom["geom"] if isinstance(g, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, verts=extruded_verts, vec=(0.0, 0.0, -0.18))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    roof_obj = bpy.data.objects.new(name, mesh)
    link_obj(roof_obj, parent)
    assign_mat(roof_obj, pal["roof_tile"])
    set_smooth(roof_obj, True)

    # Raised ceramic tile ribs (瓦垄) following the exact concave upturned roof surface
    rib_count = 27
    for r_i in range(rib_count):
        u = (r_i / (rib_count - 1)) * 2.0 - 1.0
        x = u * (half_w - 0.18)
        for side in (-1, 1):
            pts = []
            for step in range(6):
                v = side * (0.04 + 0.94 * (step / 5.0))
                y = v * half_d
                slope = (1.0 - abs(v)) ** 1.45
                corner_lift = 0.58 * (abs(u) ** 3.2) * (abs(v) ** 2.0)
                ridge_lift = 0.16 * (abs(u) ** 2.6) * (1.0 - abs(v))
                z = base_z + ridge_h * slope + corner_lift + ridge_lift + 0.035
                pts.append((x, y, z))
            create_tube_along_points(
                f"Roof_TileRib_{r_i}_{side:+d}",
                pts,
                radius=0.042,
                segments=6,
                closed=False,
                mat=pal["roof_tile"],
                parent=parent,
                smooth=False,
            )

    # Main roof ridge beam (正脊) + upturned ridge ornaments (鸱吻)
    create_box(
        "Roof_MainRidge",
        size=(width * 0.92, 0.28, 0.32),
        location=(0.0, 0.0, base_z + ridge_h + 0.12),
        mat=pal["stone_dark"],
        bevel=0.02,
        parent=parent,
    )
    for sx in (-1, 1):
        create_box(
            f"Roof_Chiwen_{sx:+d}",
            size=(0.34, 0.32, 0.62),
            location=(sx * (width * 0.46), 0.0, base_z + ridge_h + 0.38),
            rotation=(0.0, -sx * 0.25, 0.0),
            mat=pal["stone_grey"],
            bevel=0.03,
            parent=parent,
        )


def build_zuixianju_gatehouse() -> dict[str, object]:
    """Build Zuixianju (醉仙居) Northern Song tavern gatehouse facing -Y in Blender (= +Z in Three.js)."""
    reset_scene()
    pal = get_palette()
    root = make_empty("Zuixianju_Gatehouse_Root")

    # 1. Stone foundation plinth & front entrance steps (facing -Y)
    create_box("Gate_Plinth", (15.8, 4.2, 0.38), (0.0, 0.0, 0.19), mat=pal["stone_dark"], bevel=0.03, parent=root)
    for i, (d, h) in enumerate([(1.25, 0.12), (0.85, 0.24), (0.45, 0.36)]):
        create_box(
            f"Gate_Step_{i}",
            size=(4.6, d, 0.12),
            location=(0.0, -2.1 - d * 0.5 + 0.15, h - 0.06),
            mat=pal["stone_grey"],
            bevel=0.015,
            parent=root,
        )

    # 2. Timber corridor columns (front row at y=-1.65, back row at y=+1.65)
    col_xs = [-6.8, -4.1, -1.9, 1.9, 4.1, 6.8]
    for row_name, y_pos in [("Front", -1.65), ("Back", 1.65)]:
        for idx, x_pos in enumerate(col_xs):
            _create_stone_pillar_base(
                f"Gate_Base_{row_name}_{idx}",
                (x_pos, y_pos, 0.38),
                scale=0.58,
                pal=pal,
                parent=root,
            )
            create_cylinder(
                f"Gate_Col_{row_name}_{idx}",
                radius_bottom=0.22,
                radius_top=0.20,
                depth=3.75,
                segments=18,
                location=(x_pos, y_pos, 0.65 + 3.75 * 0.5),
                mat=pal["wood_lacquer"],
                parent=root,
            )
            # Bracket capital (斗拱)
            create_box(
                f"Gate_Dougong_{row_name}_{idx}",
                size=(0.68, 0.68, 0.26),
                location=(x_pos, y_pos, 4.46),
                mat=pal["wood_aged"],
                bevel=0.015,
                parent=root,
            )

    # 3. Back wall + side walls + central open doorway with wooden lattice doors
    create_box("Gate_BackWall_L", (5.2, 0.32, 4.1), (-4.4, 1.65, 2.43), mat=pal["wood_dark"], parent=root)
    create_box("Gate_BackWall_R", (5.2, 0.32, 4.1), (4.4, 1.65, 2.43), mat=pal["wood_dark"], parent=root)
    create_box("Gate_BackWall_Top", (3.8, 0.32, 1.3), (0.0, 1.65, 3.83), mat=pal["wood_dark"], parent=root)
    # Recessed dark tavern interior backdrop
    create_box("Gate_InteriorShadow", (3.7, 0.15, 2.9), (0.0, 1.85, 1.83), mat=pal["wood_plaque"], parent=root)
    # Ajar wooden double doors
    for sx in (-1, 1):
        create_box(
            f"Gate_Door_{sx:+d}",
            size=(1.15, 0.10, 2.85),
            location=(sx * 1.48, 1.25, 1.80),
            rotation=(0.0, 0.0, sx * 0.62),
            mat=pal["wood_aged"],
            bevel=0.01,
            parent=root,
        )

    # 4. Horizontal lintels & Song corridor beams (额枋)
    for y_b in (-1.65, 1.65):
        create_box(f"Gate_Lintel_Main_{y_b:+.2f}", (14.4, 0.32, 0.34), (0.0, y_b, 4.22), mat=pal["wood_lacquer"], bevel=0.015, parent=root)
        create_box(f"Gate_Lintel_Sub_{y_b:+.2f}", (14.0, 0.22, 0.20), (0.0, y_b, 3.72), mat=pal["wood_aged"], bevel=0.01, parent=root)

    # 5. Northern Song wooden corridor railings (栏杆) on left and right bays
    for bay_name, x0, x1 in [("L_Outer", -6.6, -4.3), ("L_Inner", -3.9, -2.1), ("R_Inner", 2.1, 3.9), ("R_Outer", 4.3, 6.6)]:
        cx = 0.5 * (x0 + x1)
        w = x1 - x0
        # Top handrail & bottom rail
        create_box(f"Rail_Top_{bay_name}", (w, 0.12, 0.09), (cx, -1.65, 1.28), mat=pal["wood_lacquer"], bevel=0.008, parent=root)
        create_box(f"Rail_Mid_{bay_name}", (w, 0.08, 0.06), (cx, -1.65, 0.92), mat=pal["wood_aged"], bevel=0.005, parent=root)
        create_box(f"Rail_Bot_{bay_name}", (w, 0.10, 0.08), (cx, -1.65, 0.54), mat=pal["wood_dark"], bevel=0.006, parent=root)
        # Vertical balusters
        n_bal = max(3, int(w / 0.36))
        for b_i in range(n_bal):
            bx = x0 + (b_i + 0.5) * (w / n_bal)
            create_box(f"Rail_Bal_{bay_name}_{b_i}", (0.06, 0.06, 0.72), (bx, -1.65, 0.91), mat=pal["wood_aged"], parent=root)

    # 6. Framed "醉仙居" tavern signboard plaque (匾额) centered on front lintel
    # Packed gold-leaf calligraphy PNG displays natively in Blender, Unity FBX, and Three.js GLB
    create_box("Gate_Plaque_Frame", (3.2, 0.16, 1.08), (0.0, -1.88, 3.95), rotation=(0.14, 0.0, 0.0), mat=pal["gold_trim"], bevel=0.018, parent=root)
    create_box("Gate_Plaque_Board", (2.92, 0.14, 0.84), (0.0, -1.91, 3.95), rotation=(0.14, 0.0, 0.0), mat=pal["wood_plaque"], bevel=0.01, parent=root)
    plaque_mat = _make_packed_image_mat(
        "Zuixianju_Plaque_Mat",
        TEXTURES_DIR / "zuixianju_plaque.png",
        roughness=0.30,
        metallic=0.30,
        coat_weight=0.45,
    )
    _create_textured_plaque_face(
        "Gate_Plaque_Calligraphy",
        width=2.88,
        height=0.82,
        location=(0.0, -1.992, 3.94),
        rotation=(0.14, 0.0, 0.0),
        mat=plaque_mat,
        parent=root,
    )
    plaque_anchor = make_empty("Gate_Plaque_TextAnchor", location=(0.0, -1.985, 3.94), parent=root)
    plaque_anchor.rotation_euler = (0.14, 0.0, 0.0)

    # 6b. Flanking Song-dynasty warm vermilion paper lanterns (暖红纸灯笼)
    lantern_paper = _make_emissive_mat(
        "Lantern_Paper_Mat",
        base_color=(0.76, 0.13, 0.06, 1.0),
        emission_color=(1.0, 0.28, 0.06, 1.0),
        emission_strength=1.8,
        roughness=0.65,
    )
    for side, lx in [("L", -2.05), ("R", 2.05)]:
        create_cylinder(
            f"Gate_Lantern_{side}_Cord",
            radius_bottom=0.014,
            radius_top=0.014,
            depth=0.52,
            segments=10,
            location=(lx, -2.02, 4.18),
            mat=pal["iron_dark"],
            parent=root,
        )
        create_uv_sphere(
            f"Gate_Lantern_{side}_Body",
            radius=0.21,
            scale=(0.95, 0.95, 1.38),
            location=(lx, -2.02, 3.68),
            mat=lantern_paper,
            parent=root,
        )
        for cz_off, tag in [(0.28, "TopCap"), (-0.28, "BotCap")]:
            create_cylinder(
                f"Gate_Lantern_{side}_{tag}",
                radius_bottom=0.11,
                radius_top=0.11,
                depth=0.055,
                segments=16,
                location=(lx, -2.02, 3.68 + cz_off),
                mat=pal["wood_plaque"],
                parent=root,
            )

    # 7. Curved Northern Song tiled roof with flying eaves (飞檐翘角 + 瓦顶)
    _build_curved_song_roof("Gate_Roof", width=17.4, depth=5.6, base_z=4.58, ridge_h=1.85, pal=pal, parent=root)

    # 8. 3 Red tavern wine banners (红幌酒旗) flanking the central plaque with packed 「酒·快活林」 calligraphy
    banner_mat = _make_packed_image_mat(
        "Jiu_Banner_Mat",
        TEXTURES_DIR / "jiu_banner.png",
        roughness=0.82,
        metallic=0.0,
    )
    banner_specs = [
        ("Banner_0", -5.4, -2.35, 4.18),
        ("Banner_1", -2.8, -2.38, 4.22),
        ("Banner_2", 5.4, -2.35, 4.18),
    ]
    for b_name, bx, by, bz in banner_specs:
        # Projecting flagpole
        create_cylinder(
            f"{b_name}_Pole",
            radius_bottom=0.032,
            radius_top=0.026,
            depth=1.15,
            segments=10,
            location=(bx, by + 0.45, bz + 0.06),
            rotation=(math.radians(82.0), 0.0, 0.0),
            mat=pal["bamboo"],
            parent=root,
        )
        # Pivot at top crossbar so rotating around X/Z sways the hanging cloth naturally
        pivot = make_empty(b_name, location=(bx, by, bz), parent=root)
        create_cylinder(
            f"{b_name}_Crossbar",
            radius_bottom=0.022,
            radius_top=0.022,
            depth=1.05,
            segments=10,
            location=(0.0, 0.0, 0.0),
            rotation=(0.0, math.pi * 0.5, 0.0),
            mat=pal["wood_aged"],
            parent=pivot,
        )
        # Cloth banner panel hanging downward (-Z in Blender = -Y in Three.js)
        cloth = create_box(
            f"{b_name}_Cloth",
            size=(0.88, 0.022, 1.75),
            location=(0.0, 0.0, -0.90),
            mat=banner_mat,
            parent=pivot,
        )
        _apply_banner_planar_uv(cloth)

    return export_asset("zuixianju_gatehouse")


def build_all_architecture() -> list[dict[str, object]]:
    return [
        build_zuixianju_gatehouse(),
        build_arena_pillar(),
    ]


if __name__ == "__main__":
    results = build_all_architecture()
    for r in results:
        print(f"[ARCH] {r['name']}: {r['tris']} tris, GLB {r['glb_bytes']:,} B")
