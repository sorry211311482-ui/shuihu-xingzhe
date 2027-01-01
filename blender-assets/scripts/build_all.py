"""Master entry point to generate all Kuaihuolin 3D assets (.blend, .glb, .fbx)
and copy .glb files to web-character-lab/assets/models/.

Run via:
  /opt/homebrew/bin/blender --background --python blender-assets/scripts/build_all.py
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from build_architecture import build_all_architecture
from build_characters import build_all_characters
from build_props import build_all_props
from common import EXPORT_DIR


def main() -> None:
    manifest: list[dict[str, object]] = []
    manifest.extend(build_all_props())
    manifest.extend(build_all_architecture())
    manifest.extend(build_all_characters())

    manifest_path = EXPORT_DIR / "manifest.json"
    manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")

    print("\n=== Kuaihuolin Blender Asset Build Summary ===")
    print(f"{'Asset':<22} {'H (m)':>6} {'Tris':>8} {'Faces':>8} {'GLB (KB)':>10} {'FBX (KB)':>10} {'BLEND (KB)':>11}")
    print("-" * 82)
    for item in manifest:
        print(
            f"{item['name']:<22} "
            f"{item['height_m']:>6.3f} "
            f"{item['tris']:>8,} "
            f"{item['faces']:>8,} "
            f"{item['glb_bytes']/1024:>10.1f} "
            f"{item['fbx_bytes']/1024:>10.1f} "
            f"{item['blend_bytes']/1024:>11.1f}"
        )
    print(f"\nManifest written to: {manifest_path}")


if __name__ == "__main__":
    main()
