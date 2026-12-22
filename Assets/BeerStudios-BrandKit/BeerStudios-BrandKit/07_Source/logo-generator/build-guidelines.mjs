import fs from 'node:fs';
import * as L from './lib.mjs';
const { BRAND } = L;
const out = process.argv[2];
const FD = 'file:///home/claude/build/node_modules/@fontsource/space-grotesk/files/';
const svgInline = (k, c, pad = 0, extra = '') => L.lockupSVG(k, c, { pad }).replace('<svg ', `<svg ${extra} `);
const hex2rgb = (h) => [1, 3, 5].map((i) => parseInt(h.slice(i, i + 2), 16));
const cmyk = (h) => { const [r, g, b] = hex2rgb(h).map((v) => v / 255); const k = 1 - Math.max(r, g, b); return [(1 - r - k) / (1 - k), (1 - g - k) / (1 - k), (1 - b - k) / (1 - k), k].map((v) => Math.round(v * 100)); };
const hz = L.lockupMarkup('horizontal', 'fullcolor-on-dark');

const page = (cls, title, body) => `<section class="pg ${cls}"><div class="hd"><span>Beer Studios — Brand Guidelines</span><span>${title}</span></div>${body}</section>`;
const swatch = (n, h, use, light) => `<div class="sw"><div class="chip" style="background:${h};${light ? 'border:1px solid #ccc' : ''}"></div><b>${n}</b><code>${h}</code><small>RGB ${hex2rgb(h).join(' ')}<br>CMYK≈ ${cmyk(h).join(' ')}</small><small>${use}</small></div>`;

// clear-space diagram
const cs = (() => {
  const { inner, bounds: b } = hz, P = L.CLEAR_SPACE;
  return `<svg viewBox="${b.x - P - 6} ${b.y - P - 6} ${b.w + 2 * P + 12} ${b.h + 2 * P + 12}" width="640">
  <rect x="${b.x - P}" y="${b.y - P}" width="${b.w + 2 * P}" height="${b.h + 2 * P}" fill="none" stroke="${BRAND.tealVibrant}" stroke-dasharray="6 5"/>
  <rect x="${b.x}" y="${b.y}" width="${b.w}" height="${b.h}" fill="none" stroke="#888" stroke-width=".6"/>
  <g>${inner}</g>
  <g fill="${BRAND.tealVibrant}" font-family="Space Grotesk" font-size="14" font-weight="700" text-anchor="middle">
   <text x="${b.x + b.w / 2}" y="${b.y - P / 2 + 5}">X</text><text x="${b.x + b.w / 2}" y="${b.y + b.h + P / 2 + 5}">X</text>
   <text x="${b.x - P / 2}" y="${b.y + b.h / 2 + 5}">X</text><text x="${b.x + b.w + P / 2}" y="${b.y + b.h / 2 + 5}">X</text></g></svg>`;
})();

// construction grid on mark
const grid = (() => {
  const m = L.lockupMarkup('mark', 'fullcolor-on-dark');
  const lines = [];
  for (let c = 0; c <= 3; c++) { const a = L.isoPt(c, -0.5), b = L.isoPt(c, 5.5); lines.push(`<line x1="${a.x}" y1="${a.y}" x2="${b.x}" y2="${b.y}"/>`); }
  for (let r = 0; r <= 5; r++) { const a = L.isoPt(-0.6, r), b = L.isoPt(3.6, r); lines.push(`<line x1="${a.x}" y1="${a.y}" x2="${b.x}" y2="${b.y}"/>`); }
  for (let k = 1; k <= 6; k++) { const a = L.isoPt(-0.6, k + 0.6), b = L.isoPt(3.6, k - 3.6); lines.push(`<line x1="${a.x}" y1="${a.y}" x2="${b.x}" y2="${b.y}"/>`); }
  return `<svg viewBox="20 -10 160 230" height="430"><g stroke="${BRAND.cream}" stroke-width=".6" opacity=".35">${lines.join('')}</g>${m.inner}</svg>`;
})();

const misuse = [
  ['Don’t stretch or squash', 'transform:scaleX(1.5)'],
  ['Don’t rotate', 'transform:rotate(-12deg)'],
  ['Don’t add effects', 'filter:drop-shadow(4px 6px 3px #000) saturate(1.8)'],
  ['Don’t recolour', 'filter:hue-rotate(110deg)'],
  ['Don’t use low contrast', 'opacity:.28'],
  ['Don’t outline', 'filter:grayscale(1) contrast(3) invert(1)'],
].map(([t, st]) => `<div class="mu"><div class="mubox"><div style="${st}">${svgInline('horizontal', 'fullcolor-on-dark', 0, 'width="210"')}</div><i>✕</i></div><small>${t}</small></div>`).join('');

const html = `<!doctype html><html><head><meta charset="utf-8"><style>
@font-face{font-family:'Space Grotesk';font-weight:700;src:url('${FD}space-grotesk-latin-700-normal.woff2')}
@font-face{font-family:'Space Grotesk';font-weight:500;src:url('${FD}space-grotesk-latin-500-normal.woff2')}
@font-face{font-family:'Space Grotesk';font-weight:400;src:url('${FD}space-grotesk-latin-400-normal.woff2')}
@page{size:1280px 720px;margin:0}*{box-sizing:border-box}body{margin:0;font-family:'Space Grotesk';-webkit-print-color-adjust:exact;print-color-adjust:exact}
.pg{width:1280px;height:720px;padding:64px 72px;position:relative;page-break-after:always;overflow:hidden}
.dark{background:${BRAND.charcoal};color:${BRAND.cream}}.light{background:${BRAND.cream};color:${BRAND.charcoal}}
.hd{position:absolute;top:26px;left:72px;right:72px;display:flex;justify-content:space-between;font-size:12px;letter-spacing:.08em;text-transform:uppercase;opacity:.5}
h1{font-size:44px;margin:30px 0 8px;letter-spacing:-.02em}h2{font-size:34px;margin:30px 0 6px;letter-spacing:-.01em}p{font-size:16px;line-height:1.55;max-width:760px;opacity:.85;margin:6px 0}
.row{display:flex;gap:28px;align-items:center;flex-wrap:wrap}.grid{display:grid;gap:22px}
.card{border-radius:14px;padding:26px;display:flex;align-items:center;justify-content:center;min-height:200px}
.cd{background:${BRAND.charcoal};border:1px solid #2d2b27}.cl{background:${BRAND.cream};border:1px solid #d9d3c4}
.sw{display:flex;flex-direction:column;gap:5px;width:200px}.chip{height:120px;border-radius:12px}.sw small{opacity:.7;font-size:12px;line-height:1.4}code{font-size:13px;color:${BRAND.tealVibrant}}
.light code{color:${BRAND.tealDeep}}
table{border-collapse:collapse;font-size:14px;width:100%}td,th{border-bottom:1px solid rgba(128,128,128,.3);padding:9px 10px;text-align:left}th{opacity:.6;font-weight:500}
.mu{display:flex;flex-direction:column;gap:6px;align-items:center}.mubox{position:relative;width:250px;height:130px;background:${BRAND.charcoal};border-radius:10px;display:flex;align-items:center;justify-content:center;overflow:hidden}
.mubox i{position:absolute;top:6px;right:10px;color:#ef4444;font-style:normal;font-weight:700}.mu small{font-size:13px}
.big{font-size:120px;font-weight:700;letter-spacing:-.03em;line-height:1}
</style></head><body>
<section class="pg dark" style="display:flex;align-items:center;justify-content:center;flex-direction:column;gap:18px">
  ${svgInline('horizontal', 'fullcolor-on-dark', 0, 'width="560"')}
  <div style="opacity:.55;letter-spacing:.22em;font-size:14px;text-transform:uppercase;margin-top:28px">Brand Guidelines · v1.0 · December 2026</div></section>

${page('light', '01 · Logo family', `<h1>One mark, four lockups</h1><p>The Penrose‑style isometric “B” is built on a 30°/60° grid. Use the lockup that fits the space; the mark alone only where the studio name is already present.</p>
<div class="grid" style="grid-template-columns:2fr 1fr 1.2fr;margin-top:20px">
<div class="card cl" style="grid-row:span 2">${svgInline('horizontal', 'fullcolor-on-light', 0, 'width="420"')}</div>
<div class="card cd">${svgInline('mark', 'fullcolor-on-dark', 0, 'height="150"')}</div>
<div class="card cl">${svgInline('wordmark', 'fullcolor-on-light', 0, 'width="200"')}</div>
<div class="card cd" style="grid-column:2/4">${svgInline('stacked', 'fullcolor-on-dark', 0, 'height="150"')}</div></div>
<p style="margin-top:14px"><b>Horizontal</b> — primary (web headers, profiles). <b>Stacked</b> — splash, posters, merch. <b>Mark</b> — app icon, favicon, avatar. <b>Wordmark</b> — tight horizontal spaces.</p>`)}

${page('dark', '02 · Clear space & minimum size', `<h1>Give it room</h1><p>Keep clear space <b>X</b> on all sides, where X = half the cap‑height of the “B” in the wordmark. SVG/PNG/PDF files in 01_Logos already include this margin; files in <code>SVG/tight</code> do not.</p>
<div class="row" style="margin-top:20px;align-items:flex-start;gap:60px"><div>${cs}</div>
<table style="width:380px"><tr><th>Lockup</th><th>Min. width</th><th>Print</th></tr>
<tr><td>Horizontal</td><td>120 px</td><td>32 mm</td></tr><tr><td>Stacked</td><td>72 px</td><td>20 mm</td></tr>
<tr><td>Wordmark</td><td>96 px</td><td>25 mm</td></tr><tr><td>Mark</td><td>16 px</td><td>5 mm</td></tr></table></div>`)}

${page('light', '03 · Colourways', `<h1>Approved colourways</h1><p>Full colour is preferred. Use a one‑colour version when colour reproduction is limited (single‑ink print, embossing, engraving, watermarks). The 1‑colour mark carries its own cuts so the over/under fold stays readable without tone.</p>
<div class="grid" style="grid-template-columns:repeat(3,1fr);margin-top:18px">
<div class="card cd">${svgInline('horizontal', 'fullcolor-on-dark', 0, 'width="270"')}</div><div class="card cl">${svgInline('horizontal', 'fullcolor-on-light', 0, 'width="270"')}</div>
<div class="card" style="background:${BRAND.tealDeep}">${svgInline('horizontal', 'mono-cream', 0, 'width="270"')}</div>
<div class="card cd">${svgInline('horizontal', 'mono-cream', 0, 'width="270"')}</div><div class="card cl">${svgInline('horizontal', 'mono-charcoal', 0, 'width="270"')}</div>
<div class="card" style="background:#fff;border:1px solid #ddd">${svgInline('horizontal', 'mono-black', 0, 'width="270"')}</div></div>
<p style="margin-top:12px">Full colour → on Warm Charcoal or Warm Cream only. Mono cream/charcoal → brand surfaces. Mono white/black → neutral, partner or print contexts.</p>`)}

${page('dark', '04 · Colour', `<h1>Palette</h1><p>Teal carries the mark; warm neutrals (never pure black or white) carry everything else. CMYK values are straight conversions — proof before print and match to Pantone with your printer.</p>
<div class="row" style="margin-top:26px;gap:18px;flex-wrap:nowrap">${swatch('Vibrant Teal', BRAND.tealVibrant, 'Primary · spine facet · accents')}${swatch('Mid Teal', BRAND.tealMid, 'Roof facets')}${swatch('Deep Teal', BRAND.tealDeep, 'Depth / folded facets')}${swatch('Warm Charcoal', BRAND.charcoal, 'Dark surfaces · text on light', true)}${swatch('Warm Cream', BRAND.cream, 'Light surfaces · text on dark', true)}</div>
<p style="margin-top:24px">Contrast (WCAG): Vibrant Teal on Warm Charcoal 7.3:1 (AAA) · Cream on Charcoal 15.9:1 · Vibrant Teal on Cream only 2.2:1 — for text on cream use Deep Teal (4.8:1, AA) or Charcoal.</p>`)}

${page('light', '05 · Typography', `<h1>Space Grotesk</h1><div class="big" style="margin-top:10px">Aa Bb Ee Rr</div>
<table style="margin-top:20px"><tr><th>Role</th><th>Weight</th><th>Use</th></tr><tr><td>Wordmark “Beer”</td><td>Bold 700</td><td>Outlined in logo files — never retype it</td></tr>
<tr><td>“STUDIOS”</td><td>Medium 500, caps, wide tracking</td><td>Tracked to span exactly the width of “Beer”</td></tr>
<tr><td>Headlines · UI</td><td>Bold / Medium</td><td>Space Grotesk</td></tr><tr><td>Body</td><td>Regular 400</td><td>Space Grotesk</td></tr></table>
<p style="margin-top:16px">Space Grotesk is open source (SIL OFL 1.1) — free for commercial use. Webfont files and the licence are in 07_Source/fonts. The top‑right terminal of the “r” is cut at 30° to echo the mark’s grid — included in all logo files.</p>`)}

${page('dark', '06 · Construction', `<div class="row" style="gap:70px;align-items:center"><div>${grid}</div><div><h1 style="margin-top:0">Built on 30° / 60°</h1>
<p>Every edge of the mark lies on an isometric grid (step 38 units; Δx = 32.909, Δy = 19). Five flat facets — spine, two roofs, two folded bars — interlock with two triangular counters. Outer corners are softened with an 8.5‑unit radius; interior seams stay razor‑straight.</p>
<p>The same grid drives the animation: each facet travels along a 30°/60° axis (~230–270 px) before locking.</p></div></div>`)}

${page('light', '07 · Misuse', `<h1>Please don’t</h1><div class="grid" style="grid-template-columns:repeat(3,1fr);margin-top:20px;justify-items:center">${misuse}</div>
<p style="margin-top:16px">Also: don’t rebuild the logo from live text, change the colours of individual facets, rearrange the lockups, or place full‑colour logos on busy images or on backgrounds other than charcoal/cream.</p>`)}

${page('dark', '08 · Motion & sound', `<h1>Splash animation · 3.40 s</h1><table><tr><th>Time</th><th>Phase</th><th>Motion</th></tr>
<tr><td>0.000 – 0.200</td><td>Breath</td><td>Empty charcoal</td></tr>
<tr><td>0.200 – 1.2375</td><td>Perspective snap</td><td>5 facets fade in and travel along 30°/60° axes into the 3‑tone “B”; ease‑out quartic, zero bounce</td></tr>
<tr><td>1.2375 – 1.6875</td><td>Centre micro‑hold</td><td>Mark locked, centred</td></tr>
<tr><td>1.6875 – 2.3375</td><td>Slide &amp; curtain wipe</td><td>Mark slides left; wordmark emerges only from behind the B’s right edge (the curtain rides on the mark, so nothing ever appears left of the B); ease‑in‑out cubic</td></tr>
<tr><td>2.3375 – 2.900</td><td>Hero hold</td><td>Resolved horizontal lockup — identical to the logo file (a 2.6 s “intro‑hold” cut is supplied)</td></tr>
<tr><td>2.900 – 3.400</td><td>Exit fade</td><td>Linear fade to charcoal</td></tr></table>
<p style="margin-top:14px">Sound: soft low‑passed air swell (0.2 → 1.24 s) that cuts into a single weighty “thock” (sub sine 110→52 Hz + 25 ms click + 350 ms tail) exactly at the lock. No melody. Use sound only where the user initiated playback.</p>`)}

${page('light', '09 · File guide', `<h1>Which file do I use?</h1><table>
<tr><th>Need</th><th>Use</th></tr>
<tr><td>Website header / docs</td><td>03_Web_Optimized → .min.svg</td></tr>
<tr><td>Favicon, PWA, app icons</td><td>02_Icons_Favicons</td></tr>
<tr><td>Print, signage, merch</td><td>01_Logos/PDF or EPS (vector, outlined)</td></tr>
<tr><td>Word / Google Docs / email</td><td>01_Logos/PNG (transparent, 1024–2048w) · email‑signature PNGs</td></tr>
<tr><td>Slides</td><td>05_Presentation</td></tr>
<tr><td>Social profiles &amp; banners</td><td>04_Social_Media</td></tr>
<tr><td>Video intro / bumper</td><td>06_Animation → mp4 · webm · transparent</td></tr>
<tr><td>Edit anything</td><td>01_Logos/SVG (Figma, Illustrator, Inkscape, Affinity) · 07_Source</td></tr></table>
<p style="margin-top:14px">Naming: <code>beer-studios_[lockup]_[colourway]_[size].ext</code></p>`)}
</body></html>`;
fs.writeFileSync(out, html);
