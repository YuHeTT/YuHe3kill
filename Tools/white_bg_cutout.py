# -*- coding: utf-8 -*-
"""White-background cutout for icon PNGs (fast path).

Background is flat white; the artwork also contains white parts (rim, glyph), which are
enclosed by coloured lines, so they are preserved by the "enclosed hole" rule.
"""
import os
import numpy as np
from PIL import Image

FOLDER = r"D:\ugame\3kill\3kill_new\Assets\ThreeKing\Image\JinNang_YanShiTuBiao"
NAMES = ["BingLiangCunDuan.png", "LeBuSiShu.png", "ShanDian.png"]


def flood(mask, seed):
    m = mask & seed
    while True:
        g = m.copy()
        g[1:, :] |= m[:-1, :]
        g[:-1, :] |= m[1:, :]
        g[:, 1:] |= m[:, :-1]
        g[:, :-1] |= m[:, 1:]
        g &= mask
        if np.array_equal(g, m):
            return m
        m = g


def smoothstep(x):
    t = np.clip(x, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def cutout(path, out_path, t_white=10.0, d0=2.0, width=22.0):
    a = np.asarray(Image.open(path).convert("RGB")).astype(np.float32)
    h, w, _ = a.shape
    dist = (255.0 - a).max(axis=2)

    near_white = dist <= t_white
    seed = np.zeros(near_white.shape, bool)
    seed[0, :] = seed[-1, :] = seed[:, 0] = seed[:, -1] = True
    bg_region = flood(near_white, seed)

    alpha = smoothstep((dist - d0) / max(width, 1.0))
    alpha[bg_region] = 0.0

    low = alpha < 0.5
    outside = flood(low, seed)
    hole = low & ~outside
    alpha[hole] = 1.0
    alpha[alpha < 0.02] = 0.0

    soft = (alpha > 0.05) & (alpha < 0.995)
    aa = alpha[soft][:, None]
    fix = np.clip((a[soft] - (1.0 - aa) * 255.0) / np.maximum(aa, 1e-3), 0, 255)
    a[soft] = a[soft] * 0.25 + fix * 0.75

    rgba = np.dstack([a, alpha * 255.0]).round().clip(0, 255).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(out_path, optimize=True)
    print(f"{os.path.basename(path)}: {w}x{h} transparent={float((alpha == 0).mean()):.1%} "
          f"opaque={float((alpha > 0.5).mean()):.1%} filled={float(hole.mean()):.2%}")
    return rgba


if __name__ == "__main__":
    for n in NAMES:
        p = os.path.join(FOLDER, n)
        rgba = cutout(p, p)
        img = Image.fromarray(rgba, "RGBA")
        for tag, col in (("w", (255, 255, 255)), ("d", (32, 32, 32)), ("m", (255, 0, 255))):
            bg = Image.new("RGBA", img.size, col + (255,))
            bg.alpha_composite(img)
            bg.convert("RGB").resize((img.width // 3, img.height // 3), Image.LANCZOS).save(
                os.path.join(r"D:\ugame\3kill\3kill_new\Tools", f"chk_{n[:-4]}_{tag}.png"))
