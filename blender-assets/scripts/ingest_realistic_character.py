"""Ingest a high-detail AI-generated or sculpted character (.glb/.fbx/.obj) into the pipeline:
1. Imports mesh + preserves PBR textures (albedo/normal/roughness).
2. Centers X/Y on origin, grounds lowest foot vertex to Z=0, scales strictly to target height
   (wusong = 1.80m, jiangmenshen = 2.08m).
3. Optional decimation to game budget (--max-tris, default 35000) preserving UVs.
4. Saves .blend, exports .glb (to blender-assets/exports/ & web-character-lab/assets/models/)
   and .fbx (for Unity Humanoid import).

Usage:
  /opt/homebrew/bin/blender --background --python blender-assets/scripts/ingest_realistic_character.py -- \
    --name wusong --input blender-assets/raw/wusong_raw.glb --height 1.80 --max-tris 35000
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

import bpy
from mathutils import Vector

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from common import export_asset, reset_scene


def parse_args() -> argparse.Namespace:
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    parser = argparse.ArgumentParser()
    parser.add_argument("--name", required=True, choices=["wusong", "jiangmenshen"])
    parser.add_argument("--input", required=True)
    parser.add_argument("--height", type=float, default=0.0)
    parser.add_argument("--max-tris", type=int, default=35000)
    parser.add_argument("--rot-z", type=float, default=0.0, help="Z yaw fix in degrees so character faces +Y in Blender")
    return parser.parse_args(argv)


def import_any(path: Path) -> None:
    ext = path.suffix.lower()
    if ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=str(path))
    elif ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=str(path))
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=str(path))
    else:
        raise ValueError(f"Unsupported input format: {ext}")


def main() -> None:
    args = parse_args()
    in_path = Path(args.input).resolve()
    if not in_path.exists():
        raise FileNotFoundError(f"Input file not found: {in_path}")

    target_h = args.height if args.height > 0 else (1.80 if args.name == "wusong" else 2.08)

    reset_scene()
    import_any(in_path)

    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not meshes:
        raise RuntimeError("No mesh objects found in imported model.")

    # Optional Z rotation to align front face to +Y in Blender (-Z in glTF/Three.js)
    import math
    root = bpy.data.objects.new(f"{args.name.capitalize()}_Root", None)
    bpy.context.scene.collection.objects.link(root)
    for o in [obj for obj in bpy.context.scene.objects if obj != root and obj.parent is None]:
        o.parent = root
    root.rotation_euler.z = math.radians(args.rot_z)
    bpy.context.view_layer.update()

    # Compute world bounding box
    mins = Vector((1e9, 1e9, 1e9))
    maxs = Vector((-1e9, -1e9, -1e9))
    for o in meshes:
        for c in o.bound_box:
            wc = o.matrix_world @ Vector(c)
            mins.x = min(mins.x, wc.x); mins.y = min(mins.y, wc.y); mins.z = min(mins.z, wc.z)
            maxs.x = max(maxs.x, wc.x); maxs.y = max(maxs.y, wc.y); maxs.z = max(maxs.z, wc.z)

    cur_h = max(maxs.z - mins.z, 1e-5)
    scale = target_h / cur_h
    root.scale = (scale, scale, scale)
    bpy.context.view_layer.update()

    # Recompute bounds after scale & center X/Y, ground Z=0
    mins = Vector((1e9, 1e9, 1e9))
    maxs = Vector((-1e9, -1e9, -1e9))
    for o in meshes:
        for c in o.bound_box:
            wc = o.matrix_world @ Vector(c)
            mins.x = min(mins.x, wc.x); mins.y = min(mins.y, wc.y); mins.z = min(mins.z, wc.z)
            maxs.x = max(maxs.x, wc.x); maxs.y = max(maxs.y, wc.y); maxs.z = max(maxs.z, wc.z)

    root.location.x -= (mins.x + maxs.x) * 0.5
    root.location.y -= (mins.y + maxs.y) * 0.5
    root.location.z -= mins.z
    bpy.context.view_layer.update()

    # Optional budget decimation if model is super dense
    total_tris = sum(len(o.data.loop_triangles) if o.data.loop_triangles else sum(max(1, len(p.vertices) - 2) for p in o.data.polygons) for o in meshes)
    if args.max_tris > 0 and total_tris > args.max_tris:
        ratio = args.max_tris / float(total_tris)
        for o in meshes:
            mod = o.modifiers.new("Decimate_GameBudget", "DECIMATE")
            mod.ratio = max(0.05, min(1.0, ratio))
            mod.use_collapse_triangulate = False

    # Pack all loaded PBR textures into .blend
    bpy.ops.file.pack_all()
    info = export_asset(args.name)
    print(f"[INGEST] {args.name} ready: H={info['height_m']}m, tris={info['tris']:,}, GLB={info['glb_bytes']:,} B")


if __name__ == "__main__":
    main()
