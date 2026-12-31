# -*- coding: utf-8 -*-
"""生成天气提醒图标 app.ico（纯标准库，无第三方依赖）。
设计：蓝色圆形底 + 白色云朵 + 三滴斜雨。"""
import math
import os
import struct

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "dist", "app.ico")


def clamp(x, a=0.0, b=1.0):
    return a if x < a else (b if x > b else x)


def circle(u, v, cx, cy, r):
    return (u - cx) ** 2 + (v - cy) ** 2 <= r * r


def seg_dist(u, v, x1, y1, x2, y2):
    dx, dy = x2 - x1, y2 - y1
    L2 = dx * dx + dy * dy
    t = 0.0 if L2 == 0 else clamp(((u - x1) * dx + (v - y1) * dy) / L2)
    px, py = x1 + t * dx, y1 + t * dy
    return math.hypot(u - px, v - py)


def in_cloud(u, v):
    if circle(u, v, 0.50, 0.425, 0.165):
        return True
    if circle(u, v, 0.355, 0.505, 0.115):
        return True
    if circle(u, v, 0.645, 0.505, 0.120):
        return True
    if 0.355 <= u <= 0.645 and 0.47 <= v <= 0.585:
        return True
    return False


def in_drops(u, v):
    drops = [(0.395, 0.675, 0.355, 0.800), (0.515, 0.675, 0.475, 0.800), (0.635, 0.675, 0.595, 0.800)]
    for x1, y1, x2, y2 in drops:
        if seg_dist(u, v, x1, y1, x2, y2) <= 0.026:
            return True
    return False


def sample(u, v):
    """返回 (r,g,b,a) 0..255 的浮点，alpha 0..1 单独返回。"""
    r = g = b = a = 0.0

    def over(sr, sg, sb, sa):
        nonlocal r, g, b, a
        r = sr * sa + r * (1 - sa)
        g = sg * sa + g * (1 - sa)
        b = sb * sa + b * (1 - sa)
        a = sa + a * (1 - sa)

    # 背景圆：垂直渐变 #3B82F6 -> #1D4ED8
    if circle(u, v, 0.5, 0.5, 0.47):
        t = clamp((v - 0.06) / 0.88)
        over(59 + (29 - 59) * t, 130 + (78 - 130) * t, 246 + (216 - 246) * t, 1.0)
    if in_cloud(u, v):
        over(255, 255, 255, 0.97)
    if in_drops(u, v):
        over(219, 234, 254, 0.95)
    return r, g, b, a


def render(size):
    ss = 4
    W = size * ss
    hi = []
    for y in range(W):
        row = []
        for x in range(W):
            u = (x + 0.5) / W
            v = (y + 0.5) / W
            row.append(sample(u, v))
        hi.append(row)
    # 预乘 alpha 后做 4x4 盒式降采样
    out = []
    for y in range(size):
        row = []
        for x in range(size):
            pr = pg = pb = pa = 0.0
            for dy in range(ss):
                for dx in range(ss):
                    r, g, b, a = hi[y * ss + dy][x * ss + dx]
                    pr += r * a
                    pg += g * a
                    pb += b * a
                    pa += a
            n = ss * ss
            pa /= n
            if pa > 1e-6:
                pr /= (pa * n)
                pg /= (pa * n)
                pb /= (pa * n)
            row.append((pr, pg, pb, pa))
        out.append(row)
    return out


def build_ico(sizes):
    images = []
    for s in sizes:
        px = render(s)
        # XOR 位图：BGRA，自下而上
        xor = bytearray()
        for y in range(s - 1, -1, -1):
            for x in range(s):
                r, g, b, a = px[y][x]
                xor += bytes((int(clamp(b, 0, 255) + 0.5), int(clamp(g, 0, 255) + 0.5),
                              int(clamp(r, 0, 255) + 0.5), int(clamp(a, 0, 1) * 255 + 0.5)))
        mask_row = ((s + 31) // 32) * 4
        mask = bytes(mask_row * s)
        dib = struct.pack("<IiiHHIIiiII", 40, s, s * 2, 1, 32, 0, len(xor) + len(mask), 0, 0, 0, 0) + bytes(xor) + mask
        images.append((s, dib))
    header = struct.pack("<HHH", 0, 1, len(images))
    entries = b""
    offset = 6 + 16 * len(images)
    for s, dib in images:
        w = 0 if s >= 256 else s
        entries += struct.pack("<BBBBHHII", w, w, 0, 0, 1, 32, len(dib), offset)
        offset += len(dib)
    return header + entries + b"".join(d for _, d in images)


if __name__ == "__main__":
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    ico = build_ico([16, 24, 32, 48])
    with open(OUT, "wb") as f:
        f.write(ico)
    print("wrote", os.path.abspath(OUT), len(ico), "bytes")
