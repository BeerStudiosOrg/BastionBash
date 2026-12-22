// Beer Studios — brand kit builder. Run: node build-kit.mjs <outDir>
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import pngToIco from 'png-to-ico';
import { optimize } from 'svgo';
import * as L from './lib.mjs';

const OUT = path.resolve(process.argv[2] || '../BeerStudios-BrandKit');
const { BRAND } = L;
const mk = (...p) => { const d = path.join(OUT, ...p); fs.mkdirSync(d, { recursive: true }); return d; };
const W = (file, data) => { fs.mkdirSync(path.dirname(file), { recursive: true }); fs.writeFileSync(file, data); };
const rsvg = (svg, out, args = []) =>
  { fs.mkdirSync(path.dirname(out), { recursive: true }); execFileSync('rsvg-convert', [...args, '-o', out], { input: svg }); };
const png = (svg, out, w, h) => rsvg(svg, out, ['-w', String(w), ...(h ? ['-h', String(h)] : [])]);

const KINDS = ['horizontal', 'stacked', 'mark', 'wordmark'];
const CWS = Object.keys(L.COLORWAYS);
const nm = (k, c) => `beer-studios_${k}_${c}`;

// ------------------------------------------------------------------ 01 LOGOS
const svgDir = mk('01_Logos', 'SVG'), tightDir = mk('01_Logos', 'SVG', 'tight');
const pdfDir = mk('01_Logos', 'PDF'), epsDir = mk('01_Logos', 'EPS');
const cache = {};
for (const k of KINDS) for (const c of CWS) {
  const padded = L.lockupSVG(k, c, { pad: L.CLEAR_SPACE });
  const tight = L.lockupSVG(k, c, { pad: 0 });
  cache[`${k}|${c}`] = { padded, tight };
  W(path.join(svgDir, nm(k, c) + '.svg'), padded);
  W(path.join(tightDir, nm(k, c) + '.svg'), tight);
  rsvg(padded, path.join(pdfDir, nm(k, c) + '.pdf'), ['-f', 'pdf']);
  rsvg(padded, path.join(epsDir, nm(k, c) + '.eps'), ['-f', 'eps']);
  for (const w of [256, 512, 1024, 2048, 4096])
    png(padded, path.join(OUT, '01_Logos', 'PNG', k, c, `${nm(k, c)}_${w}w.png`), w);
}
// on-background (opaque) versions
for (const k of KINDS) for (const c of ['fullcolor-on-dark', 'fullcolor-on-light', 'mono-cream', 'mono-charcoal']) {
  const s = L.lockupSVG(k, c, { pad: L.CLEAR_SPACE * 1.5, bg: true });
  png(s, path.join(OUT, '01_Logos', 'PNG-on-background', `${nm(k, c)}_on-bg_2048w.png`), 2048);
}

// ------------------------------------------------------------------ icon helpers
const markB = L.lockupMarkup('mark', 'fullcolor-on-dark');
const markMonoCream = L.lockupMarkup('mark', 'mono-cream');
const markMonoBlack = L.lockupMarkup('mark', 'mono-black');
const markMonoWhite = L.lockupMarkup('mark', 'mono-white');

/** square canvas, mark centred (by its true bounds) with its height = heightFrac of canvas */
function squareSVG(size, { bg = null, heightFrac = 0.62, mark = markB, radius = 0 }) {
  const b = mark.bounds, s = (size * heightFrac) / b.h;
  const tx = size / 2 - (b.x + b.w / 2) * s, ty = size / 2 - (b.y + b.h / 2) * s;
  const rect = bg ? `<rect width="${size}" height="${size}" rx="${radius}" fill="${bg}"/>` : '';
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${size} ${size}" width="${size}" height="${size}">${rect}<g transform="translate(${tx.toFixed(3)} ${ty.toFixed(3)}) scale(${s.toFixed(5)})">${mark.inner}</g></svg>`;
}
const icon = (out, px, opts) => png(squareSVG(1000, opts), out, px, px);

// ------------------------------------------------------------------ 02 ICONS
const web = mk('02_Icons_Favicons', 'web'), ios = mk('02_Icons_Favicons', 'ios'), and = mk('02_Icons_Favicons', 'android'), pwa = mk('02_Icons_Favicons', 'pwa');
// favicon.svg (transparent, tight) — mark reads on light & dark tabs
W(path.join(web, 'favicon.svg'), squareSVG(64, { heightFrac: 0.92 }));
// small sizes: transparent, near-full-bleed
for (const s of [16, 32, 48, 64]) icon(path.join(web, `favicon-${s}.png`), s, { heightFrac: 0.94 });
W(path.join(web, 'favicon.ico'), await pngToIco(['16', '32', '48'].map((s) => path.join(web, `favicon-${s}.png`))));
icon(path.join(web, 'apple-touch-icon.png'), 180, { bg: BRAND.charcoal, heightFrac: 0.62 });
// Safari pinned tab (single-colour)
W(path.join(web, 'safari-pinned-tab.svg'), squareSVG(64, { heightFrac: 0.9, mark: markMonoBlack }));

// iOS (1024, opaque, square corners — iOS rounds them itself)
icon(path.join(ios, 'AppIcon-1024.png'), 1024, { bg: BRAND.charcoal, heightFrac: 0.62 });
icon(path.join(ios, 'AppIcon-1024-dark.png'), 1024, { bg: '#0B0A09', heightFrac: 0.62 });
// tinted: light-grey mark on black (Apple's recommended greyscale source)
const markGrey = L.lockupMarkup('mark', 'mono-white');
icon(path.join(ios, 'AppIcon-1024-tinted.png'), 1024, { bg: '#000000', heightFrac: 0.62, mark: markGrey });
W(path.join(ios, 'Contents.json'), JSON.stringify({
  images: [
    { filename: 'AppIcon-1024.png', idiom: 'universal', platform: 'ios', size: '1024x1024' },
    { appearances: [{ appearance: 'luminosity', value: 'dark' }], filename: 'AppIcon-1024-dark.png', idiom: 'universal', platform: 'ios', size: '1024x1024' },
    { appearances: [{ appearance: 'luminosity', value: 'tinted' }], filename: 'AppIcon-1024-tinted.png', idiom: 'universal', platform: 'ios', size: '1024x1024' },
  ], info: { author: 'xcode', version: 1 },
}, null, 2));

// Android adaptive (108dp canvas; mark kept inside the 66dp safe zone) + Play Store + legacy
const dens = { mdpi: 1, hdpi: 1.5, xhdpi: 2, xxhdpi: 3, xxxhdpi: 4 };
for (const [d, f] of Object.entries(dens)) {
  const dir = mk('02_Icons_Favicons', 'android', `mipmap-${d}`);
  const px = Math.round(108 * f);
  icon(path.join(dir, 'ic_launcher_foreground.png'), px, { heightFrac: 0.5 });
  icon(path.join(dir, 'ic_launcher_monochrome.png'), px, { heightFrac: 0.5, mark: markMonoWhite });
  W(path.join(dir, 'ic_launcher_background.png'),
    execFileSync('rsvg-convert', ['-w', String(px), '-h', String(px)], { input: `<svg xmlns="http://www.w3.org/2000/svg" width="10" height="10"><rect width="10" height="10" fill="${BRAND.charcoal}"/></svg>` }));
  const leg = Math.round(48 * f);
  icon(path.join(dir, 'ic_launcher.png'), leg, { bg: BRAND.charcoal, heightFrac: 0.62, radius: 220 });
}
icon(path.join(and, 'play-store-icon-512.png'), 512, { bg: BRAND.charcoal, heightFrac: 0.62 });
icon(path.join(and, 'play-store-icon-512-rounded-preview.png'), 512, { bg: BRAND.charcoal, heightFrac: 0.62, radius: 120 });
W(path.join(and, 'ic_launcher_background.xml'), `<?xml version="1.0" encoding="utf-8"?>\n<resources>\n  <color name="ic_launcher_background">${BRAND.charcoal}</color>\n</resources>\n`);
W(path.join(and, 'ic_launcher.xml'), `<?xml version="1.0" encoding="utf-8"?>\n<!-- place in res/mipmap-anydpi-v26/ -->\n<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">\n  <background android:drawable="@mipmap/ic_launcher_background"/>\n  <foreground android:drawable="@mipmap/ic_launcher_foreground"/>\n  <monochrome android:drawable="@mipmap/ic_launcher_monochrome"/>\n</adaptive-icon>\n`);

// PWA
icon(path.join(pwa, 'icon-192.png'), 192, { bg: BRAND.charcoal, heightFrac: 0.62 });
icon(path.join(pwa, 'icon-512.png'), 512, { bg: BRAND.charcoal, heightFrac: 0.62 });
icon(path.join(pwa, 'icon-maskable-512.png'), 512, { bg: BRAND.charcoal, heightFrac: 0.5 });
W(path.join(pwa, 'site.webmanifest'), JSON.stringify({
  name: 'Beer Studios', short_name: 'Beer Studios', background_color: BRAND.charcoal, theme_color: BRAND.charcoal, display: 'standalone',
  icons: [
    { src: 'icon-192.png', sizes: '192x192', type: 'image/png' },
    { src: 'icon-512.png', sizes: '512x512', type: 'image/png' },
    { src: 'icon-maskable-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
  ],
}, null, 2));
// Windows / generic
icon(path.join(web, 'mstile-150.png'), 150, { bg: BRAND.charcoal, heightFrac: 0.62 });

// ------------------------------------------------------------------ 03 WEB
const webDir = mk('03_Web_Optimized');
const svgoCfg = { multipass: true, plugins: ['preset-default', 'removeDimensions'] };
for (const [k, c] of [['horizontal', 'fullcolor-on-dark'], ['horizontal', 'fullcolor-on-light'], ['mark', 'fullcolor-on-dark'], ['wordmark', 'fullcolor-on-dark'], ['wordmark', 'fullcolor-on-light'], ['stacked', 'fullcolor-on-dark']]) {
  const o = optimize(cache[`${k}|${c}`].tight, svgoCfg).data;
  W(path.join(webDir, `${nm(k, c)}.min.svg`), o);
}
// retina-ready WebP/PNG for <img> use
for (const [k, c, w] of [['horizontal', 'fullcolor-on-dark', 480], ['horizontal', 'fullcolor-on-light', 480], ['mark', 'fullcolor-on-dark', 256]]) {
  for (const m of [1, 2]) {
    const p = path.join(webDir, `${nm(k, c)}_${w}w${m === 2 ? '@2x' : ''}`);
    png(cache[`${k}|${c}`].tight, p + '.png', w * m);
    execFileSync('convert', [p + '.png', '-quality', '92', '-define', 'webp:lossless=false', '-define', 'webp:alpha-quality=100', p + '.webp']);
  }
}
// email signature
png(cache['horizontal|fullcolor-on-light'].padded, path.join(webDir, 'email-signature-light_300w@2x.png'), 600);
png(cache['horizontal|fullcolor-on-dark'].padded, path.join(webDir, 'email-signature-dark_300w@2x.png'), 600);
W(path.join(webDir, 'head-snippet.html'), `<!-- Paste inside <head>. Files live in 02_Icons_Favicons/web -->
<link rel="icon" href="/favicon.ico" sizes="48x48">
<link rel="icon" href="/favicon.svg" type="image/svg+xml">
<link rel="apple-touch-icon" href="/apple-touch-icon.png">
<link rel="manifest" href="/site.webmanifest">
<link rel="mask-icon" href="/safari-pinned-tab.svg" color="${BRAND.tealVibrant}">
<meta name="theme-color" content="${BRAND.charcoal}">
<meta property="og:image" content="https://YOUR-DOMAIN/og-image.png">
<meta name="twitter:card" content="summary_large_image">

<!-- Logo that follows the visitor's light/dark mode -->
<picture>
  <source srcset="beer-studios_horizontal_fullcolor-on-dark.min.svg" media="(prefers-color-scheme: dark)">
  <img src="beer-studios_horizontal_fullcolor-on-light.min.svg" alt="Beer Studios" height="48">
</picture>
`);

// ------------------------------------------------------------------ 04 SOCIAL
const soc = mk('04_Social_Media');
const hz = L.lockupMarkup('horizontal', 'fullcolor-on-dark');
function bannerSVG(w, h, widthFrac, { dx = 0, dy = 0, bg = BRAND.charcoal, lock = hz } = {}) {
  const b = lock.bounds, s = (w * widthFrac) / b.w;
  const tx = w / 2 + dx - (b.x + b.w / 2) * s, ty = h / 2 + dy - (b.y + b.h / 2) * s;
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${w} ${h}" width="${w}" height="${h}"><rect width="${w}" height="${h}" fill="${bg}"/><g transform="translate(${tx.toFixed(2)} ${ty.toFixed(2)}) scale(${s.toFixed(5)})">${lock.inner}</g></svg>`;
}
icon(path.join(soc, 'avatar_1024.png'), 1024, { bg: BRAND.charcoal, heightFrac: 0.5 });          // circle-safe
icon(path.join(soc, 'avatar_400.png'), 400, { bg: BRAND.charcoal, heightFrac: 0.5 });
icon(path.join(soc, 'avatar-light_1024.png'), 1024, { bg: BRAND.cream, heightFrac: 0.5, mark: L.lockupMarkup('mark', 'fullcolor-on-light') });
const banners = [
  ['x-twitter-header_1500x500', 1500, 500, 0.36], ['linkedin-banner_1584x396', 1584, 396, 0.34],
  ['facebook-cover_1640x624', 1640, 624, 0.36], ['youtube-banner_2560x1440', 2560, 1440, 0.30],
  ['open-graph-og-image_1200x630', 1200, 630, 0.52], ['github-social-preview_1280x640', 1280, 640, 0.52],
  ['twitter-card_1200x675', 1200, 675, 0.52], ['itchio-cover_630x500', 630, 500, 0.62],
  ['twitch-banner_1200x480', 1200, 480, 0.40],
];
for (const [n, w, h, f] of banners) png(bannerSVG(w, h, f), path.join(soc, `${n}.png`), w, h);
png(squareSVG(1080, { bg: BRAND.charcoal, heightFrac: 0.42 }), path.join(soc, 'instagram-post_1080x1080.png'), 1080, 1080);
const stackedDark = L.lockupMarkup('stacked', 'fullcolor-on-dark');
png(bannerSVG(1080, 1920, 0.5, { lock: stackedDark }), path.join(soc, 'instagram-story_1080x1920.png'), 1080, 1920);
// light variants of OG + avatar for light-themed contexts
png(bannerSVG(1200, 630, 0.52, { bg: BRAND.cream, lock: L.lockupMarkup('horizontal', 'fullcolor-on-light') }), path.join(soc, 'open-graph-og-image-light_1200x630.png'), 1200, 630);

// ------------------------------------------------------------------ 05 PRESENTATION
const pres = mk('05_Presentation');
const hzl = L.lockupMarkup('horizontal', 'fullcolor-on-light');
const markDark = L.lockupMarkup('mark', 'fullcolor-on-dark'), markLight = L.lockupMarkup('mark', 'fullcolor-on-light');
function slideBG(bg, big, corner) {
  const w = 1920, h = 1080;
  const sc = (lock, wFrac) => { const b = lock.bounds, s = (w * wFrac) / b.w; return { b, s }; };
  let g = '';
  if (big) { const { b, s } = sc(big, 0.34); g += `<g transform="translate(${(w / 2 - (b.x + b.w / 2) * s).toFixed(2)} ${(h / 2 - (b.y + b.h / 2) * s).toFixed(2)}) scale(${s.toFixed(5)})">${big.inner}</g>`; }
  if (corner) { const b = corner.bounds, s = 56 / b.h; g += `<g transform="translate(${(w - 96 - b.w * s - b.x * s).toFixed(2)} ${(h - 48 - 56 - b.y * s).toFixed(2)}) scale(${s.toFixed(5)})">${corner.inner}</g>`; }
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${w} ${h}" width="${w}" height="${h}"><rect width="${w}" height="${h}" fill="${bg}"/>${g}</svg>`;
}
png(slideBG(BRAND.charcoal, hz, null), path.join(pres, 'slide-title-or-closing_dark_1920x1080.png'), 1920, 1080);
png(slideBG(BRAND.cream, hzl, null), path.join(pres, 'slide-title-or-closing_light_1920x1080.png'), 1920, 1080);
png(slideBG(BRAND.charcoal, null, markDark), path.join(pres, 'slide-content_dark_1920x1080.png'), 1920, 1080);
png(slideBG(BRAND.cream, null, markLight), path.join(pres, 'slide-content_light_1920x1080.png'), 1920, 1080);
for (const [k, c] of [['horizontal', 'fullcolor-on-dark'], ['horizontal', 'fullcolor-on-light'], ['mark', 'fullcolor-on-dark']])
  png(cache[`${k}|${c}`].padded, path.join(pres, `logo_${k}_${c}_transparent_1600w.png`), 1600);

// ------------------------------------------------------------------ 08 palette files
const pal = mk('08_Brand_Guidelines', 'colors');
const colors = [
  ['Vibrant Teal', BRAND.tealVibrant, 'Primary — spine/front facets, accents'],
  ['Mid Teal', BRAND.tealMid, 'Roof facets (3-tone mark)'],
  ['Deep Teal', BRAND.tealDeep, 'Folded depth facets'],
  ['Warm Charcoal', BRAND.charcoal, 'Primary dark background / text on light'],
  ['Warm Cream', BRAND.cream, 'Primary light background / text on dark'],
];
const hex2rgb = (h) => [1, 3, 5].map((i) => parseInt(h.slice(i, i + 2), 16));
const cmyk = (h) => { const [r, g, b] = hex2rgb(h).map((v) => v / 255); const k = 1 - Math.max(r, g, b); if (k === 1) return [0, 0, 0, 100]; return [(1 - r - k) / (1 - k), (1 - g - k) / (1 - k), (1 - b - k) / (1 - k), k].map((v) => Math.round(v * 100)); };
W(path.join(pal, 'palette.json'), JSON.stringify(colors.map(([name, hex, use]) => ({ name, hex, rgb: hex2rgb(hex), cmyk_approx: cmyk(hex), use })), null, 2));
W(path.join(pal, 'palette.css'), `:root {\n${colors.map(([n, h]) => `  --bs-${n.toLowerCase().replace(/ /g, '-')}: ${h};`).join('\n')}\n}\n`);
W(path.join(pal, 'tailwind-colors.js'), `// tailwind.config.js → theme.extend.colors\nmodule.exports = {\n${colors.map(([n, h]) => `  '${n.toLowerCase().replace(/ /g, '-')}': '${h}',`).join('\n')}\n};\n`);
// Adobe Swatch Exchange (.ase) — opens in Illustrator / Photoshop / InDesign / Affinity
function ase() {
  const bufs = [Buffer.from('ASEF'), Buffer.from([0, 1, 0, 0])];
  const cnt = Buffer.alloc(4); cnt.writeUInt32BE(colors.length); bufs.push(cnt);
  for (const [name, hex] of colors) {
    const nameBuf = Buffer.from(name + '\0', 'utf16le').swap16();
    const rgb = hex2rgb(hex).map((v) => v / 255);
    const body = Buffer.alloc(2 + nameBuf.length + 4 + 12 + 2);
    let o = 0; body.writeUInt16BE(name.length + 1, o); o += 2; nameBuf.copy(body, o); o += nameBuf.length;
    body.write('RGB ', o, 'ascii'); o += 4; rgb.forEach((v) => { body.writeFloatBE(v, o); o += 4; }); body.writeUInt16BE(0, o);
    const head = Buffer.alloc(6); head.writeUInt16BE(0x0001, 0); head.writeUInt32BE(body.length, 2);
    bufs.push(head, body);
  }
  return Buffer.concat(bufs);
}
W(path.join(pal, 'beer-studios.ase'), ase());

console.log('kit logos/icons/social built →', OUT);
