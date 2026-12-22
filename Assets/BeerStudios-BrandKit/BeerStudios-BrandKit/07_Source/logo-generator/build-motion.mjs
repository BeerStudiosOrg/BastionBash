// Builds the editable motion sources: Lottie JSON (+ transparent variant) and an After Effects build script (.jsx)
import fs from 'node:fs';
import path from 'node:path';
import * as L from './lib.mjs';
import { T, LAYOUT as LY, MARK_SCALE } from './build-splash.mjs';

const OUT = path.resolve(process.argv[2]);
fs.mkdirSync(OUT, { recursive: true });
const FPS = 60, OPF = 204, W = 1280, H = 720;
const f = (sec) => +(sec * FPS).toFixed(4);
const hex = (h) => [1, 3, 5].map((i) => parseInt(h.slice(i, i + 2), 16) / 255);

// --- shared scene description ---
const ORDER_TOP_FIRST = ['facet-spine', 'facet-low-roof', 'facet-top-roof', 'facet-mid-bar', 'facet-bottom-bar'];
const iso = (dc, dr) => ({ dx: dc * L.ISO_DX, dy: dr * 38 + dc * 19 });
const OFFS = { 'facet-bottom-bar': iso(-6.6, 6.6), 'facet-mid-bar': iso(7.2, 0), 'facet-top-roof': iso(6.4, -6.4), 'facet-low-roof': iso(-6.2, 0), 'facet-spine': iso(0, 6.8) };
const FILL = { deep: L.BRAND.tealDeep, mid: L.BRAND.tealMid, vibrant: L.BRAND.tealVibrant };
const mark = L.buildMark('color');
const wm = L.buildWordmark({ rCut: true });
const curtainStart = LY.markSolo + LY.markRightHalf - 1, curtainEnd = LY.markFinalX + LY.markRightHalf - 1;
const EASE = { outQuart: [0.25, 1, 0.5, 1], inOutCubic: [0.65, 0, 0.35, 1] };
const snapA = T.snapStart, snapB = T.snapEnd, slA = T.slideStart, slB = T.slideEnd;
// opacity break-points (seconds, percent) — identical to renderFrame()
const facetOpacity = [[0, 0], [snapA, 0], [snapA + 0.28 * T.snapDur, 100], [T.heroEnd, 100], [T.exitEnd, 0]];
const wmOpacity = [[0, 0], [slA, 0], [slA + 0.16, 100], [T.heroEnd, 100], [T.exitEnd, 0]];

// ================= LOTTIE =================
const shapeK = (p) => ({ a: 0, k: { c: p.closed, v: p.pts.map((q) => q.p), i: p.pts.map((q) => q.i), o: p.pts.map((q) => q.o) } });
const group = (nm, item, color, opacity = 100) => ({
  ty: 'gr', nm, it: [
    ...L.itemPaths(item).map((p) => ({ ty: 'sh', nm: 'path', ks: shapeK(p) })),
    { ty: 'fl', nm: 'fill', c: { a: 0, k: [...hex(color), 1] }, o: { a: 0, k: 100 }, r: 1 },
    { ty: 'tr', p: { a: 0, k: [0, 0] }, a: { a: 0, k: [0, 0] }, s: { a: 0, k: [100, 100] }, r: { a: 0, k: 0 }, o: { a: 0, k: opacity }, sk: { a: 0, k: 0 }, sa: { a: 0, k: 0 } },
  ],
});
const static_ = (v) => ({ a: 0, k: v });
// position keys with bezier easing (scalar x/y = same curve for both dims)
const posKeys = (t0, t1, v0, v1, e) => ({ a: 1, k: [
  { t: f(t0), s: v0, o: { x: e[0], y: e[1] }, i: { x: e[2], y: e[3] } },
  { t: f(t1), s: v1 }] });
const opKeys = (pts) => ({ a: 1, k: pts.map(([t, v], idx) => idx === pts.length - 1 ? { t: f(t), s: [v] } : { t: f(t), s: [v], o: { x: [0], y: [0] }, i: { x: [1], y: [1] } }) });

function lottie(withBg) {
  const layers = []; let ind = 1;
  const markNullInd = 100;
  for (const id of ORDER_TOP_FIRST) {
    const p = mark.find((m) => m.id === id), o = OFFS[id];
    layers.push({ ddd: 0, ind: ind++, ty: 4, nm: id, parent: markNullInd, sr: 1, ao: 0, ip: 0, op: OPF, st: 0, bm: 0,
      ks: { o: opKeys(facetOpacity), r: static_(0), a: static_([0, 0]), s: static_([100, 100]), p: posKeys(snapA, snapB, [o.dx, o.dy], [0, 0], EASE.outQuart) },
      shapes: [group(id, p.item, FILL[p.role])] });
  }
  // wordmark (revealed through a moving curtain matte)
  const wmInd = ind++;
  const matteInd = ind++;
  layers.push({ ddd: 0, ind: matteInd, ty: 4, nm: 'curtain-matte (rides on the B’s right edge)', td: 1, sr: 1, ao: 0, ip: 0, op: OPF, st: 0, bm: 0,
    ks: { o: static_(100), r: static_(0), a: static_([0, 0]), s: static_([100, 100]), p: posKeys(slA, slB, [curtainStart, 0], [curtainEnd, 0], EASE.inOutCubic) },
    shapes: [{ ty: 'gr', nm: 'rect', it: [{ ty: 'rc', d: 1, s: static_([900, 720]), p: static_([450, 360]), r: static_(0), nm: 'rect' }, { ty: 'fl', c: static_([1, 1, 1, 1]), o: static_(100), r: 1, nm: 'fill' }, { ty: 'tr', p: static_([0, 0]), a: static_([0, 0]), s: static_([100, 100]), r: static_(0), o: static_(100), sk: static_(0), sa: static_(0) }] }] });
  layers.push({ ddd: 0, ind: wmInd, ty: 4, nm: 'wordmark', tt: 1, sr: 1, ao: 0, ip: 0, op: OPF, st: 0, bm: 0,
    ks: { o: opKeys(wmOpacity), r: static_(0), a: static_([0, 0]), s: static_([LY.S * 100, LY.S * 100]),
      p: posKeys(slA, slB, [LY.wmX + LY.wmStartOffset, LY.wmY], [LY.wmX, LY.wmY], EASE.inOutCubic) },
    shapes: [group('STUDIOS', wm[1].item, L.BRAND.cream, 92), group('Beer', wm[0].item, L.BRAND.cream)] });
  // mark mover (null)
  layers.push({ ddd: 0, ind: markNullInd, ty: 3, nm: 'mark-mover', sr: 1, ao: 0, ip: 0, op: OPF, st: 0, bm: 0,
    ks: { o: static_(100), r: static_(0), a: static_([100, 110]), s: static_([MARK_SCALE * 100, MARK_SCALE * 100]),
      p: posKeys(slA, slB, [LY.markSolo, LY.CY], [LY.markFinalX, LY.markFinalY], EASE.inOutCubic) } });
  if (withBg) layers.push({ ddd: 0, ind: ind++, ty: 1, nm: 'background', sr: 1, ao: 0, ip: 0, op: OPF, st: 0, bm: 0, sw: W, sh: H, sc: L.BRAND.charcoal,
    ks: { o: static_(100), r: static_(0), a: static_([0, 0]), s: static_([100, 100]), p: static_([0, 0]) } });
  return { v: '5.9.0', fr: FPS, ip: 0, op: OPF, w: W, h: H, nm: 'Beer Studios — Splash 3.40s', ddd: 0, assets: [], layers,
    meta: { g: 'Beer Studios brand kit', a: 'Easing: facets = easeOutQuart cubic-bezier(.25,1,.5,1); slide = easeInOutCubic cubic-bezier(.65,0,.35,1)' } };
}
fs.writeFileSync(path.join(OUT, 'beer-studios-splash.lottie.json'), JSON.stringify(lottie(true)));
fs.writeFileSync(path.join(OUT, 'beer-studios-splash_transparent.lottie.json'), JSON.stringify(lottie(false)));

// ================= AFTER EFFECTS (ExtendScript) =================
const jsPaths = (item) => L.itemPaths(item).map((p) => `{c:${p.closed},v:${JSON.stringify(p.pts.map((q) => q.p.map((n) => +n.toFixed(3))))},i:${JSON.stringify(p.pts.map((q) => q.i.map((n) => +n.toFixed(3))))},o:${JSON.stringify(p.pts.map((q) => q.o.map((n) => +n.toFixed(3))))}}`).join(',');
const facetsJs = ORDER_TOP_FIRST.map((id) => { const p = mark.find((m) => m.id === id); const o = OFFS[id]; return `  {name:${JSON.stringify(id)},fill:${JSON.stringify(hex(FILL[p.role]))},off:[${o.dx.toFixed(3)},${o.dy.toFixed(3)}],paths:[${jsPaths(p.item)}]}`; }).join(',\n');
const jsx = `// Beer Studios — Splash (3.40 s) — After Effects build script
// How to run: open After Effects → File ▸ Scripts ▸ Run Script File… → choose this file.
// It builds the comp "Beer Studios Splash" (1280×720, 60 fps, 3.4 s) with fully editable layers & easing keyframes.
// NOTE: generated programmatically and not tested inside After Effects (not available in the build environment).
// If a line errors, tell me the message and I'll fix the script. Requires AE 2020 or newer.
(function () {
  var FPS = 60, DUR = ${T.exitEnd}, W = ${W}, H = ${H};
  var T = ${JSON.stringify({ snapStart: T.snapStart, snapEnd: T.snapEnd, slideStart: T.slideStart, slideEnd: T.slideEnd, heroEnd: T.heroEnd, exitEnd: T.exitEnd, snapDur: T.snapDur })};
  var LY = ${JSON.stringify({ S: LY.S, CY: LY.CY, markSolo: LY.markSolo, markFinalX: LY.markFinalX, markFinalY: LY.markFinalY, wmX: LY.wmX, wmY: LY.wmY, wmStartOffset: LY.wmStartOffset, curtainStart, curtainEnd, MARK_SCALE })};
  var CHARCOAL = ${JSON.stringify(hex(L.BRAND.charcoal))}, CREAM = ${JSON.stringify(hex(L.BRAND.cream))};
  var FACETS = [
${facetsJs}
  ];
  var BEER = [${jsPaths(wm[0].item)}], STUDIOS = [${jsPaths(wm[1].item)}];

  app.beginUndoGroup("Beer Studios Splash");
  var comp = app.project.items.addComp("Beer Studios Splash", W, H, 1, DUR, FPS);
  comp.bgColor = CHARCOAL;

  function mkShape(d) { var s = new Shape(); s.vertices = d.v; s.inTangents = d.i; s.outTangents = d.o; s.closed = d.c; return s; }
  function addPaths(layer, name, paths, fill, opacity) {
    var g = layer.property("Contents").addProperty("ADBE Vector Group"); g.name = name;
    for (var k = 0; k < paths.length; k++) {
      var sp = g.property("Contents").addProperty("ADBE Vector Shape - Group"); sp.name = "path " + (k + 1);
      sp.property("ADBE Vector Shape").setValue(mkShape(paths[k]));
    }
    var fl = g.property("Contents").addProperty("ADBE Vector Graphic - Fill"); fl.property("ADBE Vector Fill Color").setValue(fill);
    g.property("ADBE Vector Transform Group").property("ADBE Vector Group Opacity").setValue(opacity || 100);
  }
  // cubic-bezier easing between two keys: speed/influence conversion (speed in units/sec, dist = |delta|)
  function ease2(prop, t0, t1, v0, v1, bez, dist) {
    prop.setValueAtTime(t0, v0); prop.setValueAtTime(t1, v1);
    var dt = t1 - t0, x1 = bez[0], y1 = bez[1], x2 = bez[2], y2 = bez[3];
    var outSp = x1 > 0 ? (y1 / x1) * dist / dt : 0, inSp = (1 - x2) > 0 ? ((1 - y2) / (1 - x2)) * dist / dt : 0;
    var eo = new KeyframeEase(outSp, Math.max(0.1, x1 * 100)), ei = new KeyframeEase(inSp, Math.max(0.1, (1 - x2) * 100));
    var n = (prop.value instanceof Array) ? prop.value.length : 1, outArr = [], inArr = [];
    try { prop.setTemporalEaseAtKey(1, [ei], [eo]); prop.setTemporalEaseAtKey(2, [ei], [eo]); }
    catch (e) { for (var j = 0; j < n; j++) { outArr.push(eo); inArr.push(ei); } prop.setTemporalEaseAtKey(1, inArr, outArr); prop.setTemporalEaseAtKey(2, inArr, outArr); }
    // key 1 should only use its OUT ease, key 2 only its IN ease (set above uses both; harmless for 2-key segments)
  }
  function linearKeys(prop, pts) { for (var i = 0; i < pts.length; i++) prop.setValueAtTime(pts[i][0], pts[i][1]); }
  var OUTQ = [0.25, 1, 0.5, 1], INOUTC = [0.65, 0, 0.35, 1];
  var FOP = [[0, 0], [T.snapStart, 0], [T.snapStart + 0.28 * T.snapDur, 100], [T.heroEnd, 100], [T.exitEnd, 0]];
  var WOP = [[0, 0], [T.slideStart, 0], [T.slideStart + 0.16, 100], [T.heroEnd, 100], [T.exitEnd, 0]];

  // background
  var bg = comp.layers.addSolid(CHARCOAL, "background", W, H, 1, DUR); bg.moveToEnd();

  // mark mover (null)
  var mover = comp.layers.addNull(DUR); mover.name = "mark-mover";
  var tr = mover.property("Transform");
  tr.property("Anchor Point").setValue([100, 110]); tr.property("Scale").setValue([LY.MARK_SCALE * 100, LY.MARK_SCALE * 100]);
  var dMark = Math.abs(LY.markFinalX - LY.markSolo);
  ease2(tr.property("Position"), T.slideStart, T.slideEnd, [LY.markSolo, LY.CY], [LY.markFinalX, LY.markFinalY], INOUTC, dMark);

  // facets (listed top-most first; add in reverse so stacking matches)
  for (var f = FACETS.length - 1; f >= 0; f--) {
    var F = FACETS[f], L1 = comp.layers.addShape(); L1.name = F.name; L1.parent = mover;
    addPaths(L1, F.name, F.paths, F.fill, 100);
    var ft = L1.property("Transform");
    ease2(ft.property("Position"), T.snapStart, T.snapEnd, F.off, [0, 0], OUTQ, Math.sqrt(F.off[0] * F.off[0] + F.off[1] * F.off[1]));
    linearKeys(ft.property("Opacity"), FOP);
  }

  // curtain matte + wordmark
  var wmL = comp.layers.addShape(); wmL.name = "wordmark";
  addPaths(wmL, "Beer", BEER, CREAM, 100); addPaths(wmL, "STUDIOS", STUDIOS, CREAM, 92);
  var wt = wmL.property("Transform"); wt.property("Anchor Point").setValue([0, 0]); wt.property("Scale").setValue([LY.S * 100, LY.S * 100]);
  ease2(wt.property("Position"), T.slideStart, T.slideEnd, [LY.wmX + LY.wmStartOffset, LY.wmY], [LY.wmX, LY.wmY], INOUTC, Math.abs(LY.wmStartOffset));
  linearKeys(wt.property("Opacity"), WOP);

  var matte = comp.layers.addShape(); matte.name = "curtain-matte (rides on the B's right edge)";
  var rg = matte.property("Contents").addProperty("ADBE Vector Group");
  var rc = rg.property("Contents").addProperty("ADBE Vector Shape - Rect"); rc.property("ADBE Vector Rect Size").setValue([900, 720]); rc.property("ADBE Vector Rect Position").setValue([450, 360]);
  rg.property("Contents").addProperty("ADBE Vector Graphic - Fill").property("ADBE Vector Fill Color").setValue([1, 1, 1]);
  matte.property("Transform").property("Anchor Point").setValue([0, 0]);
  ease2(matte.property("Transform").property("Position"), T.slideStart, T.slideEnd, [LY.curtainStart, 0], [LY.curtainEnd, 0], INOUTC, Math.abs(LY.curtainEnd - LY.curtainStart));
  matte.moveBefore(wmL);
  try { wmL.setTrackMatte(matte, TrackMatteType.ALPHA); } catch (e) { wmL.trackMatteType = TrackMatteType.ALPHA; }
  matte.enabled = false;   // matte layer itself is hidden (AE does this automatically on newer versions)

  comp.openInViewer();
  app.endUndoGroup();
  alert("Beer Studios Splash comp created. Press 0 (RAM preview) to play.");
})();
`;
fs.writeFileSync(path.join(OUT, 'beer-studios-splash_after-effects-build.jsx'), jsx);
console.log('motion sources written to', OUT);
