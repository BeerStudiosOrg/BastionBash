// Beer Studios — logo geometry library.
// Ported 1:1 from "Beer Studios Brand Identity & Logo Asset Studio.html"
// but emits OUTLINED, flat, mask-free SVG paths (no live font, no <mask>/<clipPath>).
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import opentype from 'opentype.js';
import paperPkg from 'paper-jsdom';

const paper = paperPkg;
paper.setup(new paper.Size(2000, 2000));

const here = path.dirname(fileURLToPath(import.meta.url));
const fontDir = path.join(here, 'node_modules/@fontsource/space-grotesk/files');
const loadFont = (f) => {
  const b = fs.readFileSync(path.join(fontDir, f));
  return opentype.parse(b.buffer.slice(b.byteOffset, b.byteOffset + b.byteLength));
};
export const FONT_BOLD = loadFont('space-grotesk-latin-700-normal.woff');
export const FONT_MED = loadFont('space-grotesk-latin-500-normal.woff');

export const BRAND = {
  tealVibrant: '#14B8A6',
  tealMid: '#119E8F',
  tealDeep: '#0F766E',
  charcoal: '#161513',
  cream: '#F3EFE6',
};

// ---------- isometric construction (identical constants to the studio file) ----------
const ISO_STEP = 38;
export const ISO_DX = ISO_STEP * Math.cos(Math.PI / 6);
const ISO_DY = ISO_STEP * 0.5;
const ISO_OX = 50.6;
const ISO_OY = -4;
const r2 = (n) => Number(n.toFixed(2));
export const isoPt = (c, r) => ({
  x: r2(ISO_OX + c * ISO_DX),
  y: r2(ISO_OY + r * ISO_STEP + c * ISO_DY),
});

function roundedIsoPath(coords, cornerRadius = 7) {
  const pts = coords.map(([c, r]) => isoPt(c, r));
  const n = pts.length;
  let d = '';
  for (let i = 0; i < n; i++) {
    const prev = pts[(i - 1 + n) % n], curr = pts[i], next = pts[(i + 1) % n];
    const v1x = prev.x - curr.x, v1y = prev.y - curr.y, len1 = Math.hypot(v1x, v1y) || 1;
    const v2x = next.x - curr.x, v2y = next.y - curr.y, len2 = Math.hypot(v2x, v2y) || 1;
    const r = Math.min(cornerRadius, len1 * 0.35, len2 * 0.35);
    const sx = curr.x + (v1x / len1) * r, sy = curr.y + (v1y / len1) * r;
    const ex = curr.x + (v2x / len2) * r, ey = curr.y + (v2y / len2) * r;
    d += (i === 0 ? 'M' : 'L') + ` ${sx.toFixed(2)} ${sy.toFixed(2)} `;
    d += `Q ${curr.x.toFixed(2)} ${curr.y.toFixed(2)} ${ex.toFixed(2)} ${ey.toFixed(2)} `;
  }
  return d + 'Z';
}
const polyPath = (coords) =>
  'M ' + coords.map(([c, r]) => { const p = isoPt(c, r); return `${p.x} ${p.y}`; }).join(' L ') + ' Z';

const OUTER = [[0, 1], [1, 0], [3, 0], [3, 1], [2, 2], [3, 2], [3, 3], [1, 5], [0, 5]];
const FACES = {
  spine: [[0, 1], [1, 1], [1, 5], [0, 5]],
  topRoof: [[0, 1], [1, 0], [3, 0], [2, 1]],
  midBar: [[1, 2], [3, 0], [3, 1], [1, 3]],
  lowRoof: [[2, 2], [3, 2], [2, 3], [1, 3]],
  botBar: [[1, 4], [3, 2], [3, 3], [1, 5]],
};
const TOP_HOLE = [[1, 1], [2, 1], [1, 2]];
const BOT_HOLE = [[1, 3], [2, 3], [1, 4]];

// ---------- number formatting for output ----------
const roundPathData = (d, p = 2) =>
  d.replace(/-?\d*\.?\d+(?:e-?\d+)?/gi, (m) => String(Number(Number(m).toFixed(p))));

const toD = (item) => roundPathData(item.pathData);
export const itemD = toD;
/** bezier segments of a paper Path/CompoundPath: [{closed, pts:[{p:[x,y], i:[dx,dy], o:[dx,dy]}]}] (handles relative, like Lottie/AE) */
export function itemPaths(item) {
  const paths = item.children ? item.children : [item];
  return paths.map((pa) => ({ closed: pa.closed, pts: pa.segments.map((sg) => ({ p: [sg.point.x, sg.point.y], i: [sg.handleIn.x, sg.handleIn.y], o: [sg.handleOut.x, sg.handleOut.y] })) }));
}

/** Strip rectangle (butt caps) centred on segment a→b, width w — replaces the original's stroked mask lines. */
function stripPolygon(a, b, w) {
  const dx = b.x - a.x, dy = b.y - a.y, len = Math.hypot(dx, dy);
  const nx = (-dy / len) * (w / 2), ny = (dx / len) * (w / 2);
  return `M ${a.x + nx} ${a.y + ny} L ${b.x + nx} ${b.y + ny} L ${b.x - nx} ${b.y - ny} L ${a.x - nx} ${a.y - ny} Z`;
}

// ---------- THE MARK (local 200x220 space) ----------
// returns [{id, item(paper), role}] where role is one of vibrant|mid|deep|mono
export function buildMark(mode, gapPct = 35) {
  const outer = new paper.Path(roundedIsoPath(OUTER, 8.5));
  if (mode === 'color') {
    const mk = (id, coords, role) => {
      const poly = new paper.Path(polyPath(coords));
      const clipped = poly.intersect(outer, { insert: false });
      return { id, item: clipped, role };
    };
    return [
      mk('facet-mid-bar', FACES.midBar, 'deep'),
      mk('facet-bottom-bar', FACES.botBar, 'deep'),
      mk('facet-top-roof', FACES.topRoof, 'mid'),
      mk('facet-low-roof', FACES.lowRoof, 'mid'),
      mk('facet-spine', FACES.spine, 'vibrant'),
    ];
  }
  // 1-colour master. Built from the SAME five facets as the colour mark (so it can never drift from it);
  // the three over/under gaps are trimmed from ONE side only, so the "over" piece keeps its crisp,
  // unbroken outline and no stepped notches or hooks are left at the spine or at the waist pinch.
  const w = (gapPct / 100) * ISO_DX * 0.78;          // gap thickness (same value the old symmetric cut used)
  const clip = (coords) => new paper.Path(polyPath(coords)).intersect(outer, { insert: false });
  const quad = (a, b, c, d) => new paper.Path(`M ${a.x} ${a.y} L ${b.x} ${b.y} L ${c.x} ${c.y} L ${d.x} ${d.y} Z`);
  const spineX = isoPt(1, 0).x;
  // vertical gap: strip just right of the spine's straight edge (bars sit "behind" the spine)
  const vStrip = quad({ x: spineX, y: -50 }, { x: spineX + w, y: -50 }, { x: spineX + w, y: 300 }, { x: spineX, y: 300 });
  // diagonal gap at the waist: strip on the roof side of the seam line (2,2)→(1,3)
  const A = isoPt(2.6, 1.4), B = isoPt(0.4, 3.6);
  const len = Math.hypot(B.x - A.x, B.y - A.y);
  let nx = -(B.y - A.y) / len, ny = (B.x - A.x) / len;
  const roofC = isoPt(2, 2.5);                         // a point inside the low roof
  if ((roofC.x - A.x) * nx + (roofC.y - A.y) * ny < 0) { nx = -nx; ny = -ny; }
  const dStrip = quad(A, B, { x: B.x + nx * w, y: B.y + ny * w }, { x: A.x + nx * w, y: A.y + ny * w });
  const pieces = [
    clip(FACES.spine),
    clip(FACES.topRoof),
    clip(FACES.midBar).subtract(vStrip, { insert: false }),
    clip(FACES.lowRoof).subtract(dStrip, { insert: false }),
    clip(FACES.botBar).subtract(vStrip, { insert: false }),
  ];
  let shape = pieces[0];
  for (let i = 1; i < pieces.length; i++) shape = shape.unite(pieces[i], { insert: false });
  return [{ id: 'mark-mono', item: shape, role: 'mono' }];
}

// ---------- THE WORDMARK (baseline origin at 0,0 ; Beer @100px, STUDIOS @31px) ----------
export const WM = (() => {
  const beerAdv = FONT_BOLD.getAdvanceWidth('Beer', 100, { kerning: true });
  const studiosAdv = FONT_MED.getAdvanceWidth('STUDIOS', 31, { kerning: true });
  // r start = advance of "Bee"
  const rX = FONT_BOLD.getAdvanceWidth('Bee', 100, { kerning: true });
  const rW = FONT_BOLD.getAdvanceWidth('Beer', 100, { kerning: true }) - rX;
  return {
    beerAdv, studiosAdv, rX, rW,
    spacing: Math.max(0, (beerAdv - studiosAdv) / 6),
    rTopY: -54.5,
  };
})();

export function buildWordmark({ rCut = true } = {}) {
  const beerPath = FONT_BOLD.getPath('Beer', 0, 0, 100, { kerning: true });
  let beer = new paper.CompoundPath(beerPath.toPathData(4));
  if (rCut) {
    const tan30 = Math.tan(Math.PI / 6);
    const rightX = WM.rX + WM.rW + 14;
    const startX = WM.rX + WM.rW * 0.54;
    const topY = WM.rTopY - 10;
    const bottomY = WM.rTopY + (rightX - startX) * tan30;
    const tri = new paper.Path(`M ${startX} ${topY} L ${rightX} ${topY} L ${rightX} ${bottomY} Z`);
    beer = beer.subtract(tri, { insert: false });
  }
  // STUDIOS: per-glyph placement with kerning + computed tracking so it spans the full width of "Beer"
  const glyphPaths = [];
  let i = 0;
  FONT_MED.forEachGlyph('STUDIOS', 0, 0, 31, { kerning: true }, (glyph, x, y, fs) => {
    glyphPaths.push(glyph.getPath(1 + x + i * WM.spacing, 41, fs).toPathData(4));
    i++;
  });
  const studios = new paper.CompoundPath(glyphPaths.join(' '));
  return [
    { id: 'wordmark-beer', item: beer, role: 'text' },
    { id: 'wordmark-studios', item: studios, role: 'studios' },
  ];
}

// ---------- LOCKUPS (composition constants copied from the studio file) ----------
const mat = (tx, ty, s) => new paper.Matrix(s, 0, 0, s, tx, ty);

function placed(parts, m) {
  return parts.map((p) => {
    const it = p.item.clone({ insert: false });
    it.transform(m);
    return { ...p, item: it };
  });
}

/** returns list of parts positioned in lockup space */
export function buildLockup(kind, markMode, { rCut = true, gapPct = 35 } = {}) {
  const mark = buildMark(markMode, gapPct);
  const wm = buildWordmark({ rCut });
  if (kind === 'mark') return placed(mark, mat(0, 0, 1));
  if (kind === 'wordmark') return placed(wm, mat(40, 108, 1));
  if (kind === 'horizontal') return [...placed(mark, mat(30, 14, 0.87)), ...placed(wm, mat(226, 124, 1))];
  if (kind === 'stacked') {
    const s = 0.88;
    const wmX = (360 - WM.beerAdv * s) / 2;
    return [...placed(mark, mat(88, 20, 0.92)), ...placed(wm, mat(wmX, 306, s))];
  }
  throw new Error('unknown lockup ' + kind);
}

export function boundsOf(parts) {
  let b = null;
  for (const p of parts) b = b ? b.unite(p.item.bounds) : p.item.bounds.clone();
  return { x: b.x, y: b.y, w: b.width, h: b.height };
}

// ---------- colourways ----------
export const COLORWAYS = {
  'fullcolor-on-dark': { mark: 'color', text: BRAND.cream, studiosOpacity: 0.92, bg: BRAND.charcoal },
  'fullcolor-on-light': { mark: 'color', text: BRAND.charcoal, studiosOpacity: 0.92, bg: BRAND.cream },
  'mono-cream': { mark: 'mono', fill: BRAND.cream, bg: BRAND.charcoal },
  'mono-charcoal': { mark: 'mono', fill: BRAND.charcoal, bg: BRAND.cream },
  'mono-white': { mark: 'mono', fill: '#FFFFFF', bg: '#000000' },
  'mono-black': { mark: 'mono', fill: '#000000', bg: '#FFFFFF' },
};

const ROLE_FILL = (cw, role) => {
  if (role === 'vibrant') return BRAND.tealVibrant;
  if (role === 'mid') return BRAND.tealMid;
  if (role === 'deep') return BRAND.tealDeep;
  if (role === 'mono') return cw.fill;
  if (role === 'text') return cw.mark === 'color' ? cw.text : cw.fill;
  if (role === 'studios') return cw.mark === 'color' ? cw.text : cw.fill;
  return '#000';
};

/** inner SVG markup (no <svg> wrapper) + tight bounds, for the lockup in the given colourway */
export function lockupMarkup(kind, cwName, opts = {}) {
  const cw = COLORWAYS[cwName];
  const parts = buildLockup(kind, cw.mark, opts);
  const bounds = boundsOf(parts);
  const markParts = parts.filter((p) => p.role !== 'text' && p.role !== 'studios');
  const textParts = parts.filter((p) => p.role === 'text' || p.role === 'studios');
  const el = (p) => {
    const fill = ROLE_FILL(cw, p.role);
    const op = p.role === 'studios' && cw.studiosOpacity ? ` fill-opacity="${cw.studiosOpacity}"` : '';
    return `<path id="${p.id}" fill="${fill}"${op} d="${toD(p.item)}"/>`;
  };
  let inner = '';
  if (markParts.length) inner += `<g id="mark">${markParts.map(el).join('')}</g>`;
  if (textParts.length) inner += `<g id="wordmark">${textParts.map(el).join('')}</g>`;
  return { inner, bounds };
}

/** Standalone SVG. pad = extra clear-space in design units (0 = tight). */
export function lockupSVG(kind, cwName, { pad = 0, bg = false, title = 'Beer Studios', ...opts } = {}) {
  const { inner, bounds } = lockupMarkup(kind, cwName, opts);
  const x = r2(bounds.x - pad), y = r2(bounds.y - pad);
  const w = r2(bounds.w + pad * 2), h = r2(bounds.h + pad * 2);
  const bgRect = bg ? `<rect x="${x}" y="${y}" width="${w}" height="${h}" fill="${COLORWAYS[cwName].bg}"/>` : '';
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="${x} ${y} ${w} ${h}" width="${w}" height="${h}" role="img" aria-label="${title}">\n<title>${title}</title>\n${bgRect}${inner}\n</svg>\n`;
}

// clear-space unit X = half the cap-height of the wordmark "B" (cap height of Space Grotesk @100px ≈ 70)
export const CLEAR_SPACE = 35;
