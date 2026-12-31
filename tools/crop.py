# -*- coding: utf-8 -*-
"""裁剪并放大 BMP 区域，便于检查界面细节：python crop.py in.bmp out.bmp x y w h [scale]"""
import struct
import sys


def read_bmp(path):
    d = open(path, "rb").read()
    off = struct.unpack_from("<I", d, 10)[0]
    w, h = struct.unpack_from("<ii", d, 18)
    bpp = struct.unpack_from("<H", d, 28)[0]
    assert bpp == 32 and h < 0, "expect top-down 32bpp bmp"
    h = -h
    rows = []
    for y in range(h):
        s = off + y * w * 4
        rows.append(d[s:s + w * 4])
    return w, h, rows


def write_bmp(path, w, h, rows):
    stride = w * 4
    total = 54 + stride * h
    with open(path, "wb") as f:
        f.write(b"BM" + struct.pack("<IHHI", total, 0, 0, 54))
        f.write(struct.pack("<IiiHHIIiiII", 40, w, -h, 1, 32, 0, stride * h, 0, 0, 0, 0))
        for r in rows:
            f.write(r)


if __name__ == "__main__":
    inp, outp = sys.argv[1], sys.argv[2]
    x, y, cw, ch = map(int, sys.argv[3:7])
    scale = int(sys.argv[7]) if len(sys.argv) > 7 else 2
    w, h, rows = read_bmp(inp)
    x = max(0, min(x, w - 1)); y = max(0, min(y, h - 1))
    cw = min(cw, w - x); ch = min(ch, h - y)
    nw, nh = cw * scale, ch * scale
    nrows = []
    for yy in range(ch):
        src = rows[y + yy]
        line = bytearray()
        for xx in range(cw):
            px = src[(x + xx) * 4:(x + xx) * 4 + 4]
            for _ in range(scale):
                line += px
        for _ in range(scale):
            nrows.append(bytes(line))
    write_bmp(outp, nw, nh, nrows)
    print("cropped", cw, "x", ch, "->", nw, "x", nh)
