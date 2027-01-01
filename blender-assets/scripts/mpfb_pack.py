"""Build portable preview textures with the host python3 + Pillow + NumPy. No network or plug-ins."""

from io import BytesIO
import json, struct, sys
from pathlib import Path
from PIL import Image
import numpy as np


def jpeg(im, q=91):
    out = BytesIO()
    im.save(out, "JPEG", quality=q, subsampling=0, optimize=True)
    return out.getvalue()


def convert(source, work):
    # FBX's Phong surface needs a standalone scalar roughness texture.
    images = {}
    for p in source.glob("*.png"):
        n = 1024 if "Dermis" in p.name else 512
        im = Image.open(p).resize((n, n), Image.Resampling.LANCZOS)
        if p.stem.endswith("_Normal"):
            # Re-normalize tangent vectors after filtering the source pixels.
            vec = np.asarray(im, dtype=np.float32) / 127.5 - 1
            vec /= np.maximum(np.linalg.norm(vec, axis=-1, keepdims=True), 1e-6)
            im = Image.fromarray(np.rint((vec + 1) * 127.5).clip(0, 255).astype("uint8"))
            im.save(work / (p.stem + ".png"), optimize=True)
        else:
            (work / (p.stem + ".jpg")).write_bytes(jpeg(im, 94))
        images[p.stem] = im
    return images


def pack(path, work, source):
    images = convert(source, work)
    glb = path.read_bytes()
    length = struct.unpack_from("<I", glb, 12)[0]
    doc = json.loads(glb[20 : 20 + length])
    binary = memoryview(glb)[28 + length :]
    payloads = {}
    ids = {}
    sources = []
    unique = {}
    for item in doc["images"]:
        key = item["name"]
        im = images[key]
        if key.endswith("_Roughness"):
            # R = subtle occlusion (most shading already baked), G = roughness,
            # B = non-metal. Brass has a separate constant metallic material.
            ao = Image.new("L", im.size, 255)
            if "Dermis" in key:
                ao = Image.open(work / "ao.png").resize(im.size, Image.Resampling.LANCZOS)
            im = Image.merge("RGB", (ao, im.convert("L"), Image.new("L", im.size, 0)))
            item["name"] = key.replace("_Roughness", "_ORM")
            data = jpeg(im, 95)
        elif key.endswith("_Normal"):
            data = (work / (key + ".png")).read_bytes()
        else:
            data = jpeg(im, 93 if "Dermis" in key else 89)
        idx = item["bufferView"]
        if data not in unique:
            unique[data] = len(ids)
            item["mimeType"] = "image/png" if data.startswith(b"\x89PNG") else "image/jpeg"
            ids[idx] = item
            payloads[idx] = data
        else:
            payloads[idx] = None
        sources.append(unique[data])
    for tex in doc["textures"]:
        tex["source"] = sources[tex["source"]]
    # Several primitives use the same tiling normal and packed roughness.
    textures = []
    remap = []
    for texture in doc["textures"]:
        if texture not in textures:
            textures.append(texture)
        remap.append(textures.index(texture))
    doc["textures"] = textures
    for mat in doc["materials"]:
        for block in (mat, mat.get("pbrMetallicRoughness", {})):
            for field, tex in block.items():
                if field.endswith("Texture"):
                    tex["index"] = remap[tex["index"]]
        orm = mat.get("pbrMetallicRoughness", {}).get("metallicRoughnessTexture")
        if orm:
            mat["occlusionTexture"] = orm.copy()
    buf = bytearray()
    views = []
    mapping = {}
    for i, v in enumerate(doc["bufferViews"]):
        if i in payloads and payloads[i] is None:
            continue
        off = v.get("byteOffset", 0)
        chunk = payloads.get(i, binary[off : off + v["byteLength"]])
        v.update(byteOffset=len(buf), byteLength=len(chunk))
        buf.extend(chunk)
        buf.extend(bytes(-len(buf) % 4))
        mapping[i] = len(views)
        views.append(v)
    doc["images"] = list(ids.values())
    for a in doc["accessors"] + doc["images"]:
        assert "sparse" not in a
        if "bufferView" in a:
            a["bufferView"] = mapping[a["bufferView"]]
    doc["bufferViews"] = views
    doc["buffers"][0]["byteLength"] = len(buf)
    js = json.dumps(doc, separators=(",", ":")).encode()
    js += b" " * (-len(js) % 4)
    size = 28 + len(js) + len(buf)
    assert size <= 8_000_000, size
    path.write_bytes(
        struct.pack("<4sIII4s", b"glTF", 2, size, len(js), b"JSON")
        + js
        + struct.pack("<I4s", len(buf), b"BIN\0")
        + buf
    )
    print(path.name, size, len(ids), flush=True)


if __name__ == "__main__":
    pack(*map(Path, sys.argv[1:]))
