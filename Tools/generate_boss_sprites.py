#!/usr/bin/env python3
"""
Procedural 4x-supersampled flat-vector boss sprite generator for Siege Front (Part B).
Matches Layer Lab CasualMonsters style 1:1:
  - Exact 5.0 px @ 100 PPU uniform #101010 outer stroke (round joins/caps) via EDT
  - Exact faction palettes sampled from green_slime, goblin_green, skull PNGs
  - Flat fills with at most one soft shade (zero hard vertical two-tone splits)
  - Solid dark #101010 eyes (zero glossy irises)
  - 3/4 LEFT native facing (flipped horizontally by BossCombatHelper when facing right)
  - Round hands overlapping weapon grips, pivot centered right at each joint
  - >= 10% transparent padding on all 4 sides (exceeds 8% spec minimum)

Outputs:
  Assets/_Assets/Sprites/Bosses/<BossName>/*.png
  Assets/_Assets/Sprites/Bosses/boss_pivots.json   (exact pivots consumed by SiegeFrontBossArtSetup.cs)
  Optional preview sheet via --preview <path>
"""

import argparse
import json
import math
import os
import sys
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

SS = 4                      # 4x supersampling (400 px = 1 wu -> Lanczos down to 100 PPU)
OUTLINE_PX_1X = 5.0         # Measured median outline thickness of Layer Lab regular units
OUTLINE_SS = OUTLINE_PX_1X * SS
OUTLINE_COL = (0x10, 0x10, 0x10, 255)  # #101010

# Sampled Layer Lab palettes
SLIME_GREEN = (0x50, 0xE8, 0x78, 255)
SLIME_SHADE = (0x38, 0xD0, 0x68, 255)
SLIME_HIGHLIGHT = (0xB0, 0xF8, 0xC8, 255)
SLIME_BLUSH = (0x92, 0xB8, 0x42, 255)   # Matches slime_king olive-warm cheeks
SLIME_CAPE = (0xA8, 0x3E, 0x6E, 255)
SLIME_CAPE_SHADE = (0x82, 0x2C, 0x54, 255)
SLIME_GEM = (0xEC, 0x58, 0x7E, 255)
SLIME_GEM_HI = (0xFA, 0xA8, 0xBC, 255)

GOBLIN_GREEN = (0x98, 0xE8, 0x58, 255)
GOBLIN_SHADE = (0x7E, 0xCC, 0x42, 255)
GOBLIN_NOSE = (0xF2, 0xAC, 0x32, 255)
GOBLIN_CLOTH = (0x98, 0x78, 0x60, 255)
GOBLIN_CLOTH_SHADE = (0x78, 0x5C, 0x46, 255)
GOBLIN_CAPE = (0xB8, 0x3B, 0x32, 255)
GOBLIN_CAPE_SHADE = (0x8C, 0x2A, 0x24, 255)
HORN_CREAM = (0xE8, 0xD8, 0x88, 255)
HORN_SHADE = (0xC9, 0xB6, 0x68, 255)

BONE_WHITE = (0xF8, 0xF8, 0xE8, 255)
BONE_SHADE = (0xD8, 0xD8, 0xC6, 255)
BONE_RIB = (0x9E, 0x9E, 0x94, 255)
BONE_HORN = (0xE8, 0xE0, 0xA8, 255)
BONE_HORN_SHADE = (0xC9, 0xC0, 0x86, 255)

GOLD = (0xF8, 0xD0, 0x58, 255)
GOLD_SHADE = (0xE0, 0xA0, 0x30, 255)
WOOD = (0x8A, 0x5C, 0x3A, 255)
WOOD_DARK = (0x66, 0x42, 0x28, 255)
IRON = (0x6A, 0x73, 0x7E, 255)
IRON_DARK = (0x4D, 0x54, 0x5E, 255)
IRON_LIGHT = (0x8A, 0x94, 0xA0, 255)
BLADE_STEEL = (0xC6, 0xCE, 0xD6, 255)
BLADE_SHADE = (0x9C, 0xA6, 0xB0, 255)
CRIMSON = (0xC9, 0x3B, 0x35, 255)
CRIMSON_DARK = (0x9A, 0x28, 0x24, 255)

ROBE_PURPLE = (0x4A, 0x34, 0x70, 255)
ROBE_DARK = (0x34, 0x22, 0x52, 255)
ROBE_VOID = (0x20, 0x16, 0x32, 255)
ORB_CYAN = (0x3D, 0xD9, 0xD6, 255)
ORB_HI = (0xB8, 0xFA, 0xF8, 255)

EYE_DARK = (0x10, 0x10, 0x10, 255)


# ---------------------------------------------------------------------------
# Geometry & EDT Outline Engine
# ---------------------------------------------------------------------------

def smoothstep(edge0, edge1, x):
    t = np.clip((x - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def make_mask(w, h):
    return Image.new("L", (w * SS, h * SS), 0)


def make_rgba(w, h):
    return Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))


def rounded_blob_pts(cx, cy, rx, ry, top_taper=1.0, bot_flat=0.0, n=96):
    pts = []
    for i in range(n):
        a = 2.0 * math.pi * i / n
        ca, sa = math.cos(a), math.sin(a)
        x = ca * rx
        y = sa * ry
        # Slightly narrow top or flatten bottom (image y grows downward: sa<0 is top)
        if sa < 0:
            x *= 1.0 - (1.0 - top_taper) * ((-sa) ** 1.4)
        else:
            y *= 1.0 - bot_flat * (sa ** 2.0)
        pts.append((cx + x, cy + y))
    return pts


def bezier_poly(segments, steps=24):
    """segments: list of tuples (p0, p1, p2, p3) cubic Beziers."""
    pts = []
    for (p0, p1, p2, p3) in segments:
        for i in range(steps):
            t = i / float(steps)
            mt = 1.0 - t
            x = mt**3 * p0[0] + 3*mt**2*t * p1[0] + 3*mt*t**2 * p2[0] + t**3 * p3[0]
            y = mt**3 * p0[1] + 3*mt**2*t * p1[1] + 3*mt*t**2 * p2[1] + t**3 * p3[1]
            pts.append((x, y))
    return pts


def capsule_pts(p0, p1, r0, r1=None, steps=20):
    if r1 is None:
        r1 = r0
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    ang = math.atan2(dy, dx)
    pts = []
    for i in range(steps + 1):
        a = ang + math.pi * 0.5 + math.pi * i / steps
        pts.append((p0[0] + math.cos(a) * r0, p0[1] + math.sin(a) * r0))
    for i in range(steps + 1):
        a = ang - math.pi * 0.5 + math.pi * i / steps
        pts.append((p1[0] + math.cos(a) * r1, p1[1] + math.sin(a) * r1))
    return pts


def round_rect_pts(x0, y0, x1, y1, r, steps=10):
    r = min(r, (x1 - x0) * 0.5, (y1 - y0) * 0.5)
    corners = [
        (x1 - r, y0 + r, -math.pi/2, 0.0),
        (x1 - r, y1 - r, 0.0, math.pi/2),
        (x0 + r, y1 - r, math.pi/2, math.pi),
        (x0 + r, y0 + r, math.pi, 3*math.pi/2),
    ]
    pts = []
    for (cx, cy, a0, a1) in corners:
        for i in range(steps + 1):
            a = a0 + (a1 - a0) * (i / steps)
            pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    return pts


def rot_pts(pts, cx, cy, deg):
    rad = math.radians(deg)
    c, s = math.cos(rad), math.sin(rad)
    return [(cx + (x - cx)*c - (y - cy)*s, cy + (x - cx)*s + (y - cy)*c) for (x, y) in pts]


def scale_pts(pts):
    return [(x * SS, y * SS) for (x, y) in pts]


def draw_outlined_layer(base_rgba, mask_img, fill_rgba, shade_fn=None, outline_px=OUTLINE_PX_1X):
    """
    Renders a single closed silhouette with:
      1) Exact uniform EDT outer stroke of width outline_px (at 1x) in #101010
      2) Crisp anti-aliased interior fill clipped to mask
      3) Optional shade_fn(interior_rgba) drawn INSIDE the mask (never over outline!)
    """
    w_ss, h_ss = mask_img.size
    m_arr = np.array(mask_img) > 127
    dist_out = ndimage.distance_transform_edt(~m_arr)
    stroke_ss = outline_px * SS
    aa = 1.4
    # Outer stroke alpha covers dist_out <= stroke_ss
    out_a = (1.0 - smoothstep(stroke_ss - aa, stroke_ss + aa, dist_out))
    # Interior fill alpha covers m_arr
    dist_in = ndimage.distance_transform_edt(m_arr)
    in_a = smoothstep(0.0, aa * 1.2, dist_in)

    # Layer 1: Outline stroke behind fill
    out_layer = np.zeros((h_ss, w_ss, 4), dtype=np.uint8)
    out_layer[..., 0] = OUTLINE_COL[0]
    out_layer[..., 1] = OUTLINE_COL[1]
    out_layer[..., 2] = OUTLINE_COL[2]
    out_layer[..., 3] = np.clip(out_a * 255.0, 0, 255).astype(np.uint8)
    out_img = Image.fromarray(out_layer, "RGBA")

    # Layer 2: Interior fill (plus optional clipped shade details)
    interior = Image.new("RGBA", (w_ss, h_ss), (0, 0, 0, 0))
    fill_flat = Image.new("RGBA", (w_ss, w_ss if False else h_ss), fill_rgba)
    interior.paste(fill_flat, (0, 0), mask_img)
    if shade_fn is not None:
        detail = Image.new("RGBA", (w_ss, h_ss), (0, 0, 0, 0))
        shade_fn(ImageDraw.Draw(detail), detail)
        # Clip detail strictly to mask
        d_arr = np.array(detail)
        d_arr[..., 3] = (d_arr[..., 3].astype(np.float32) * (np.array(mask_img).astype(np.float32) / 255.0)).astype(np.uint8)
        detail = Image.fromarray(d_arr, "RGBA")
        interior = Image.alpha_composite(interior, detail)

    # Soften interior alpha slightly with dist_in so edge blends cleanly over outline
    int_arr = np.array(interior)
    int_arr[..., 3] = (int_arr[..., 3].astype(np.float32) * in_a).astype(np.uint8)
    interior = Image.fromarray(int_arr, "RGBA")

    composed = Image.alpha_composite(out_img, interior)
    base_rgba.alpha_composite(composed)


def draw_solid_poly(img, pts, color):
    ImageDraw.Draw(img).polygon(scale_pts(pts), fill=color)


def draw_solid_ellipse(img, cx, cy, rx, ry, color, deg=0.0):
    pts = rounded_blob_pts(cx, cy, rx, ry, n=64)
    if deg != 0.0:
        pts = rot_pts(pts, cx, cy, deg)
    draw_solid_poly(img, pts, color)


def finish_part(canvas_ss, out_dir, name, pivot_px_1x, min_pad_ratio=0.10):
    """
    Downsamples 4x -> 1x with Lanczos, guarantees >= min_pad_ratio transparent margin
    on all 4 sides, updates pivot to stay exact if extra padding was added.
    Returns Unity normalized pivot (px/w, 1 - py/h) and 1x size.
    """
    w1 = canvas_ss.width // SS
    h1 = canvas_ss.height // SS
    img = canvas_ss.resize((w1, h1), Image.Resampling.LANCZOS)
    arr = np.array(img)
    ys, xs = np.where(arr[..., 3] > 2)
    if len(xs) == 0:
        raise RuntimeError(f"Empty sprite: {name}")
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    bw, bh = x1 - x0, y1 - y0

    # Ensure >= min_pad_ratio transparent padding on all 4 sides
    pad_l_req = max(6, int(math.ceil(w1 * min_pad_ratio)))
    pad_r_req = max(6, int(math.ceil(w1 * min_pad_ratio)))
    pad_t_req = max(6, int(math.ceil(h1 * min_pad_ratio)))
    pad_b_req = max(6, int(math.ceil(h1 * min_pad_ratio)))

    # Actually pad against final width so pad / final_w >= min_pad_ratio
    need_w = int(math.ceil(bw / (1.0 - 2.0 * min_pad_ratio)))
    need_h = int(math.ceil(bh / (1.0 - 2.0 * min_pad_ratio)))
    pad_l = x0
    pad_r = w1 - x1
    pad_t = y0
    pad_b = h1 - y1

    extra_l = max(0, max(pad_l_req, int(math.ceil((need_w - bw) * 0.5))) - pad_l)
    extra_r = max(0, max(pad_r_req, int(math.ceil((need_w - bw) * 0.5))) - pad_r)
    extra_t = max(0, max(pad_t_req, int(math.ceil((need_h - bh) * 0.5))) - pad_t)
    extra_b = max(0, max(pad_b_req, int(math.ceil((need_h - bh) * 0.5))) - pad_b)

    if extra_l or extra_r or extra_t or extra_b:
        nw = w1 + extra_l + extra_r
        nh = h1 + extra_t + extra_b
        padded = Image.new("RGBA", (nw, nh), (0, 0, 0, 0))
        padded.paste(img, (extra_l, extra_t))
        img = padded
        px = pivot_px_1x[0] + extra_l
        py = pivot_px_1x[1] + extra_t
        w1, h1 = nw, nh
    else:
        px, py = pivot_px_1x

    # Verify margin strictly >= 8%
    arr2 = np.array(img)
    ys2, xs2 = np.where(arr2[..., 3] > 2)
    ml = xs2.min() / w1
    mr = (w1 - 1 - xs2.max()) / w1
    mt = ys2.min() / h1
    mb = (h1 - 1 - ys2.max()) / h1
    assert min(ml, mr, mt, mb) >= 0.08, f"{name} pad too small: l={ml:.3f} r={mr:.3f} t={mt:.3f} b={mb:.3f}"

    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, f"{name}.png")
    img.save(path, "PNG")

    # Unity pivot: bottom-left origin
    norm_px = px / float(w1)
    norm_py = 1.0 - (py / float(h1))
    return {
        "file": f"{name}.png",
        "size": [w1, h1],
        "pivot": [round(norm_px, 4), round(norm_py, 4)],
        "margins": [round(ml, 3), round(mr, 3), round(mt, 3), round(mb, 3)],
    }


def add_poly(mask, pts):
    ImageDraw.Draw(mask).polygon(scale_pts(pts), fill=255)


def add_ellipse(mask, cx, cy, rx, ry, deg=0.0):
    pts = rounded_blob_pts(cx, cy, rx, ry, n=64)
    if deg != 0.0:
        pts = rot_pts(pts, cx, cy, deg)
    add_poly(mask, pts)


def add_capsule(mask, p0, p1, r0, r1=None):
    add_poly(mask, capsule_pts(p0, p1, r0, r1))


def add_round_rect(mask, x0, y0, x1, y1, r):
    add_poly(mask, round_rect_pts(x0, y0, x1, y1, r))


# ---------------------------------------------------------------------------
# 1. SLIME QUEEN (Wave 10, 3/4 LEFT, matches green_slime palette & dome!)
# ---------------------------------------------------------------------------

def build_slime_queen(out_dir):
    info = {}

    # Body_Main: fat rounded dome ~1.50 wu wide x 1.24 wu tall, exact green_slime color
    w, h = 216, 184
    c = make_rgba(w, h)
    m = make_mask(w, h)
    cx, base_y = w * 0.5, 148.0
    body_pts = rounded_blob_pts(cx, base_y - 61.0, 74.0, 62.0, top_taper=0.80, bot_flat=0.28, n=120)
    add_poly(m, body_pts)

    def body_shade(d, img):
        # One soft bottom shade oval + 1 subtle specular bubble (exact slime_king style)
        draw_solid_ellipse(img, cx, base_y - 24.0, 56.0, 20.0, SLIME_SHADE)
        draw_solid_ellipse(img, cx + 31.0, base_y - 90.0, 11.0, 11.0, SLIME_HIGHLIGHT)

    draw_outlined_layer(c, m, SLIME_GREEN, body_shade)
    info["Body_Main"] = finish_part(c, out_dir, "Body_Main", (cx, base_y))

    # Face: 3/4 LEFT stern cute queen face (solid #101010 angry oval eyes + pill mouth + cheeks)
    w, h = 132, 84
    c = make_rgba(w, h)
    d = ImageDraw.Draw(c)
    fcx, fcy = w * 0.5, h * 0.5
    # Cheeks behind eyes (Layer Lab slime_king style)
    draw_solid_ellipse(c, fcx - 29, fcy + 10, 10, 7.5, SLIME_BLUSH)
    draw_solid_ellipse(c, fcx + 22, fcy + 10, 10, 7.5, SLIME_BLUSH)
    # Solid dark #101010 eyes with subtle royal frown slant (zero glossy irises!)
    draw_solid_ellipse(c, fcx - 19, fcy - 1, 7.5, 8.5, EYE_DARK)
    draw_solid_ellipse(c, fcx + 12, fcy - 1, 7.5, 8.5, EYE_DARK)
    # Thick angry brow bars touching eyes (exact Layer Lab slime_king style)
    draw_solid_poly(c, capsule_pts((fcx - 30, fcy - 11), (fcx - 10, fcy - 4), 4.0, 4.0), EYE_DARK)
    draw_solid_poly(c, capsule_pts((fcx + 2, fcy - 4), (fcx + 22, fcy - 11), 4.0, 4.0), EYE_DARK)
    # Small flat pill mouth
    draw_solid_poly(c, capsule_pts((fcx - 9, fcy + 11), (fcx + 2, fcy + 11), 3.6, 3.6), EYE_DARK)
    info["Face"] = finish_part(c, out_dir, "Face", (fcx, fcy))

    # Crown: chunky 3-point golden crown curved to seat snugly on top of slime dome
    w, h = 128, 96
    c = make_rgba(w, h)
    m = make_mask(w, h)
    ccx, cby = w * 0.5, 68.0
    crown_pts = [
        (ccx - 34, cby),
        (ccx - 41, cby - 30),
        (ccx - 18, cby - 15),
        (ccx,      cby - 40),
        (ccx + 18, cby - 15),
        (ccx + 41, cby - 30),
        (ccx + 34, cby),
        (ccx,      cby + 5),
    ]
    # Round corners softly via union with small circles at tips
    add_poly(m, crown_pts)
    for (tx, ty) in [(ccx - 40, cby - 29), (ccx, cby - 39), (ccx + 40, cby - 29)]:
        add_ellipse(m, tx, ty, 5.2, 5.2)

    def crown_shade(d, img):
        # Single curved rim shade band
        band = [
            (ccx - 45, cby - 9),
            (ccx,      cby - 4),
            (ccx + 45, cby - 9),
            (ccx + 45, cby + 16),
            (ccx - 45, cby + 16),
        ]
        draw_solid_poly(img, band, GOLD_SHADE)
        # Single simple royal center gem (flat fill + subtle highlight)
        draw_solid_ellipse(img, ccx - 3, cby - 7, 7.5, 8.5, SLIME_GEM)
        draw_solid_ellipse(img, ccx - 5.5, cby - 9.5, 2.6, 2.6, SLIME_GEM_HI)

    draw_outlined_layer(c, m, GOLD, crown_shade)
    info["Crown"] = finish_part(c, out_dir, "Crown", (ccx, cby))

    # Cape_Back: WIDE royal mantle wrapping cleanly behind BOTH sides of the dome (lifts clear of ground shadow!)
    w, h = 228, 136
    c = make_rgba(w, h)
    m = make_mask(w, h)
    pcx, pcy = w * 0.5, 38.0
    cape_poly = bezier_poly([
        ((pcx - 58, 26), (pcx - 20, 18), (pcx + 28, 18), (pcx + 62, 28)),
        ((pcx + 62, 28), (pcx + 84, 52), (pcx + 92, 82), (pcx + 82, 102)),
        ((pcx + 82, 102), (pcx + 34, 112), (pcx - 30, 110), (pcx - 82, 100)),
        ((pcx - 82, 100), (pcx - 88, 80), (pcx - 78, 52), (pcx - 58, 26)),
    ], steps=22)
    add_poly(m, cape_poly)

    def cape_shade(d, img):
        # Single bottom fold shade + simple clean gold hem band
        draw_solid_poly(img, [(pcx - 105, 80), (pcx + 110, 80), (pcx + 110, 128), (pcx - 105, 128)], SLIME_CAPE_SHADE)
        draw_solid_poly(img, [(pcx - 105, 89), (pcx + 110, 89), (pcx + 110, 99), (pcx - 105, 99)], GOLD)

    draw_outlined_layer(c, m, SLIME_CAPE, cape_shade)
    info["Cape_Back"] = finish_part(c, out_dir, "Cape_Back", (pcx, 38.0))

    # Scepter_Hand: straight gold scepter + gem cradle + round slime blob hand ON TOP
    w, h = 104, 172
    c = make_rgba(w, h)
    hx, hy = w * 0.5, 110.0
    # Shaft + bottom pommel + top cradle
    m_shaft = make_mask(w, h)
    add_capsule(m_shaft, (hx, 52.0), (hx, 140.0), 5.8, 5.8)
    add_ellipse(m_shaft, hx, 142.0, 9.5, 9.5)
    # Chunky gold cradle holding the gem
    add_round_rect(m_shaft, hx - 16, 46, hx + 16, 58, 6)
    add_capsule(m_shaft, (hx - 13, 52), (hx - 18, 34), 4.5, 4.0)
    add_capsule(m_shaft, (hx + 13, 52), (hx + 18, 34), 4.5, 4.0)
    draw_outlined_layer(c, m_shaft, GOLD)

    # Gem seated deeply inside cradle
    m_gem = make_mask(w, h)
    add_ellipse(m_gem, hx, 36.0, 14.5, 14.5)
    def gem_shade(d, img):
        draw_solid_ellipse(img, hx - 4.5, 31.5, 4.5, 4.5, SLIME_GEM_HI)
    draw_outlined_layer(c, m_gem, SLIME_GEM, gem_shade)

    # Round slime blob hand OVERLAPPING the grip!
    m_hand = make_mask(w, h)
    add_ellipse(m_hand, hx, hy, 12.5, 11.5)
    draw_outlined_layer(c, m_hand, SLIME_GREEN)

    info["Scepter_Hand"] = finish_part(c, out_dir, "Scepter_Hand", (hx, hy))
    return info


# ---------------------------------------------------------------------------
# 2. GOBLIN KING (Wave 20, 3/4 LEFT, matches goblin_green palette & silhouette!)
# ---------------------------------------------------------------------------

def build_goblin_king(out_dir):
    info = {}

    # Foot_Front & Foot_Back (stubby chunky iron boots matching heavy armor)
    for name in ("Foot_Front", "Foot_Back"):
        w, h = 64, 52
        c = make_rgba(w, h)
        m = make_mask(w, h)
        add_round_rect(m, 14, 14, 50, 38, 12)
        draw_outlined_layer(c, m, IRON, lambda d, img: draw_solid_poly(img, [(10, 30), (54, 30), (54, 42), (10, 42)], IRON_DARK))
        info[name] = finish_part(c, out_dir, name, (32.0, 18.0))

    # Cape_Back: WIDE royal crimson mantle starting from BOTH shoulders (clears boots cleanly!)
    w, h = 216, 148
    c = make_rgba(w, h)
    m = make_mask(w, h)
    pcx = w * 0.5
    cape_pts = bezier_poly([
        ((pcx - 54, 28), (pcx - 16, 20), (pcx + 20, 20), (pcx + 54, 28)),
        ((pcx + 54, 28), (pcx + 78, 56), (pcx + 86, 92), (pcx + 78, 114)),
        ((pcx + 78, 114), (pcx + 28, 122), (pcx - 24, 120), (pcx - 68, 112)),
        ((pcx - 68, 112), (pcx - 74, 88), (pcx - 68, 54), (pcx - 54, 28)),
    ], steps=22)
    add_poly(m, cape_pts)
    def gk_cape_shade(d, img):
        draw_solid_poly(img, [(pcx - 90, 94), (pcx + 90, 94), (pcx + 90, 138), (pcx - 90, 138)], GOBLIN_CAPE_SHADE)
        draw_solid_poly(img, [(pcx - 90, 102), (pcx + 90, 102), (pcx + 90, 111), (pcx - 90, 111)], GOLD)
    draw_outlined_layer(c, m, GOBLIN_CAPE, gk_cape_shade)
    info["Cape_Back"] = finish_part(c, out_dir, "Cape_Back", (pcx, 34.0))

    # Body_Torso: chunky lime-green blob torso + scalloped brown loincloth + simple iron belt/chestplate
    w, h = 168, 148
    c = make_rgba(w, h)
    m = make_mask(w, h)
    tcx, tby = w * 0.5, 118.0
    torso_pts = rounded_blob_pts(tcx, tby - 42.0, 56.0, 48.0, top_taper=0.84, bot_flat=0.20, n=96)
    add_poly(m, torso_pts)
    def gk_torso_shade(d, img):
        # Simple iron chest-harness/waist band for Heavy Armor read
        draw_solid_poly(img, [(tcx - 62, tby - 78), (tcx + 62, tby - 78), (tcx + 62, tby - 32), (tcx - 62, tby - 32)], IRON)
        draw_solid_poly(img, [(tcx - 62, tby - 44), (tcx + 62, tby - 44), (pcx if False else tcx + 62, tby - 30), (tcx - 62, tby - 30)], IRON_DARK)
        # Loincloth scalloped brown skirt (exact Layer Lab goblin.png!)
        cloth = [
            (tcx - 62, tby - 32),
            (tcx + 62, tby - 32),
            (tcx + 62, tby + 16),
            (tcx - 62, tby + 16),
        ]
        draw_solid_poly(img, cloth, GOBLIN_CLOTH)
        # Dark divider line above skirt
        draw_solid_poly(img, capsule_pts((tcx - 60, tby - 32), (tcx + 60, tby - 32), 2.5), OUTLINE_COL)
        # Simple gold belt buckle (no rivets!)
        b_pts = round_rect_pts(tcx - 16, tby - 46, tcx + 10, tby - 23, 5)
        draw_solid_poly(img, b_pts, OUTLINE_COL)
        draw_solid_poly(img, round_rect_pts(tcx - 12, tby - 42, tcx + 6, tby - 27, 3), GOLD)
        draw_solid_poly(img, round_rect_pts(tcx - 6, tby - 37, tcx + 0, tby - 32, 2), IRON_DARK)
    draw_outlined_layer(c, m, GOBLIN_GREEN, gk_torso_shade)
    info["Body_Torso"] = finish_part(c, out_dir, "Body_Torso", (tcx, tby - 4.0))

    # Pauldron_Front & Pauldron_Back: smooth rounded iron domes with 1 soft top shine
    for name, rx, ry in (("Pauldron_Front", 24.0, 20.0), ("Pauldron_Back", 21.0, 18.0)):
        w, h = 76, 68
        c = make_rgba(w, h)
        m = make_mask(w, h)
        add_ellipse(m, w * 0.5, h * 0.52, rx, ry)
        def p_shade(d, img, rx=rx, ry=ry):
            draw_solid_ellipse(img, w * 0.5 + 4, h * 0.52 - 7, rx * 0.45, ry * 0.30, IRON_LIGHT)
            draw_solid_poly(img, [(0, h * 0.52 + 8), (w, h * 0.52 + 8), (w, h), (0, h)], GOLD_SHADE)
        draw_outlined_layer(c, m, IRON, p_shade)
        info[name] = finish_part(c, out_dir, name, (w * 0.5, h * 0.52))

    # Head_Crown: 3/4 LEFT plump goblin head + BOTH pointed ears matching Layer Lab + seated gold crown!
    w, h = 212, 176
    c = make_rgba(w, h)
    hcx, hcy = w * 0.5, 108.0

    # Combined silhouette: BOTH ears + head blob (exact Layer Lab goblin.png rounded pointed ears!)
    m_head = make_mask(w, h)
    # Front/far ear on LEFT (-X), perked up-left matching Layer Lab goblin.png!
    ear_left = bezier_poly([
        ((hcx - 38, hcy - 14), (hcx - 56, hcy - 44), (hcx - 72, hcy - 46), (hcx - 68, hcy - 22)),
        ((hcx - 68, hcy - 22), (hcx - 64, hcy - 4), (hcx - 46, hcy + 10), (hcx - 34, hcy + 8)),
    ], steps=18)
    # Back/near ear on RIGHT (+X), larger perked chunky goblin ear matching baseline!
    ear_right = bezier_poly([
        ((hcx + 34, hcy - 14), (hcx + 62, hcy - 52), (hcx + 82, hcy - 48), (hcx + 76, hcy - 20)),
        ((hcx + 76, hcy - 20), (hcx + 70, hcy + 2), (hcx + 48, hcy + 14), (hcx + 32, hcy + 10)),
    ], steps=18)
    add_poly(m_head, ear_left)
    add_poly(m_head, ear_right)
    add_poly(m_head, rounded_blob_pts(hcx, hcy, 51.0, 42.0, top_taper=0.88, bot_flat=0.14, n=96))
    draw_outlined_layer(c, m_head, GOBLIN_GREEN, lambda d, img: draw_solid_ellipse(img, hcx + 4, hcy + 34, 48, 16, GOBLIN_SHADE))

    # Face features (3/4 LEFT: shifted -8 px left, exact Layer Lab goblin style!)
    fx = hcx - 8.0
    # Solid dark angled angry eyes (no glossy irises!)
    draw_solid_poly(c, capsule_pts((fx - 26, hcy - 12), (fx - 9, hcy - 6), 4.6, 4.6), EYE_DARK)
    draw_solid_poly(c, capsule_pts((fx + 6, hcy - 6), (fx + 23, hcy - 12), 4.6, 4.6), EYE_DARK)
    # Unoutlined yellow-orange oval nose (exact goblin.png!)
    draw_solid_ellipse(c, fx - 1, hcy + 3, 13.5, 9.8, GOBLIN_NOSE)
    # Stern little mouth + 2 tiny cute tusk nubs
    draw_solid_poly(c, capsule_pts((fx - 13, hcy + 19), (fx + 10, hcy + 19), 3.2, 3.2), EYE_DARK)
    for tx in (fx - 8, fx + 5):
        draw_solid_poly(c, [(tx - 3.5, hcy + 18), (tx + 3.5, hcy + 18), (tx, hcy + 10)], BONE_WHITE)

    # Chunky gold crown seated squarely across top of head (between both ears!)
    m_cr = make_mask(w, h)
    cby = hcy - 28.0
    crown_pts = [
        (hcx - 38, cby + 4),
        (hcx - 41, cby - 28),
        (hcx - 19, cby - 12),
        (hcx - 2,  cby - 36),
        (hcx + 15, cby - 12),
        (hcx + 38, cby - 28),
        (hcx + 36, cby + 4),
        (hcx,      cby + 8),
    ]
    add_poly(m_cr, crown_pts)
    for (tx, ty) in [(hcx - 40, cby - 27), (hcx - 2, cby - 35), (hcx + 37, cby - 27)]:
        add_ellipse(m_cr, tx, ty, 4.6, 4.6)
    def gk_cr_shade(d, img):
        draw_solid_poly(img, [(hcx - 48, cby - 8), (hcx + 48, cby - 8), (hcx + 48, cby + 16), (hcx - 48, cby + 16)], IRON)
        draw_solid_ellipse(img, fx - 1, cby - 4, 6.2, 6.8, CRIMSON)
    draw_outlined_layer(c, m_cr, GOLD, gk_cr_shade)

    info["Head_Crown"] = finish_part(c, out_dir, "Head_Crown", (hcx, hcy + 36.0))

    # Weapon_Cleaver: CLEAN chunky royal broadsword (pommel -> grip -> guard -> straight tapered blade in ONE line!)
    w, h = 196, 112
    c = make_rgba(w, h)
    gx, gy = 132.0, 56.0  # Grip / hand center (blade points straight LEFT!)
    # Blade (continuous straight line from guard at gx-16 to rounded tip at x=30)
    m_blade = make_mask(w, h)
    blade_pts = [
        (gx - 12, gy - 15),
        (54.0,    gy - 19),
        (28.0,    gy - 2),
        (54.0,    gy + 19),
        (gx - 12, gy + 15),
    ]
    add_poly(m_blade, blade_pts)
    add_ellipse(m_blade, 30.0, gy - 1, 5.0, 5.0)
    def blade_shade(d, img):
        # Single clean flat bevel shade along lower half
        draw_solid_poly(img, [(20, gy + 1), (gx, gy + 1), (gx, gy + 28), (20, gy + 28)], BLADE_SHADE)
    draw_outlined_layer(c, m_blade, BLADE_STEEL, blade_shade)

    # Pommel + grip + rounded gold crossguard
    m_hilt = make_mask(w, h)
    add_capsule(m_hilt, (gx - 14, gy), (gx + 22, gy), 7.0, 7.0)
    add_ellipse(m_hilt, gx + 25, gy, 9.0, 9.0)
    add_round_rect(m_hilt, gx - 20, gy - 23, gx - 6, gy + 23, 6.5)
    draw_outlined_layer(c, m_hilt, GOLD)

    # Round goblin-green blob hand WRAPPED ON TOP of grip!
    m_hand = make_mask(w, h)
    add_ellipse(m_hand, gx, gy, 13.0, 12.0)
    draw_outlined_layer(c, m_hand, GOBLIN_GREEN)

    info["Weapon_Cleaver"] = finish_part(c, out_dir, "Weapon_Cleaver", (gx, gy))

    # Weapon_WarHorn: chunky curved ivory horn + round green blob hand WRAPPED ON TOP of middle!
    w, h = 128, 108
    c = make_rgba(w, h)
    hx, hy = 58.0, 58.0
    m_horn = make_mask(w, h)
    horn_poly = bezier_poly([
        ((30, 68), (44, 62), (62, 54), (74, 34)),
        ((74, 34), (76, 26), (92, 26), (98, 42)),
        ((98, 42), (96, 56), (76, 76), (34, 80)),
        ((34, 80), (26, 79), (26, 70), (30, 68)),
    ], steps=18)
    add_poly(m_horn, horn_poly)
    def horn_shade(d, img):
        # Two brown leather bands + mouth opening shadow
        draw_solid_poly(img, capsule_pts((50, 58), (56, 78), 4.0), GOBLIN_CLOTH)
        draw_solid_poly(img, capsule_pts((68, 42), (82, 62), 4.5), GOBLIN_CLOTH)
        draw_solid_ellipse(img, 88, 37, 8.5, 11.5, OUTLINE_COL, deg=35)
    draw_outlined_layer(c, m_horn, HORN_CREAM, horn_shade)

    # Round goblin-green blob hand WRAPPING THE HORN!
    m_hand = make_mask(w, h)
    add_ellipse(m_hand, hx, hy, 12.5, 11.5)
    draw_outlined_layer(c, m_hand, GOBLIN_GREEN)

    info["Weapon_WarHorn"] = finish_part(c, out_dir, "Weapon_WarHorn", (hx, hy))
    return info


# ---------------------------------------------------------------------------
# 3. NECROMANCER (Wave 30, 3/4 LEFT, Skull base + straight staff + joined hood!)
# ---------------------------------------------------------------------------

def build_necromancer(out_dir):
    info = {}

    # Cloak_Body: smooth rounded deep-purple robe extending low to meet shadow!
    # Shows faint bone rib V-window near top collar so he reads clearly as a robed Skull!
    w, h = 168, 178
    c = make_rgba(w, h)
    m = make_mask(w, h)
    ccx, cby = w * 0.5, 146.0
    cloak_pts = bezier_poly([
        ((ccx - 36, 36), (ccx - 10, 26), (ccx + 14, 26), (ccx + 38, 36)),
        ((ccx + 38, 36), (ccx + 56, 78), (ccx + 62, 118), (ccx + 56, 142)),
        ((ccx + 56, 142), (ccx + 28, 152), (ccx + 10, 142), (ccx,      149)),
        ((ccx,      149), (ccx - 14, 141), (ccx - 32, 152), (ccx - 54, 142)),
        ((ccx - 54, 142), (ccx - 60, 118), (ccx - 54, 78), (ccx - 36, 36)),
    ], steps=20)
    add_poly(m, cloak_pts)

    def cloak_shade(d, img):
        # Single bottom fold shade + clean gold hem trim (no jagged zigzag!)
        draw_solid_poly(img, [(ccx - 70, 114), (ccx + 70, 114), (ccx + 70, 160), (ccx - 70, 160)], ROBE_DARK)
        hem_pts = bezier_poly([
            ((ccx - 66, 128), (ccx - 32, 138), (ccx + 32, 138), (ccx + 66, 128)),
            ((ccx + 66, 128), (ccx + 66, 140), (ccx - 66, 140), (ccx - 66, 128)),
        ], steps=18)
        draw_solid_poly(img, hem_pts, GOLD)
        # Subtle central vertical gold stole
        draw_solid_poly(img, [(ccx - 14, 30), (ccx + 6, 30), (ccx + 6, 138), (ccx - 14, 138)], GOLD_SHADE)
        draw_solid_poly(img, [(ccx - 10, 30), (ccx + 2, 30), (ccx + 2, 138), (ccx - 10, 138)], GOLD)
        # Subtle ivory skull ribcage window peeking at upper chest
        rib_v = [(ccx - 20, 32), (ccx + 12, 32), (ccx - 4, 72)]
        draw_solid_poly(img, rib_v, OUTLINE_COL)
        draw_solid_poly(img, [(ccx - 15, 34), (ccx + 7, 34), (ccx - 4, 64)], BONE_WHITE)
        draw_solid_poly(img, capsule_pts((ccx - 13, 44), (ccx + 5, 44), 2.5), BONE_RIB)
        draw_solid_poly(img, capsule_pts((ccx - 9, 53), (ccx + 1, 53), 2.5), BONE_RIB)

    draw_outlined_layer(c, m, ROBE_PURPLE, cloak_shade)
    info["Cloak_Body"] = finish_part(c, out_dir, "Cloak_Body", (ccx, cby))

    # Hood_Back: rounded flowing pointed back hood trailing RIGHT (+X)
    w, h = 152, 138
    c = make_rgba(w, h)
    m = make_mask(w, h)
    hbx, hby = 68.0, 108.0
    hb_pts = bezier_poly([
        ((hbx - 36, hby), (hbx - 44, hby - 58), (hbx - 10, hby - 82), (hbx + 26, hby - 72)),
        ((hbx + 26, hby - 72), (hbx + 54, hby - 62), (hbx + 64, hby - 32), (hbx + 58, hby - 16)),
        ((hbx + 58, hby - 16), (hbx + 42, hby - 10), (hbx + 44, hby + 6), (hbx + 20, hby + 10)),
        ((hbx + 20, hby + 10), (hbx - 10, hby + 12), (hbx - 30, hby + 8), (hbx - 36, hby)),
    ], steps=20)
    add_poly(m, hb_pts)
    draw_outlined_layer(c, m, ROBE_DARK, lambda d, img: draw_solid_ellipse(img, hbx - 4, hby - 34, 34, 34, ROBE_VOID))
    info["Hood_Back"] = finish_part(c, out_dir, "Hood_Back", (hbx, hby))

    # Mantle_Shoulders: wide rounded collar joining hood cleanly to cloak!
    w, h = 152, 76
    c = make_rgba(w, h)
    m = make_mask(w, h)
    mcx, mcy = w * 0.5, 42.0
    mantle_pts = bezier_poly([
        ((mcx - 52, 22), (mcx - 20, 16), (mcx + 20, 16), (mcx + 52, 22)),
        ((mcx + 52, 22), (mcx + 58, 38), (mcx + 48, 52), (mcx + 30, 56)),
        ((mcx + 30, 56), (mcx + 8, 58), (mcx - 16, 58), (mcx - 38, 54)),
        ((mcx - 38, 54), (mcx - 56, 48), (mcx - 58, 34), (mcx - 52, 22)),
    ], steps=18)
    add_poly(m, mantle_pts)
    def mantle_shade(d, img):
        draw_solid_poly(img, [(mcx - 70, 42), (mcx + 70, 42), (mcx + 70, 68), (mcx - 70, 68)], GOLD)
    draw_outlined_layer(c, m, ROBE_PURPLE, mantle_shade)
    info["Mantle_Shoulders"] = finish_part(c, out_dir, "Mantle_Shoulders", (mcx, mcy))

    # Skull_Head: exact Layer Lab 3/4 LEFT skull + solid dark #101010 eye sockets!
    w, h = 104, 96
    c = make_rgba(w, h)
    m = make_mask(w, h)
    scx, scy = w * 0.5, 48.0
    add_poly(m, rounded_blob_pts(scx, scy - 6, 33.0, 26.0, top_taper=0.92, bot_flat=0.10, n=80))
    # 3 cute rounded scalloped jaw teeth (exact skull.png!)
    for tx in (scx - 15, scx - 2, scx + 11):
        add_ellipse(m, tx, scy + 20, 8.0, 8.0)
    def sk_shade(d, img):
        draw_solid_ellipse(img, scx + 4, scy + 28, 36, 12, BONE_SHADE)
    draw_outlined_layer(c, m, BONE_WHITE, sk_shade)
    # Solid dark #101010 eye sockets shifted LEFT for 3/4 LEFT (zero glossy irises!)
    draw_solid_ellipse(c, scx - 14, scy - 2, 8.5, 9.5, EYE_DARK)
    draw_solid_ellipse(c, scx + 8,  scy - 2, 8.5, 9.5, EYE_DARK)
    # Small oval nose cavity
    draw_solid_ellipse(c, scx - 3,  scy + 10, 4.8, 3.4, BONE_RIB)
    info["Skull_Head"] = finish_part(c, out_dir, "Skull_Head", (scx, scy + 26.0))

    # Hood_Front: rounded front cowl arch overlapping cleanly into Mantle_Shoulders!
    w, h = 136, 124
    c = make_rgba(w, h)
    m = make_mask(w, h)
    hfx, hfy = w * 0.5, 96.0
    # Draw thick curved cowl arch leaving open window for Skull_Head
    outer_pts = bezier_poly([
        ((hfx - 40, hfy + 4), (hfx - 48, hfy - 54), (hfx - 22, hfy - 78), (hfx + 4, hfy - 78)),
        ((hfx + 4, hfy - 78), (hfx + 36, hfy - 78), (hfx + 48, hfy - 44), (hfx + 44, hfy + 6)),
        ((hfx + 44, hfy + 6), (hfx + 30, hfy + 8), (hfx + 26, hfy - 4), (hfx + 24, hfy - 18)),
        ((hfx + 24, hfy - 18), (hfx + 26, hfy - 54), (hfx + 6, hfy - 58), (hfx - 8, hfy - 58)),
        ((hfx - 8, hfy - 58), (hfx - 28, hfy - 58), (hfx - 34, hfy - 32), (hfx - 30, hfy + 4)),
        ((hfx - 30, hfy + 4), (hfx - 34, hfy + 8), (hfx - 38, hfy + 8), (hfx - 40, hfy + 4)),
    ], steps=20)
    add_poly(m, outer_pts)
    def hf_shade(d, img):
        # Continuous clean gold trim hugging the entire outer arch of the front cowl (left + top + right!)
        rim_arc = bezier_poly([
            ((hfx - 40, hfy + 4), (hfx - 48, hfy - 54), (hfx - 22, hfy - 78), (hfx + 4, hfy - 78)),
            ((hfx + 4, hfy - 78), (hfx + 36, hfy - 78), (hfx + 48, hfy - 44), (hfx + 44, hfy + 6)),
        ], steps=22)
        for i in range(len(rim_arc) - 1):
            draw_solid_poly(img, capsule_pts(rim_arc[i], rim_arc[i + 1], 6.0), GOLD)
    draw_outlined_layer(c, m, ROBE_PURPLE, hf_shade)
    info["Hood_Front"] = finish_part(c, out_dir, "Hood_Front", (hfx, hfy))

    # Staff_Hand: ONE STRAIGHT wood staff + rounded crescent cradle + bone hand ON TOP!
    w, h = 104, 212
    c = make_rgba(w, h)
    sx, hy = w * 0.5, 114.0
    m_st = make_mask(w, h)
    # Single continuous straight staff pole (top cradle y=44 down to bottom cap y=184)
    add_capsule(m_st, (sx, 50.0), (sx, 182.0), 5.6, 5.6)
    add_ellipse(m_st, sx, 184.0, 7.5, 7.5)
    # Chunky curved crescent cradle holding the gem deeply at (sx, 36)
    add_round_rect(m_st, sx - 16, 44, sx + 16, 56, 5.5)
    add_capsule(m_st, (sx - 13, 49), (sx - 20, 30), 4.6, 4.0)
    add_capsule(m_st, (sx + 13, 49), (sx + 20, 30), 4.6, 4.0)
    draw_outlined_layer(c, m_st, WOOD, lambda d, img: draw_solid_poly(img, [(sx, 40), (sx + 26, 40), (sx + 26, 195), (sx, 195)], WOOD_DARK))

    # Cute round bone hand OVERLAPPING the straight staff pole!
    m_hand = make_mask(w, h)
    add_ellipse(m_hand, sx, hy, 12.0, 11.0)
    draw_outlined_layer(c, m_hand, BONE_WHITE, lambda d, img: draw_solid_ellipse(img, sx + 3, hy + 6, 10, 6, BONE_SHADE))

    info["Staff_Hand"] = finish_part(c, out_dir, "Staff_Hand", (sx, hy))
    # Also record exact local offset from Staff_Hand pivot to cradle orb seat!
    # In 1x coords: orb center sits at (sx, 36) vs pivot (sx, 114) -> dy = +78 px = +0.78 wu!
    info["Staff_Orb_LocalOffset"] = [0.0, round((hy - 36.0) / 100.0, 3)]

    # Staff_Orb: flat bright cyan orb seated snugly inside Staff_Hand's cradle!
    w, h = 64, 64
    c = make_rgba(w, h)
    m = make_mask(w, h)
    add_ellipse(m, w * 0.5, h * 0.5, 16.0, 16.0)
    draw_outlined_layer(c, m, ORB_CYAN, lambda d, img: draw_solid_ellipse(img, w * 0.5 + 5, h * 0.5 - 5, 5.2, 5.2, ORB_HI))
    info["Staff_Orb"] = finish_part(c, out_dir, "Staff_Orb", (w * 0.5, h * 0.5))

    return info


# ---------------------------------------------------------------------------
# 4. BONE TITAN (Wave 40, 3/4 LEFT, Skull base + NO vertical split + ONE continuous hammer!)
# ---------------------------------------------------------------------------

def build_bone_titan(out_dir):
    info = {}

    # Foot_Front & Foot_Back: chunky rounded iron boots
    for name in ("Foot_Front", "Foot_Back"):
        w, h = 80, 60
        c = make_rgba(w, h)
        m = make_mask(w, h)
        add_round_rect(m, 16, 14, 64, 44, 13)
        def boot_shade(d, img):
            draw_solid_poly(img, [(10, 26), (70, 26), (70, 32), (10, 32)], CRIMSON)
            draw_solid_poly(img, [(10, 34), (70, 34), (70, 48), (10, 48)], IRON_DARK)
        draw_outlined_layer(c, m, IRON, boot_shade)
        info[name] = finish_part(c, out_dir, name, (40.0, 20.0))

    # Hand_Back: rounded iron gauntlet fist on back shoulder
    w, h = 58, 58
    c = make_rgba(w, h)
    m = make_mask(w, h)
    add_ellipse(m, 29, 29, 14.5, 14.0)
    draw_outlined_layer(c, m, IRON, lambda d, img: draw_solid_ellipse(img, 33, 34, 10, 7, IRON_DARK))
    info["Hand_Back"] = finish_part(c, out_dir, "Hand_Back", (29.0, 29.0))

    # Torso_Ribs: HUGE chunky Layer Lab Skull ribcage — FLAT #F8F8E8 ivory, horizontal #9E9E94 ribs, NO vertical split!
    w, h = 188, 174
    c = make_rgba(w, h)
    m = make_mask(w, h)
    tcx, tby = w * 0.5, 142.0
    add_poly(m, rounded_blob_pts(tcx, tby - 58.0, 62.0, 60.0, top_taper=0.92, bot_flat=0.14, n=108))
    def titan_torso_shade(d, img):
        # Exact Layer Lab skull/body.png horizontal rib slots (NO vertical split!)
        draw_solid_poly(img, capsule_pts((tcx - 58, tby - 82), (tcx - 16, tby - 82), 5.8), BONE_RIB)
        draw_solid_poly(img, capsule_pts((tcx + 8,  tby - 82), (tcx + 56, tby - 82), 5.8), BONE_RIB)
        draw_solid_poly(img, capsule_pts((tcx - 60, tby - 60), (tcx - 16, tby - 60), 5.8), BONE_RIB)
        draw_solid_poly(img, capsule_pts((tcx + 8,  tby - 60), (tcx + 58, tby - 60), 5.8), BONE_RIB)
        # Soft single bottom curve shade
        draw_solid_ellipse(img, tcx + 2, tby - 4, 62, 22, BONE_SHADE)
        # Chunky dark iron waist belt + simple crimson buckle
        draw_solid_poly(img, [(tcx - 70, tby - 40), (tcx + 70, tby - 40), (tcx + 70, tby - 18), (tcx - 70, tby - 18)], IRON_DARK)
        draw_solid_poly(img, [(tcx - 70, tby - 40), (tcx + 70, tby - 40), (tcx + 70, tby - 36), (tcx - 70, tby - 36)], OUTLINE_COL)
        draw_solid_poly(img, [(tcx - 70, tby - 19), (tcx + 70, tby - 19), (tcx + 70, tby - 15), (tcx - 70, tby - 15)], OUTLINE_COL)
        draw_solid_poly(img, round_rect_pts(tcx - 16, tby - 43, tcx + 8, tby - 16, 4.5), OUTLINE_COL)
        draw_solid_poly(img, round_rect_pts(tcx - 12, tby - 39, tcx + 4, tby - 20, 3.0), CRIMSON)
        # Simple iron collar ring joining torso cleanly to skull head
        draw_solid_poly(img, [(tcx - 52, tby - 122), (tcx + 52, tby - 122), (tcx + 52, tby - 102), (tcx - 52, tby - 102)], IRON_DARK)
        draw_solid_poly(img, [(tcx - 52, tby - 108), (tcx + 52, tby - 108), (tcx + 52, tby - 103), (tcx - 52, tby - 103)], CRIMSON)
    draw_outlined_layer(c, m, BONE_WHITE, titan_torso_shade)
    info["Torso_Ribs"] = finish_part(c, out_dir, "Torso_Ribs", (tcx, tby - 4.0))

    # Pauldron_Front & Pauldron_Back: chunky smooth iron domes with 1 stubby ivory spike & crimson rim
    for name, rx, ry in (("Pauldron_Front", 31.0, 27.0), ("Pauldron_Back", 28.0, 24.0)):
        w, h = 104, 100
        c = make_rgba(w, h)
        m = make_mask(w, h)
        pcx, pcy = w * 0.5, 58.0
        # Tiny cute horn spike on top outer curve
        sp_dir = -1.0 if name == "Pauldron_Front" else 1.0
        m_sp = make_mask(w, h)
        add_poly(m_sp, [(pcx + sp_dir * 4, pcy - ry + 6), (pcx + sp_dir * 16, pcy - ry - 14), (pcx + sp_dir * 20, pcy - ry + 10)])
        draw_outlined_layer(c, m_sp, BONE_HORN)

        add_ellipse(m, pcx, pcy, rx, ry)
        def pd_shade(d, img, rx=rx, ry=ry):
            draw_solid_ellipse(img, pcx + 6, pcy - 9, rx * 0.42, ry * 0.28, IRON_LIGHT)
            draw_solid_poly(img, [(0, pcy + 10), (w, pcy + 10), (w, pcy + 17), (0, pcy + 17)], CRIMSON)
            draw_solid_poly(img, [(0, pcy + 17), (w, pcy + 17), (w, h), (0, h)], IRON_DARK)
        draw_outlined_layer(c, m, IRON, pd_shade)
        info[name] = finish_part(c, out_dir, name, (pcx, pcy))

    # Head_Helm: 3/4 LEFT Skull + Layer Lab Viking horned helm + SOLID DARK #101010 eyes!
    w, h = 216, 188
    c = make_rgba(w, h)
    hcx, hcy = w * 0.5, 118.0

    # Horns drawn FIRST (behind helm rim — exact skull_warrior.png!)
    m_horns = make_mask(w, h)
    horn_l = bezier_poly([
        ((hcx - 38, hcy - 22), (hcx - 72, hcy - 24), (hcx - 82, hcy - 54), (hcx - 66, hcy - 76)),
        ((hcx - 66, hcy - 76), (hcx - 56, hcy - 72), (hcx - 54, hcy - 50), (hcx - 32, hcy - 44)),
    ], steps=18)
    horn_r = bezier_poly([
        ((hcx + 34, hcy - 22), (hcx + 76, hcy - 24), (hcx + 88, hcy - 58), (hcx + 70, hcy - 82)),
        ((hcx + 70, hcy - 82), (hcx + 58, hcy - 76), (hcx + 54, hcy - 52), (hcx + 30, hcy - 44)),
    ], steps=18)
    add_poly(m_horns, horn_l)
    add_poly(m_horns, horn_r)
    draw_outlined_layer(c, m_horns, BONE_HORN, lambda d, img: draw_solid_poly(img, [(0, hcy - 30), (w, hcy - 30), (w, hcy + 10), (0, hcy + 10)], BONE_HORN_SHADE))

    # Skull head (flat ivory, NO vertical split!)
    m_sk = make_mask(w, h)
    add_poly(m_sk, rounded_blob_pts(hcx, hcy - 4, 48.0, 38.0, top_taper=0.90, bot_flat=0.10, n=96))
    for tx in (hcx - 23, hcx - 4, hcx + 15):
        add_ellipse(m_sk, tx, hcy + 29, 10.5, 10.5)
    draw_outlined_layer(c, m_sk, BONE_WHITE, lambda d, img: draw_solid_ellipse(img, hcx + 4, hcy + 36, 48, 12, BONE_SHADE))

    # Solid dark #101010 eye sockets (shifted left for 3/4 LEFT, zero glossy red irises!)
    draw_solid_ellipse(c, hcx - 22, hcy + 6, 11.2, 11.8, EYE_DARK)
    draw_solid_ellipse(c, hcx + 11, hcy + 6, 11.2, 11.8, EYE_DARK)
    # Angled slight brow line (cleanly visible below helm rim!)
    draw_solid_poly(c, capsule_pts((hcx - 34, hcy - 5), (hcx - 10, hcy - 1), 3.8, 3.8), EYE_DARK)
    draw_solid_poly(c, capsule_pts((hcx - 2,  hcy - 1), (hcx + 22, hcy - 5), 3.8, 3.8), EYE_DARK)
    # Small oval nose cavity
    draw_solid_ellipse(c, hcx - 6, hcy + 20, 6.0, 4.0, BONE_RIB)

    # Viking dome helm (exact skull_warrior.png rounded helmet silhouette — NO vertical nose stripe!)
    m_hlm = make_mask(w, h)
    helm_pts = bezier_poly([
        ((hcx - 50, hcy - 16), (hcx - 48, hcy - 68), (hcx - 20, hcy - 84), (hcx, hcy - 84)),
        ((hcx, hcy - 84), (hcx + 24, hcy - 84), (hcx + 50, hcy - 68), (hcx + 50, hcy - 16)),
        ((hcx + 50, hcy - 16), (hcx + 20, hcy - 10), (hcx - 20, hcy - 10), (hcx - 50, hcy - 16)),
    ], steps=22)
    add_poly(m_hlm, helm_pts)
    def helm_shade(d, img):
        # Single clean curved highlight + horizontal band matching skull_warrior.png
        draw_solid_ellipse(img, hcx + 14, hcy - 58, 16, 10, IRON_LIGHT)
        draw_solid_poly(img, [(hcx - 60, hcy - 30), (hcx + 60, hcy - 30), (hcx + 60, hcy - 18), (hcx - 60, hcy - 18)], IRON_DARK)
        # Small rounded crimson crest band on very top (keeps skull face clean & undivided!)
        draw_solid_poly(img, round_rect_pts(hcx - 10, hcy - 88, hcx + 4, hcy - 68, 5), CRIMSON)
    draw_outlined_layer(c, m_hlm, IRON, helm_shade)

    info["Head_Helm"] = finish_part(c, out_dir, "Head_Helm", (hcx, hcy + 36.0))

    # Weapon_GiantAxe: ONE CONTINUOUS DOUBLE-HEADED WARHAMMER!
    # Handle runs straight through center of socket, both solid hammer faces fused onto socket,
    # gauntlet hand drawn ON TOP of handle, generous transparent padding on ALL 4 sides!
    w, h = 232, 256
    c = make_rgba(w, h)
    # Build upright first, then rotate slightly? Actually upright vertical hammer rotates cleanly in BoneTitan.cs!
    # Let's angle gently (-12 deg top-left so it reads heroic like a resting great-hammer!).
    cx, cy_head = 114.0, 82.0   # Exact socket center
    hy_grip = 160.0             # Exact hand grip center on straight handle!

    # 1. Single continuous straight wooden handle from pommel (y=210) straight THROUGH socket (y=82) to top cap (y=42)!
    m_hdl = make_mask(w, h)
    add_capsule(m_hdl, (cx, 44.0), (cx, 208.0), 8.5, 8.5)
    add_ellipse(m_hdl, cx, 210.0, 12.0, 10.5)   # Pommel
    draw_outlined_layer(c, m_hdl, WOOD, lambda d, img: (
        draw_solid_poly(img, [(cx + 2, 36), (cx + 16, 36), (cx + 16, 224), (cx + 2, 224)], WOOD_DARK),
        draw_solid_poly(img, [(cx - 16, 200), (cx + 16, 200), (cx + 16, 224), (cx - 16, 224)], IRON_DARK),
    ))

    # 2. ONE UNIFIED double-headed hammer head (left face + center socket + right face = ONE continuous silhouette!)
    m_hm = make_mask(w, h)
    # Center socket collar wrapping the handle cleanly
    add_round_rect(m_hm, cx - 22, cy_head - 28, cx + 22, cy_head + 28, 8)
    # Left thick hammer face solidly fused onto socket
    add_round_rect(m_hm, cx - 64, cy_head - 34, cx - 18, cy_head + 34, 11)
    # Right thick hammer face solidly fused onto socket
    add_round_rect(m_hm, cx + 18, cy_head - 34, cx + 64, cy_head + 34, 11)
    # Small top finial cap where handle exits socket
    add_round_rect(m_hm, cx - 14, cy_head - 38, cx + 14, cy_head - 22, 6)

    def hm_shade(d, img):
        # Single soft top highlight across head
        draw_solid_poly(img, [(cx - 70, cy_head - 38), (cx + 70, cy_head - 38), (cx + 70, cy_head - 18), (cx - 70, cy_head - 18)], IRON_LIGHT)
        # Clean crimson bands on both striking faces
        draw_solid_poly(img, [(cx - 56, cy_head - 40), (cx - 46, cy_head - 40), (cx - 46, cy_head + 40), (cx - 56, cy_head + 40)], CRIMSON)
        draw_solid_poly(img, [(cx + 46, cy_head - 40), (cx + 56, cy_head - 40), (cx + 56, cy_head + 40), (cx + 46, cy_head + 40)], CRIMSON)
        # Center socket plate frame
        draw_solid_poly(img, round_rect_pts(cx - 20, cy_head - 26, cx + 20, cy_head + 26, 6), IRON_DARK)
        # Simple diamond crimson center boss
        draw_solid_poly(img, [(cx, cy_head - 13), (cx + 11, cy_head), (cx, cy_head + 13), (cx - 11, cy_head)], CRIMSON)

    draw_outlined_layer(c, m_hm, IRON, hm_shade)

    # 3. Round iron gauntlet fist OVERLAPPING the handle at the pivot!
    m_hand = make_mask(w, h)
    add_ellipse(m_hand, cx, hy_grip, 16.0, 15.0)
    draw_outlined_layer(c, m_hand, IRON, lambda d, img: (
        draw_solid_ellipse(img, cx + 5, hy_grip - 5, 6.0, 5.0, IRON_LIGHT),
        draw_solid_poly(img, [(cx - 18, hy_grip + 6), (cx + 18, hy_grip + 6), (cx + 18, hy_grip + 18), (cx - 18, hy_grip + 18)], IRON_DARK),
    ))

    info["Weapon_GiantAxe"] = finish_part(c, out_dir, "Weapon_GiantAxe", (cx, hy_grip), min_pad_ratio=0.14)
    return info


# ---------------------------------------------------------------------------
# Preview Composite Renderer (matches exact SiegeFrontBossArtSetup positions!)
# ---------------------------------------------------------------------------

def composite_boss(parts_info, boss_dir, placements, canvas_wh=(320, 320), ground_y=280):
    """
    placements: list of (part_name, x_wu, y_wu, rot_deg) in Unity coords (+Y up, 100 px = 1 wu).
    """
    W, H = canvas_wh
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cx = W // 2
    for (name, x_wu, y_wu, rot_deg) in placements:
        pinfo = parts_info[name]
        im = Image.open(os.path.join(boss_dir, pinfo["file"])).convert("RGBA")
        pw, ph = im.size
        piv_x = pinfo["pivot"][0] * pw
        piv_y = (1.0 - pinfo["pivot"][1]) * ph
        if rot_deg != 0.0:
            # Rotate around pivot
            pad = max(pw, ph)
            tmp = Image.new("RGBA", (pw + pad * 2, ph + pad * 2), (0, 0, 0, 0))
            tmp.paste(im, (pad, pad))
            # Unity +Z rotation is CCW on screen -> PIL rotate is CCW!
            rot = tmp.rotate(rot_deg, resample=Image.Resampling.BICUBIC, center=(pad + piv_x, pad + piv_y))
            im = rot
            piv_x += pad
            piv_y += pad
        dx = int(round(cx + x_wu * 100.0 - piv_x))
        dy = int(round(ground_y - y_wu * 100.0 - piv_y))
        out.alpha_composite(im, (dx, dy))
    return out


def render_preview(root_dir, all_info, out_path):
    bg = Image.new("RGBA", (1600, 420), (0xD2, 0xB8, 0x8C, 255))
    d = ImageDraw.Draw(bg)
    # Sky + ground band matching boss_lineup.png
    d.rectangle([0, 0, 1600, 130], fill=(0x72, 0xB2, 0x88, 255))
    d.line([0, 130, 1600, 130], fill=(0x4E, 0x7A, 0x5C, 255), width=4)

    ground_y = 350

    def draw_shadow(x, rx, ry):
        sh = Image.new("RGBA", (rx * 2 + 8, ry * 2 + 8), (0, 0, 0, 0))
        ImageDraw.Draw(sh).ellipse([4, 4, rx * 2 + 4, ry * 2 + 4], fill=(0x1A, 0x26, 0x1F, 0x48))
        bg.alpha_composite(sh, (int(x - rx - 4), int(ground_y - ry - 4)))

    # Baseline Layer Lab enemies FLIPPED LEFT (matching in-game marching direction!)
    ll = os.path.join(root_dir, "Assets", "Layer Lab", "2D Characters-CasualMonsters", "PNG", "All")
    refs = [
        ("green_slime/slime.png", 95),
        ("goblin_green/goblin.png", 195),
        ("skull/skull.png", 300),
    ]
    for rel, x in refs:
        im = Image.open(os.path.join(ll, rel)).convert("RGBA").transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        draw_shadow(x, 34, 12)
        bg.alpha_composite(im, (x - im.width // 2, ground_y - im.height + 4))

    bosses_dir = os.path.join(root_dir, "Assets", "_Assets", "Sprites", "Bosses")

    # Slime Queen placements
    sq_p = [
        ("Cape_Back", 0.04, 1.02, 0),
        ("Body_Main", 0.00, 0.00, 0),
        ("Face", -0.14, 0.60, 0),
        ("Crown", -0.02, 1.02, 6),
        ("Scepter_Hand", -0.74, 0.44, 10),
    ]
    sq_im = composite_boss(all_info["SlimeQueen"], os.path.join(bosses_dir, "SlimeQueen"), sq_p, (360, 320), 280)
    draw_shadow(560, 74, 24)
    bg.alpha_composite(sq_im, (560 - 180, ground_y - 280))

    # Goblin King placements
    gk_p = [
        ("Cape_Back", 0.06, 1.12, 0),
        ("Foot_Back", 0.25, 0.22, 0),
        ("Foot_Front", -0.25, 0.22, 0),
        ("Pauldron_Back", 0.48, 0.78, 0),
        ("Weapon_WarHorn", 0.74, 0.70, -12),
        ("Body_Torso", 0.00, 0.14, 0),
        ("Pauldron_Front", -0.48, 0.78, 0),
        ("Head_Crown", -0.02, 0.90, 0),
        ("Weapon_Cleaver", -0.60, 0.56, 16),
    ]
    gk_im = composite_boss(all_info["GoblinKing"], os.path.join(bosses_dir, "GoblinKing"), gk_p, (360, 340), 300)
    draw_shadow(840, 72, 22)
    bg.alpha_composite(gk_im, (840 - 180, ground_y - 300))

    # Necromancer placements (vr.localPosition.y = 0.22, cloak bottom hangs down to local -0.18 -> world 0.04!)
    off_x, off_y = all_info["Necromancer"]["Staff_Orb_LocalOffset"]
    nc_p = [
        ("Hood_Back", 0.08, 1.18, 0),
        ("Cloak_Body", 0.00, -0.04, 0),
        ("Mantle_Shoulders", -0.02, 1.10, 0),
        ("Skull_Head", -0.04, 1.20, 0),
        ("Hood_Front", -0.04, 1.14, 0),
        ("Staff_Hand", -0.56, 0.72, 0),
        ("Staff_Orb", -0.56 + off_x, 0.72 + off_y, 0),
    ]
    nc_im = composite_boss(all_info["Necromancer"], os.path.join(bosses_dir, "Necromancer"), nc_p, (360, 360), 310)
    draw_shadow(1120, 66, 20)
    bg.alpha_composite(nc_im, (1120 - 180, ground_y - 310))

    # Bone Titan placements
    bt_p = [
        ("Foot_Back", 0.30, 0.26, 0),
        ("Foot_Front", -0.30, 0.26, 0),
        ("Pauldron_Back", 0.62, 1.16, 0),
        ("Hand_Back", 0.64, 0.76, 0),
        ("Torso_Ribs", 0.00, 0.22, 0),
        ("Pauldron_Front", -0.62, 1.16, 0),
        ("Head_Helm", -0.02, 1.32, 0),
        ("Weapon_GiantAxe", -0.84, 0.74, 20),
    ]
    bt_im = composite_boss(all_info["BoneTitan"], os.path.join(bosses_dir, "BoneTitan"), bt_p, (420, 400), 340)
    draw_shadow(1410, 88, 28)
    bg.alpha_composite(bt_im, (1410 - 210, ground_y - 340))

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    bg.save(out_path, "PNG")
    print(f"Saved preview: {out_path}")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", default=".")
    parser.add_argument("--preview", default="")
    args = parser.parse_args()

    bosses_dir = os.path.join(args.root, "Assets", "_Assets", "Sprites", "Bosses")
    all_info = {
        "SlimeQueen": build_slime_queen(os.path.join(bosses_dir, "SlimeQueen")),
        "GoblinKing": build_goblin_king(os.path.join(bosses_dir, "GoblinKing")),
        "Necromancer": build_necromancer(os.path.join(bosses_dir, "Necromancer")),
        "BoneTitan": build_bone_titan(os.path.join(bosses_dir, "BoneTitan")),
    }

    manifest_path = os.path.join(bosses_dir, "boss_pivots.json")
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(all_info, f, indent=2)

    for b, parts in all_info.items():
        print(f"=== {b} ===")
        for k, v in parts.items():
            if isinstance(v, dict):
                print(f"  {k:20s} size={v['size']} pivot={v['pivot']} min_pad={min(v['margins']):.3f}")
            else:
                print(f"  {k:20s} {v}")

    if args.preview:
        render_preview(args.root, all_info, args.preview)


if __name__ == "__main__":
    main()
