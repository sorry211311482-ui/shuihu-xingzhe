"""Shared procedural modeling, material, and export utilities for Blender 5.1.2."""

from __future__ import annotations

import math
import os
import shutil
from pathlib import Path
from typing import Iterable, Sequence

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector


PROJECT_ROOT = Path(__file__).resolve().parents[2]
BLEND_DIR = PROJECT_ROOT / "blender-assets" / "blend"
EXPORT_DIR = PROJECT_ROOT / "blender-assets" / "exports"
WEB_MODELS_DIR = PROJECT_ROOT / "web-character-lab" / "assets" / "models"


def ensure_dirs() -> None:
    BLEND_DIR.mkdir(parents=True, exist_ok=True)
    EXPORT_DIR.mkdir(parents=True, exist_ok=True)
    WEB_MODELS_DIR.mkdir(parents=True, exist_ok=True)


def reset_scene() -> None:
    """Clear all objects, meshes, materials, and collections for a clean build."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0


def hex_to_linear_rgba(hex_color: str, alpha: float = 1.0) -> tuple[float, float, float, float]:
    h = hex_color.lstrip("#")
    r = int(h[0:2], 16) / 255.0
    g = int(h[2:4], 16) / 255.0
    b = int(h[4:6], 16) / 255.0

    def srgb_to_linear(c: float) -> float:
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

    return (srgb_to_linear(r), srgb_to_linear(g), srgb_to_linear(b), alpha)


def make_material(
    name: str,
    hex_color: str,
    roughness: float = 0.75,
    metallic: float = 0.0,
    alpha: float = 1.0,
    specular: float = 0.5,
    coat: float = 0.0,
    double_sided: bool = False,
) -> bpy.types.Material:
    """Create a glTF-2.0-friendly Principled BSDF material."""
    existing = bpy.data.materials.get(name)
    if existing is not None:
        return existing

    mat = bpy.data.materials.new(name=name)
    if mat.node_tree is None:
        mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf is None:
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")

    bsdf.inputs["Base Color"].default_value = hex_to_linear_rgba(hex_color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = specular
    if "Coat Weight" in bsdf.inputs and coat > 0.0:
        bsdf.inputs["Coat Weight"].default_value = coat
        bsdf.inputs["Coat Roughness"].default_value = max(0.08, roughness * 0.4)
    if alpha < 1.0:
        bsdf.inputs["Alpha"].default_value = alpha
        if hasattr(mat, "blend_method"):
            mat.blend_method = "BLEND"

    mat.use_backface_culling = not double_sided
    return mat


def get_palette() -> dict[str, bpy.types.Material]:
    """Kuaihuolin unified PBR material palette aligned with reference sheets."""
    return {
        # Ceramics & Liquids
        "vat_glaze": make_material("M_VatGlaze", "#412517", roughness=0.30, metallic=0.04, specular=0.65, coat=0.45),
        "vat_clay_edge": make_material("M_VatClayEdge", "#634330", roughness=0.82),
        "jar_clay": make_material("M_JarClay", "#6e584a", roughness=0.74),
        "bowl_ceramic": make_material("M_BowlCeramic", "#7e7564", roughness=0.42, coat=0.20),
        "wine_liquid": make_material("M_WineLiquid", "#c98b32", roughness=0.10, metallic=0.05, alpha=0.78, specular=0.8),
        # Cloth & Rope
        "hemp_rope": make_material("M_HempRope", "#9c8563", roughness=0.88),
        "red_cloth": make_material("M_RedCloth", "#a63429", roughness=0.85, double_sided=True),
        "red_cord": make_material("M_RedCord", "#9b271e", roughness=0.76),
        "banner_red": make_material("M_BannerRed", "#a63429", roughness=0.86, double_sided=True),
        # Wood & Bamboo & Stone
        "wood_aged": make_material("M_WoodAged", "#644830", roughness=0.78),
        "wood_dark": make_material("M_WoodDark", "#462d1c", roughness=0.82),
        "wood_lacquer": make_material("M_WoodLacquer", "#54291d", roughness=0.46, coat=0.25),
        "wood_plaque": make_material("M_WoodPlaque", "#241914", roughness=0.52),
        "gold_trim": make_material("M_GoldTrim", "#d4a046", roughness=0.36, metallic=0.72),
        "bamboo": make_material("M_Bamboo", "#a98952", roughness=0.54),
        "gourd_amber": make_material("M_GourdAmber", "#ba742a", roughness=0.34, coat=0.35),
        "cork": make_material("M_Cork", "#7d5b3b", roughness=0.86),
        "stone_grey": make_material("M_StoneGrey", "#727578", roughness=0.86),
        "stone_dark": make_material("M_StoneDark", "#4c5054", roughness=0.84),
        "roof_tile": make_material("M_RoofTile", "#343940", roughness=0.68),
        "iron_dark": make_material("M_IronDark", "#33312f", roughness=0.45, metallic=0.78),
        "bronze_stud": make_material("M_BronzeStud", "#7a5e3a", roughness=0.40, metallic=0.75),
        # Characters
        "skin_wusong": make_material("M_SkinWuSong", "#c49471", roughness=0.68),
        "skin_jiang": make_material("M_SkinJiang", "#bc8a67", roughness=0.66),
        "hair_dark": make_material("M_HairDark", "#1f1b19", roughness=0.72),
        "linen_tunic": make_material("M_LinenTunic", "#d9d0be", roughness=0.86),
        "headband_grey": make_material("M_HeadbandGrey", "#4e4a44", roughness=0.86),
        "trousers_slate": make_material("M_TrousersSlate", "#4c5156", roughness=0.86),
        "trousers_brown": make_material("M_TrousersBrown", "#453d35", roughness=0.88),
        "indigo_vest": make_material("M_IndigoVest", "#2c333e", roughness=0.84),
        "leather_dark": make_material("M_LeatherDark", "#3c2e24", roughness=0.68),
        "boot_wrap": make_material("M_BootWrap", "#5b5145", roughness=0.86),
        "sash_red": make_material("M_SashRed", "#a63429", roughness=0.80),
        "sash_dark_red": make_material("M_SashDarkRed", "#8d2a22", roughness=0.80),
    }


def set_smooth(obj: bpy.types.Object, smooth: bool = True) -> None:
    if obj.type != "MESH" or obj.data is None:
        return
    mesh = obj.data
    vals = [smooth] * len(mesh.polygons)
    if vals:
        mesh.polygons.foreach_set("use_smooth", vals)
    mesh.update()


def assign_mat(obj: bpy.types.Object, mat: bpy.types.Material | None) -> None:
    if mat is None or obj.type != "MESH":
        return
    if len(obj.data.materials) == 0:
        obj.data.materials.append(mat)
    else:
        obj.data.materials[0] = mat


def link_obj(obj: bpy.types.Object, parent: bpy.types.Object | None = None) -> bpy.types.Object:
    bpy.context.scene.collection.objects.link(obj)
    if parent is not None:
        obj.parent = parent
    return obj


def make_empty(name: str, location: tuple[float, float, float] = (0.0, 0.0, 0.0), parent: bpy.types.Object | None = None) -> bpy.types.Object:
    empty = bpy.data.objects.new(name, None)
    empty.location = location
    return link_obj(empty, parent)


def add_subsurf(obj: bpy.types.Object, levels: int = 2) -> None:
    mod = obj.modifiers.new(name="Subsurf", type="SUBSURF")
    mod.levels = levels
    mod.render_levels = levels


def add_bevel(obj: bpy.types.Object, width: float = 0.01, segments: int = 2) -> None:
    mod = obj.modifiers.new(name="Bevel", type="BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    mod.angle_limit = math.radians(30.0)


def create_box(
    name: str,
    size: tuple[float, float, float],
    location: tuple[float, float, float] = (0.0, 0.0, 0.0),
    rotation: tuple[float, float, float] = (0.0, 0.0, 0.0),
    mat: bpy.types.Material | None = None,
    bevel: float = 0.0,
    parent: bpy.types.Object | None = None,
    smooth: bool = False,
) -> bpy.types.Object:
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    obj.location = location
    obj.rotation_euler = rotation
    link_obj(obj, parent)
    assign_mat(obj, mat)
    if bevel > 0.0:
        add_bevel(obj, width=bevel, segments=2)
    set_smooth(obj, smooth)
    return obj


def create_cylinder(
    name: str,
    radius_bottom: float,
    radius_top: float,
    depth: float,
    segments: int = 20,
    location: tuple[float, float, float] = (0.0, 0.0, 0.0),
    rotation: tuple[float, float, float] = (0.0, 0.0, 0.0),
    mat: bpy.types.Material | None = None,
    parent: bpy.types.Object | None = None,
    smooth: bool = True,
) -> bpy.types.Object:
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segments,
        radius1=radius_bottom,
        radius2=radius_top,
        depth=depth,
    )
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    obj.location = location
    obj.rotation_euler = rotation
    link_obj(obj, parent)
    assign_mat(obj, mat)
    set_smooth(obj, smooth)
    return obj


def create_uv_sphere(
    name: str,
    radius: float = 0.1,
    scale: tuple[float, float, float] = (1.0, 1.0, 1.0),
    u_seg: int = 24,
    v_seg: int = 16,
    location: tuple[float, float, float] = (0.0, 0.0, 0.0),
    rotation: tuple[float, float, float] = (0.0, 0.0, 0.0),
    mat: bpy.types.Material | None = None,
    parent: bpy.types.Object | None = None,
    smooth: bool = True,
) -> bpy.types.Object:
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=u_seg, v_segments=v_seg, radius=radius)
    bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    obj.location = location
    obj.rotation_euler = rotation
    link_obj(obj, parent)
    assign_mat(obj, mat)
    set_smooth(obj, smooth)
    return obj


def create_lathe(
    name: str,
    profile_rz: Sequence[tuple[float, float]],
    segments: int = 32,
    mat: bpy.types.Material | None = None,
    location: tuple[float, float, float] = (0.0, 0.0, 0.0),
    rotation: tuple[float, float, float] = (0.0, 0.0, 0.0),
    parent: bpy.types.Object | None = None,
    cap_bottom: bool = True,
    cap_top: bool = False,
    smooth: bool = True,
) -> bpy.types.Object:
    """Revolve a list of (radius, z) points around the Z axis."""
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()

    rings: list[list[bmesh.types.BMVert]] = []
    for r, z in profile_rz:
        ring = []
        for s in range(segments):
            ang = 2.0 * math.pi * s / segments
            v = bm.verts.new((r * math.cos(ang), r * math.sin(ang), z))
            ring.append(v)
        rings.append(ring)

    bm.verts.ensure_lookup_table()
    for i in range(len(rings) - 1):
        r0 = rings[i]
        r1 = rings[i + 1]
        for s in range(segments):
            sn = (s + 1) % segments
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))

    if cap_bottom and profile_rz[0][0] > 1e-4:
        bm.faces.new(list(reversed(rings[0])))
    if cap_top and profile_rz[-1][0] > 1e-4:
        bm.faces.new(rings[-1])

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    obj.location = location
    obj.rotation_euler = rotation
    link_obj(obj, parent)
    assign_mat(obj, mat)
    set_smooth(obj, smooth)
    return obj


def create_loft(
    name: str,
    rings_spec: Sequence[tuple[tuple[float, float, float], float, float]],
    segments: int = 20,
    mat: bpy.types.Material | None = None,
    location: tuple[float, float, float] = (0.0, 0.0, 0.0),
    parent: bpy.types.Object | None = None,
    cap_start: bool = True,
    cap_end: bool = True,
    smooth: bool = True,
    subsurf: int = 0,
) -> bpy.types.Object:
    """Create an organic lofted mesh from horizontal elliptical rings: [(center_xyz, rx, ry), ...]."""
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()

    rings: list[list[bmesh.types.BMVert]] = []
    for (cx, cy, cz), rx, ry in rings_spec:
        ring = []
        for s in range(segments):
            ang = 2.0 * math.pi * s / segments
            v = bm.verts.new((cx + rx * math.cos(ang), cy + ry * math.sin(ang), cz))
            ring.append(v)
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0 = rings[i]
        r1 = rings[i + 1]
        for s in range(segments):
            sn = (s + 1) % segments
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))

    if cap_start:
        c0 = Vector(rings_spec[0][0])
        vc = bm.verts.new(c0)
        for s in range(segments):
            sn = (s + 1) % segments
            bm.faces.new((vc, rings[0][sn], rings[0][s]))

    if cap_end:
        c1 = Vector(rings_spec[-1][0])
        vc = bm.verts.new(c1)
        for s in range(segments):
            sn = (s + 1) % segments
            bm.faces.new((vc, rings[-1][s], rings[-1][sn]))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    obj.location = location
    link_obj(obj, parent)
    assign_mat(obj, mat)
    if subsurf > 0:
        add_subsurf(obj, levels=subsurf)
    set_smooth(obj, smooth)
    return obj


def create_tube_along_points(
    name: str,
    points: Sequence[tuple[float, float, float]],
    radius: float | Sequence[float] = 0.015,
    segments: int = 12,
    closed: bool = False,
    mat: bpy.types.Material | None = None,
    parent: bpy.types.Object | None = None,
    smooth: bool = True,
) -> bpy.types.Object:
    """Sweep a circular cross-section along 3D polyline points."""
    pts = [Vector(p) for p in points]
    n = len(pts)
    radii = [radius] * n if isinstance(radius, (int, float)) else list(radius)

    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()

    rings: list[list[bmesh.types.BMVert]] = []
    for i, p in enumerate(pts):
        if closed:
            tangent = (pts[(i + 1) % n] - pts[(i - 1) % n]).normalized()
        elif i == 0:
            tangent = (pts[1] - pts[0]).normalized()
        elif i == n - 1:
            tangent = (pts[-1] - pts[-2]).normalized()
        else:
            tangent = (pts[i + 1] - pts[i - 1]).normalized()

        ref = Vector((0.0, 0.0, 1.0)) if abs(tangent.z) < 0.92 else Vector((1.0, 0.0, 0.0))
        binorm = tangent.cross(ref).normalized()
        norm = binorm.cross(tangent).normalized()

        r = radii[i]
        ring = []
        for s in range(segments):
            ang = 2.0 * math.pi * s / segments
            offset = (math.cos(ang) * binorm + math.sin(ang) * norm) * r
            ring.append(bm.verts.new(p + offset))
        rings.append(ring)

    ring_count = n if closed else n - 1
    for i in range(ring_count):
        r0 = rings[i]
        r1 = rings[(i + 1) % n]
        for s in range(segments):
            sn = (s + 1) % segments
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))

    if not closed:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    link_obj(obj, parent)
    assign_mat(obj, mat)
    set_smooth(obj, smooth)
    return obj


def compute_scene_stats() -> dict[str, float | int]:
    """Compute evaluated mesh counts and world-space bounding dimensions across the scene."""
    depsgraph = bpy.context.evaluated_depsgraph_get()
    verts = 0
    faces = 0
    tris = 0
    meshes = 0
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    for obj in bpy.context.scene.objects:
        if obj.type != "MESH":
            continue
        meshes += 1
        eval_obj = obj.evaluated_get(depsgraph)
        me = eval_obj.to_mesh()
        verts += len(me.vertices)
        faces += len(me.polygons)
        me.calc_loop_triangles()
        tris += len(me.loop_triangles)
        mw = eval_obj.matrix_world
        for v in me.vertices:
            wv = mw @ v.co
            min_v.x = min(min_v.x, wv.x)
            min_v.y = min(min_v.y, wv.y)
            min_v.z = min(min_v.z, wv.z)
            max_v.x = max(max_v.x, wv.x)
            max_v.y = max(max_v.y, wv.y)
            max_v.z = max(max_v.z, wv.z)
        eval_obj.to_mesh_clear()
    if meshes == 0:
        min_v = Vector((0.0, 0.0, 0.0))
        max_v = Vector((0.0, 0.0, 0.0))
    return {
        "meshes": meshes,
        "verts": verts,
        "faces": faces,
        "tris": tris,
        "width_m": round(max_v.x - min_v.x, 3),
        "depth_m": round(max_v.y - min_v.y, 3),
        "height_m": round(max_v.z - min_v.z, 3),
        "min_z": round(min_v.z, 3),
        "max_z": round(max_v.z, 3),
    }


def export_asset(asset_name: str) -> dict[str, object]:
    """Save .blend, export .glb and .fbx, copy .glb to web-character-lab/assets/models/."""
    ensure_dirs()
    stats = compute_scene_stats()

    blend_path = BLEND_DIR / f"{asset_name}.blend"
    glb_path = EXPORT_DIR / f"{asset_name}.glb"
    fbx_path = EXPORT_DIR / f"{asset_name}.fbx"
    web_glb_path = WEB_MODELS_DIR / f"{asset_name}.glb"

    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))

    bpy.ops.export_scene.gltf(
        filepath=str(glb_path),
        export_format="GLB",
        export_yup=True,
        export_apply=True,
        export_normals=True,
        export_materials="EXPORT",
    )

    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path),
        use_selection=False,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        bake_space_transform=False,
        add_leaf_bones=False,
    )

    shutil.copy2(glb_path, web_glb_path)

    return {
        "name": asset_name,
        "blend": str(blend_path.relative_to(PROJECT_ROOT)),
        "glb": str(glb_path.relative_to(PROJECT_ROOT)),
        "fbx": str(fbx_path.relative_to(PROJECT_ROOT)),
        "web_glb": str(web_glb_path.relative_to(PROJECT_ROOT)),
        "blend_bytes": os.path.getsize(blend_path),
        "glb_bytes": os.path.getsize(glb_path),
        "fbx_bytes": os.path.getsize(fbx_path),
        **stats,
    }
