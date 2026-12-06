# -*- coding: utf-8 -*-
"""Parameterised cutout used to compare settings before writing final files."""
import numpy as np
from PIL import Image


def load_rgb(path):
    return np.asarray(Image.open(path).convert("RGB")).astype(np.float32)


def detect_bg_refs(a):
    h, w, _ = a.shape
    frame = np.zeros((h, w), bool)
    pad = max(2, min(h, w) // 100)
    frame[:pad, :] = frame[-pad:, :] = True
    frame[:, :pad] = frame[:, -pad:] = True
    px = a[frame]
    neutral = px[(px.max(axis=1) - px.min(axis=1)) <= 8]
    if neutral.size == 0:
        neutral = px
    vals = np.round(neutral.mean(axis=1)).astype(np.int32)
    uniq, cnt = np.unique(vals, return_counts=True)
    order = np.argsort(-cnt)
    refs = [(float(uniq[order[0]]),) * 3]
    for i in order[1:]:
        v = float(uniq[i])
        if cnt[i] < 0.02 * frame.sum():
            break
        if min(abs(v - r[0]) for r in refs) > 10:
            refs.append((v, v, v))
            break
    return refs


def bg_distance(a, refs):
    d = None
    for r in refs:
        cur = np.abs(a - np.array(r, np.float32)).max(axis=2)
        d = cur if d is None else np.minimum(d, cur)
    return d


def nearest_bg(a, refs):
    bg = np.zeros_like(a)
    best = np.full(a.shape[:2], 1e9, np.float32)
    for r in refs:
        cur = np.abs(a - np.array(r, np.float32)).max(axis=2)
        sel = cur < best
        best[sel] = cur[sel]
        bg[sel] = np.array(r, np.float32)
    return bg


def flood(candidate, seed):
    m = candidate & seed
    while True:
        g = m.copy()
        g[1:, :] |= m[:-1, :]
        g[:-1, :] |= m[1:, :]
        g[:, 1:] |= m[:, :-1]
        g[:, :-1] |= m[:, 1:]
        g &= candidate
        if np.array_equal(g, m):
            return m
        m = g


def dilate(mask, r):
    out = mask.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if dy or dx:
                out |= np.roll(np.roll(mask, dy, 0), dx, 1)
    return out


def max_filter(x, r):
    out = x.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if dy or dx:
                out = np.maximum(out, np.roll(np.roll(x, dy, 0), dx, 1))
    return out


def smoothstep(x):
    t = np.clip(x, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def cutout(path, t_loose, t0, t1, mode="ramp", band_px=2, win=3, decontam=0.6):
    a = load_rgb(path)
    refs = detect_bg_refs(a)
    dist = bg_distance(a, refs)
    bgcol = nearest_bg(a, refs)

    cand = dist <= t_loose
    seed = np.zeros(cand.shape, bool)
    seed[0, :] = seed[-1, :] = seed[:, 0] = seed[:, -1] = True
    bg_region = flood(cand, seed)

    alpha = np.ones(dist.shape, np.float32)
    band = dilate(bg_region, band_px) & ~bg_region
    if mode == "ramp":
        val = smoothstep((dist - t0) / max(t1 - t0, 1.0))
    else:
        local = max_filter(dist, win)
        val = smoothstep(dist / np.maximum(local, 1.0))
    alpha[band] = val[band]
    alpha[bg_region] = 0.0
    alpha[alpha < 0.02] = 0.0

    soft = (alpha > 0.12) & (alpha < 0.99)
    aa = alpha[soft][:, None]
    fixed = np.clip((a[soft] - (1.0 - aa) * bgcol[soft]) / np.maximum(aa, 1e-3), 0, 255)
    a[soft] = a[soft] * (1 - decontam) + fixed * decontam

    rgba = np.dstack([a, alpha * 255.0]).round().clip(0, 255).astype(np.uint8)
    return rgba


def comp(rgba, col):
    img = Image.fromarray(rgba, "RGBA")
    bgim = Image.new("RGBA", img.size, col + (255,))
    bgim.alpha_composite(img)
    return bgim.convert("RGB")
