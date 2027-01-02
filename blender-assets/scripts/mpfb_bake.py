"""Offline UV-space bake. RGB inputs and PNG output are sRGB bytes."""

import numpy as np
import struct, zlib


def png(file, values):
    a = (np.clip(values, 0, 255) // 5 * 5).astype("uint8")[::-1]

    def chunk(k, d):
        return struct.pack(">I", len(d)) + k + d + struct.pack(">I", zlib.crc32(k + d))

    file.write_bytes(
        b"\x89PNG\r\n\x1a\n"
        + chunk(
            b"IHDR", struct.pack(">IIBBBBB", a.shape[1], a.shape[0], 8, 2 if a.ndim == 3 else 0, 0, 0, 0)
        )
        + chunk(b"IDAT", zlib.compress(b"".join(b"\0" + row.tobytes() for row in a), 4))
        + chunk(b"IEND", b"")
    )


def raster(body, N):
    mesh = body.data
    uv = np.array([l.uv for l in mesh.uv_layers.active.data]) * N - 0.5
    xyz = np.array([body.matrix_world @ v.co for v in mesh.vertices])
    pos = np.zeros((N, N, 3), "f")
    for t in mesh.loop_triangles:
        a, b, c = uv[list(t.loops)]
        u, v = b - a, c - a
        det = u[0] * v[1] - u[1] * v[0]
        if abs(det) < 1e-8:
            continue
        x0, y0 = np.maximum(0, np.ceil(np.minimum(np.minimum(a, b), c)).astype(int))
        x1, y1 = np.minimum(N - 1, np.floor(np.maximum(np.maximum(a, b), c)).astype(int))
        if x1 < x0 or y1 < y0:
            continue
        x = np.arange(x0, x1 + 1) - a[0]
        y = np.arange(y0, y1 + 1)[:, None] - a[1]
        p = (x * v[1] - y * v[0]) / det
        q = (y * u[0] - x * u[1]) / det
        i, j = np.nonzero((p >= 0) & (q >= 0) & (p + q <= 1))
        A, B, C = xyz[list(t.vertices)]
        pos[y0 + i, x0 + j] = A + p[i, j, None] * (B - A) + q[i, j, None] * (C - A)
    for _ in range(6):
        for axis in (0, 1):
            for d in (-1, 1):
                m = pos[:, :, 2] == 0
                pos[m] = np.roll(pos, d, axis)[m]
    return pos.transpose(2, 0, 1)


def bake(folder, key, base, rough, body=None, ws=True, work=None):
    N = 2048 if body else 1024
    rng = np.random.default_rng(166)

    def noise(k):
        a = rng.standard_normal((k, k), dtype=np.float32)
        p = np.arange(N, dtype="f") * k / N
        i = p.astype(int)
        f = p - i
        a = a[:, i] * (1 - f) + a[:, (i + 1) % k] * f
        return (a[i] * (1 - f[:, None]) + a[(i + 1) % k] * f[:, None]).astype("f")

    fine = noise(N)
    mid = noise(192)
    cloud = noise(23)

    def save(s, a):
        png(folder / (key + "_" + s + ".png"), a)

    def sat(a):
        return np.clip(a, 0, 1)

    if body:
        X, y, Z = raster(body, N)
        x = abs(X)
        z = Z - (1.682 if ws else 1.952)
        y = y - (0 if ws else 0.005)

        def g(a, b):
            return np.exp(-((a / b) ** 2))

        face = sat((0.081 - y) * 24) * sat((0.105 - x) * 90)
        ao = (
            0.52 * g(x - 0.036, 0.027) * g(z, 0.016)
            + 0.25 * g(x - 0.016, 0.006) * g(z + 0.048, 0.007)
            + 0.32 * g(z + 0.141, 0.019)
            + 0.21 * g(x, 0.024) * g(z + 0.076, 0.002)
        ) * face
        png(work / "ao.png", 255 - ao * 43)
        lip = g(x, 0.023) ** 2 * g(z + 0.077, 0.009) * face
        v = 1 - ao + 0.062 * fine + 0.051 * mid + 0.047 * cloud
        # Dry skin, beard shadow and weathering, limited to exposed flesh.
        v -= face * (
            0.12 * g(x - 0.011, 0.008) * g(z + 0.034, 0.019) + 0.15 * g(x, 0.016) * g(z + 0.055, 0.004)
        )
        v -= face * 0.13 * g(z + 0.018 - 0.12 * x, 0.0016) * g(x - 0.04, 0.019)
        v -= face * 0.13 * g(x - 0.031 + 0.48 * (z + 0.071), 0.002) * g(z + 0.071, 0.023)
        if not ws:
            for k in range(3):
                v -= 0.16 * face * g(z - 0.04 - 0.007 * k - 0.003 * np.cos(74 * x), 0.0014) * g(x, 0.05)
            v -= 0.17 * g(z + 0.44 + 0.21 * x, 0.014) * g(x - 0.075, 0.071) * sat((0.04 - y) * 30)
            v -= 0.14 * g(x - 0.071, 0.009) * g(z + 0.558, 0.076) * sat((0.04 - y) * 30)
            for k in range(3):
                v -= 0.09 * g(z + 0.507 + 0.065 * k, 0.009) * g(x, 0.057) * sat((0.04 - y) * 30)
        v -= 0.18 * g(Z - (1.32 if ws else 1.55), 0.018) * g(x, 0.22) * sat((0.06 - y) * 25)
        v -= 0.13 * g(x, 0.012) * g(z + 0.42, 0.18) * sat((0.06 - y) * 25)
        v -= face * (
            0.22 * g(x - 0.013, 0.005) * g(z + 0.049, 0.003)
            + 0.15 * g(z + 0.091, 0.004) * g(x, 0.026)
            + 0.16 * g(z + 0.014, 0.004) * g(x - 0.038, 0.016)
            + 0.17 * g(x - 0.055, 0.023) * g(z + 0.058, 0.021)
        )
        col = v[:, :, None] * np.array(base, "f") + lip[:, :, None] * [-14, -24, -14]
        edge = 0.065 - 0.038 * sat((x - 0.045) / 0.03) - 0.129 * sat((y - 0.032) / 0.135) + mid * 0.002
        hair = sat((z - edge + 0.009) / 0.019)
        beard = (
            sat((-0.066 - z + 0.92 * np.maximum(x - 0.034, 0) + 0.002 * mid) / 0.044)
            * sat((z + 0.149) / 0.028)
            * sat((0.088 - y) * 37)
            * sat((x - 0.008) / 0.013)
        )
        beard = np.maximum(beard, g(z + 0.063, 0.006) * g(x, 0.028) * face)
        beard += 0.65 * g(z + 0.097, 0.012) * g(x, 0.021) * face + g(z + 0.112, 0.022) * g(x, 0.045) * face
        if not ws:
            crease = (
                g(x - 0.005 - 0.18 * z, 0.0015) * g(z - 0.021, 0.015)
                + g(x - 0.019 + 0.48 * (z + 0.048), 0.002) * g(z + 0.071, 0.027)
            ) * face
            col *= 1 - 0.22 * crease[:, :, None]
            fuzz = (g(z + 0.43, 0.087) * g(x, 0.11) + 0.6 * g(z + 0.58, 0.15) * g(x, 0.035)) * sat(
                (0.04 - y) * 28
            ) + 0.46 * sat((x - 0.43) * 13) * g(z + 0.57, 0.1)
            beard += fuzz * sat(fine - 0.48) * 0.74
        ear = (
            sat((x - 0.067) / 0.009)
            * sat((y - 0.047) / 0.022)
            * sat((0.134 - y) / 0.022)
            * sat((0.041 - z) / 0.019)
            * sat((z + 0.069) / 0.019)
        )
        ear = ear * ear * (3 - 2 * ear)
        col *= 1 - (0.16 * ear * g(y - 0.087, 0.016) * g(z + 0.012, 0.024))[:, :, None]
        beard *= 1 - ear
        hair *= 1 - ear
        dark = sat(hair * (0.96 if ws else 0.72) + beard * (0.28 if ws else 0.71)) * sat(
            0.89 + 0.32 * fine + 0.046 * mid
        )
        col = col * (1 - dark[:, :, None]) + dark[:, :, None] * [23, 24, 26]
        scar = g(X + 0.048 - 0.32 * z, 0.0016) * g(z - 0.008, 0.03) * face
        if not ws:
            scar += g(z + 0.4 + 0.55 * (X - 0.08), 0.003) * g(X - 0.08, 0.055) * sat((0.04 - y) * 30)
        if not ws:
            scar += g(z + 0.51 + 0.45 * (x - 0.49), 0.0028) * g(x - 0.49, 0.046)
        col += scar[:, :, None] * [41, 19, 14]
        # Skin-space eyebrows follow the orbital ridge; oblique fibers break up the edges.
        t = sat((x - 0.009) / (0.058 if ws else 0.054))
        arc = (0.012 if ws else 0.009) + (0.014 if ws else 0.016) * np.sin(t * 1.94) - 0.009 * t**6
        width = (0.005 if ws else 0.0064) * (0.74 + 0.33 * np.sin(t * np.pi)) * (1 - 0.83 * t**4)
        fiber = np.sin(3590 * x - 2850 * (z - arc) * (0.56 + 1.8 * t) + mid * 0.7)
        brow = (
            sat((width - abs(z - arc) + 0.0007 * fiber + 0.00035 * fine + 0.0012) / 0.002)
            * sat((x - 0.009) / 0.004)
            * sat(((0.067 if ws else 0.063) - x) / 0.004)
            * face
        )
        col = col * (1 - brow[:, :, None]) + brow[:, :, None] * (
            np.array([25, 19, 16]) + ((fiber * 7 + fine * 5)[:, :, None])
        )
        h = fine * 11 + mid * 10 + scar * 43 - ao * 54 + brow * (fiber * 14 + 16)
    else:
        i = np.arange(N, dtype="f") * np.pi / 2
        weave = np.sin(i[:, None] + mid * 0.25) * np.cos(i) + 0.4 * np.cos(i * 2)
        h = weave * 27 + fine * 5 + cloud * 25
        col = (
            np.array(base, "f")
            * (
                1
                + 0.087 * fine
                + 0.08 * weave
                + 0.061 * mid
                + 0.104 * cloud
                - 0.12 * sat(-mid - cloud - 1.35)
            )[:, :, None]
        )
    save("BaseColor", col)
    save("Roughness", rough * 255 + fine * 8 + mid * 12 + cloud * 8 + (brow * 56 if body else 0))
    dy, dx = np.gradient(h)
    save("Normal", np.stack((128 - dx, 128 - dy, 255 - (dx * dx + dy * dy) / 254), axis=2))
