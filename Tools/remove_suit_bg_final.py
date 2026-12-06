# -*- coding: utf-8 -*-
"""Final pass: cut the background out of both suit images, write PNGs + Unity .meta files."""
import os
import sys
import uuid

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image
from cutout_lib import cutout

FOLDER = r"D:\ugame\3kill\3kill_new\Assets\ThreeKing\花色"

JOBS = [
    ("花色1.jpg", "花色1.png", dict(t_loose=16, t0=2, t1=24, mode="ramp", band_px=2, decontam=0.6)),
    ("花色2.jpg", "花色2.png", dict(t_loose=34, t0=5, t1=30, mode="matte", band_px=3, win=3, decontam=0.7)),
]


def write_meta(png_path, template_path):
    with open(template_path, "r", encoding="utf-8") as f:
        lines = f.read().splitlines()
    out = []
    for line in lines:
        if line.startswith("guid:"):
            out.append("guid: " + uuid.uuid4().hex)
        else:
            out.append(line)
    with open(png_path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out) + "\n")


if __name__ == "__main__":
    for src, dst, cfg in JOBS:
        rgba = cutout(os.path.join(FOLDER, src), **cfg)
        sp = os.path.join(FOLDER, dst)
        Image.fromarray(rgba, "RGBA").save(sp, optimize=True)
        write_meta(sp, os.path.join(FOLDER, src + ".meta"))
        a = rgba[:, :, 3]
        print(f"{dst}: {rgba.shape[1]}x{rgba.shape[0]} alpha0={float((a == 0).mean()):.1%} "
              f"alpha255={float((a == 255).mean()):.1%} corners={[int(a[0,0]), int(a[0,-1]), int(a[-1,0]), int(a[-1,-1])]}")
