# -*- coding: utf-8 -*-
"""开发期界面探测：向窗口发消息切换选项卡/点按钮，并截图。"""
import ctypes
import ctypes.wintypes as wt
import sys
import time

sys.path.insert(0, "tools")
import shot

user32 = ctypes.windll.user32
gdi32 = ctypes.windll.gdi32

WM_LBUTTONDOWN = 0x0201
WM_LBUTTONUP = 0x0202
BM_CLICK = 0x00F5
WM_CLOSE = 0x0010
MK_LBUTTON = 1


def children(hwnd):
    out = []

    @ctypes.WINFUNCTYPE(ctypes.c_bool, wt.HWND, wt.LPARAM)
    def cb(h, lparam):
        cls = ctypes.create_unicode_buffer(256)
        user32.GetClassNameW(h, cls, 256)
        n = user32.GetWindowTextLengthW(h)
        buf = ctypes.create_unicode_buffer(n + 1)
        user32.GetWindowTextW(h, buf, n + 1)
        r = wt.RECT()
        user32.GetWindowRect(h, ctypes.byref(r))
        out.append((h, cls.value, buf.value, r))
        return True

    user32.EnumChildWindows(hwnd, cb, 0)
    return out


def click_at(hwnd, x, y):
    """在窗口客户区坐标 (x,y) 模拟一次鼠标左键点击。"""
    lp = (y << 16) | (x & 0xFFFF)
    user32.PostMessageW(hwnd, WM_LBUTTONDOWN, MK_LBUTTON, lp)
    time.sleep(0.05)
    user32.PostMessageW(hwnd, WM_LBUTTONUP, 0, lp)


def find_top(title_part):
    return shot.find_window(title_part)


def main():
    cmd = sys.argv[1]
    wins = find_top("天气提醒 · 天气提醒")
    if not wins:
        print("main window not found")
        return 1
    main_hwnd = wins[0][0]
    user32.ShowWindow(main_hwnd, 9)
    user32.SetForegroundWindow(main_hwnd)
    time.sleep(0.4)

    if cmd == "tab":
        idx = int(sys.argv[2])
        for (h, cls, text, r) in children(main_hwnd):
            if "SysTabControl32" in cls:
                # 客户区坐标：三个页签大致等宽分布
                xs = [22, 86, 150]
                cr = wt.RECT()
                user32.GetClientRect(h, ctypes.byref(cr))
                click_at(h, xs[idx], 12)
                time.sleep(0.5)
                break
        w, h = shot.grab(main_hwnd, sys.argv[3])
        print("grabbed tab", idx, w, h)
    elif cmd == "click":
        label = sys.argv[2]
        for (h, cls, text, r) in children(main_hwnd):
            if text.replace("&", "") == label and "BUTTON" in cls:
                user32.PostMessageW(h, BM_CLICK, 0, 0)
                print("clicked", label, hex(h))
                break
        else:
            print("button not found:", label)
            for (h, cls, text, r) in children(main_hwnd):
                if text:
                    print("  child:", cls, repr(text))
    elif cmd == "grab":
        part = sys.argv[2]
        out = sys.argv[3]
        ws = find_top(part)
        if not ws:
            print("window not found:", part)
            return 1
        w, h = shot.grab(ws[0][0], out)
        print("grabbed", ws[0][1], hex(ws[0][0]), w, h)
    elif cmd == "close":
        part = sys.argv[2]
        ws = find_top(part)
        if ws:
            user32.PostMessageW(ws[0][0], WM_CLOSE, 0, 0)
            print("closed", ws[0][1])
    elif cmd == "list":
        for (h, cls, text, r) in children(main_hwnd):
            if text or "BUTTON" in cls or "SysTab" in cls or "EDIT" in cls or "COMBOBOX" in cls:
                print(hex(h), cls.split(".")[-1][:24], repr(text)[:50], (r.left, r.top, r.right - r.left, r.bottom - r.top))
    return 0


if __name__ == "__main__":
    sys.exit(main())
