// Generates the splash animation source (clean, dependency-free HTML) from the SAME geometry as the logo files.
// Timeline/easing/audio are carried over unchanged from the original prototype.
import fs from 'node:fs';
import * as L from './lib.mjs';

export const T = { breathEnd: 0.2, snapStart: 0.2, snapEnd: 1.2375, snapDur: 1.0375, holdCenterEnd: 1.6875,
  slideStart: 1.6875, slideEnd: 2.3375, slideDur: 0.65, holdEndPause: 2.6, heroEnd: 2.9, exitEnd: 3.4, exitDur: 0.5 };
export const MARK_SCALE = 0.98;
const S = MARK_SCALE / 0.87;               // lockup scale so the mark keeps its prototype size
const CX = 640, CY = 360;

// facets: same order/offsets as the prototype, geometry + 3-tone colours identical to the logo
const iso = (dc, dr) => ({ dx: dc * L.ISO_DX, dy: dr * 38 + dc * 19 });
const OFFS = { 'facet-bottom-bar': iso(-6.6, 6.6), 'facet-mid-bar': iso(7.2, 0), 'facet-top-roof': iso(6.4, -6.4), 'facet-low-roof': iso(-6.2, 0), 'facet-spine': iso(0, 6.8) };
const ORDER = ['facet-bottom-bar', 'facet-mid-bar', 'facet-top-roof', 'facet-low-roof', 'facet-spine'];
const FILL = { deep: L.BRAND.tealDeep, mid: L.BRAND.tealMid, vibrant: L.BRAND.tealVibrant };
const markParts = L.buildMark('color');
const facets = ORDER.map((id) => { const p = markParts.find((m) => m.id === id); return { id, d: L.itemD(p.item), fill: FILL[p.role], off: OFFS[id], item: p.item }; });
const wm = L.buildWordmark({ rCut: true });
const beerD = L.itemD(wm[0].item), studiosD = L.itemD(wm[1].item);

// final lockup placement (centred on stage), taken from the logo's horizontal lockup
const lock = L.buildLockup('horizontal', 'color');
const lb = L.boundsOf(lock);
const lcx = lb.x + lb.w / 2, lcy = lb.y + lb.h / 2;
export const LAYOUT = {
  S, CX, CY,
  markSolo: CX,
  markFinalX: CX + S * (30 + 0.87 * 100 - lcx),          // mark centre (local 100,110) in lockup space = (30+87, 14+95.7)
  markFinalY: CY + S * (14 + 0.87 * 110 - lcy),
  wmX: CX + S * (226 - lcx),
  wmY: CY + S * (124 - lcy),
  beerW: L.WM.beerAdv * S,
  markRightHalf: (L.isoPt(3, 0).x - 100) * MARK_SCALE,   // mark visual right edge relative to its centre
  wmStartOffset: 0,                                      // computed below
};
LAYOUT.wmStartOffset = (LAYOUT.markSolo + LAYOUT.markRightHalf - 1 - LAYOUT.beerW) - LAYOUT.wmX; // text starts fully hidden behind the curtain
if (process.argv[1].endsWith('build-splash.mjs')) {
  const out = process.argv[2];
  const html = `<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Beer Studios — Splash (3.40 s)</title>
<style>html,body{margin:0;height:100%;background:#161513;overflow:hidden}#stage{position:fixed;inset:0}#splash-svg{width:100%;height:100%;display:block}
#hint{position:fixed;bottom:14px;right:16px;font:12px system-ui,sans-serif;color:#F3EFE6;opacity:.35}</style></head>
<body><div id="stage"></div><div id="hint">Click / Space to replay with sound</div>
<script>
const BRAND={charcoal:'#161513',cream:'#F3EFE6'};
const TIMELINE=${JSON.stringify(T)};
const LAYOUT=${JSON.stringify(LAYOUT)};
const FACETS=${JSON.stringify(facets.map(({ id, d, fill, off }) => ({ id, d, fill, off })))};
const BEER_D=${JSON.stringify(beerD)}, STUDIOS_D=${JSON.stringify(studiosD)};
const MARK_SCALE=${MARK_SCALE};
document.getElementById('stage').innerHTML=\`
<svg id="splash-svg" xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1280 720" preserveAspectRatio="xMidYMid meet" role="img" aria-label="Beer Studios splash">
 <defs><clipPath id="curtain"><rect id="curtain-rect" x="640" y="0" width="900" height="720"/></clipPath></defs>
 <rect width="1280" height="720" fill="\${BRAND.charcoal}"/>
 <g id="master" opacity="1">
  <g clip-path="url(#curtain)"><g id="wm"><g id="wm-s"><path id="wordmark-beer" fill="\${BRAND.cream}" d="\${BEER_D}"/><path id="wordmark-studios" fill="\${BRAND.cream}" fill-opacity=".92" d="\${STUDIOS_D}"/></g></g></g>
  <g id="mark">\${FACETS.map(f=>'<path id="'+f.id+'" fill="'+f.fill+'" d="'+f.d+'" opacity="0"/>').join('')}</g>
 </g></svg>\`;
const $=id=>document.getElementById(id);
const clamp01=v=>v<0?0:v>1?1:v;
const easeOutQuart=t=>1-Math.pow(1-clamp01(t),4);
const easeInOutCubic=t=>{const c=clamp01(t);return c<0.5?4*c*c*c:1-Math.pow(-2*c+2,3)/2};
function renderFrame(t){
  const T=TIMELINE,L=LAYOUT;t=Math.max(0,Math.min(T.exitEnd,t));
  // 1. assembly
  const raw=clamp01((t-T.snapStart)/T.snapDur),inv=t<T.snapStart?1:1-easeOutQuart(raw),fo=t<T.snapStart?0:clamp01(raw/0.28);
  // 2. slide (mark + wordmark + curtain share ONE eased value => perfectly in sync)
  const se=t<T.slideStart?0:easeInOutCubic((t-T.slideStart)/T.slideDur);
  const markX=L.markSolo+(L.markFinalX-L.markSolo)*se, markY=L.CY+(L.markFinalY-L.CY)*se;
  $('mark').setAttribute('transform','translate('+markX.toFixed(3)+' '+markY.toFixed(3)+') scale('+MARK_SCALE+') translate(-100 -110)');
  for(const f of FACETS){const e=$(f.id);e.setAttribute('transform','translate('+(f.off.dx*inv).toFixed(3)+' '+(f.off.dy*inv).toFixed(3)+')');e.setAttribute('opacity',fo.toFixed(3));}
  const wmX=L.wmX+L.wmStartOffset*(1-se);
  $('wm').setAttribute('transform','translate('+wmX.toFixed(3)+' '+L.wmY.toFixed(3)+')');
  $('wm-s').setAttribute('transform','scale('+L.S+')');
  $('wm').setAttribute('opacity',(t<T.slideStart?0:clamp01((t-T.slideStart)/0.16)).toFixed(3));
  // curtain left edge rides on the mark's right edge => text can never appear left of / outside the B
  $('curtain-rect').setAttribute('x',(markX+L.markRightHalf-1).toFixed(3));
  // 3. exit
  $('master').setAttribute('opacity',(t>T.heroEnd?1-clamp01((t-T.heroEnd)/T.exitDur):1).toFixed(3));
}
// ---- audio (unchanged from prototype) ----
let audioCtx=null,swell=[];
function ctxOK(){try{const A=window.AudioContext||window.webkitAudioContext;if(!audioCtx)audioCtx=new A();if(audioCtx.state==='suspended')audioCtx.resume();return audioCtx}catch(_){return null}}
function createPinkNoiseBuffer(ctx,sec){const n=Math.max(1,Math.floor(ctx.sampleRate*sec)),b=ctx.createBuffer(1,n,ctx.sampleRate),o=b.getChannelData(0);let b0=0,b1=0,b2=0,b3=0,b4=0,b5=0,b6=0;for(let i=0;i<n;i++){const w=Math.random()*2-1;b0=0.99886*b0+w*0.0555179;b1=0.99332*b1+w*0.0750759;b2=0.969*b2+w*0.153852;b3=0.8665*b3+w*0.3104856;b4=0.55*b4+w*0.5329522;b5=-0.7616*b5-w*0.016898;o[i]=(b0+b1+b2+b3+b4+b5+b6+w*0.5362)*0.085;b6=w*0.115926}return b}
function playSound(){const ctx=ctxOK();if(!ctx)return;const T=TIMELINE;
 {const now=ctx.currentTime+T.snapStart,dur=T.snapDur,src=ctx.createBufferSource();src.buffer=createPinkNoiseBuffer(ctx,dur+0.06);const lp=ctx.createBiquadFilter();lp.type='lowpass';lp.frequency.setValueAtTime(220,now);lp.frequency.exponentialRampToValueAtTime(640,now+dur*0.94);lp.Q.setValueAtTime(0.9,now);const g=ctx.createGain();g.gain.setValueAtTime(0.0001,now);g.gain.exponentialRampToValueAtTime(0.085,now+dur*0.92);g.gain.exponentialRampToValueAtTime(0.0001,now+dur);src.connect(lp);lp.connect(g);g.connect(ctx.destination);src.start(now);src.stop(now+dur+0.02)}
 {const now=ctx.currentTime+T.snapEnd,o=ctx.createOscillator();o.type='sine';o.frequency.setValueAtTime(110,now);o.frequency.exponentialRampToValueAtTime(52,now+0.18);const g=ctx.createGain();g.gain.setValueAtTime(0.001,now);g.gain.linearRampToValueAtTime(0.46,now+0.004);g.gain.exponentialRampToValueAtTime(0.0008,now+0.21);o.connect(g);g.connect(ctx.destination);o.start(now);o.stop(now+0.23);
  const cl=Math.floor(ctx.sampleRate*0.025),cb=ctx.createBuffer(1,cl,ctx.sampleRate),cd=cb.getChannelData(0);for(let i=0;i<cl;i++)cd[i]=(Math.random()*2-1)*Math.pow(1-i/cl,2.4);const cs=ctx.createBufferSource();cs.buffer=cb;const bp=ctx.createBiquadFilter();bp.type='bandpass';bp.frequency.setValueAtTime(680,now);bp.Q.setValueAtTime(1.6,now);const cg=ctx.createGain();cg.gain.setValueAtTime(0.55,now);cg.gain.exponentialRampToValueAtTime(0.001,now+0.025);cs.connect(bp);bp.connect(cg);cg.connect(ctx.destination);cs.start(now);
  const ts=ctx.createBufferSource();ts.buffer=createPinkNoiseBuffer(ctx,0.35);const tl=ctx.createBiquadFilter();tl.type='lowpass';tl.frequency.setValueAtTime(360,now);tl.frequency.exponentialRampToValueAtTime(120,now+0.35);const tg=ctx.createGain();tg.gain.setValueAtTime(0.001,now);tg.gain.linearRampToValueAtTime(0.11,now+0.012);tg.gain.exponentialRampToValueAtTime(0.0005,now+0.35);ts.connect(tl);tl.connect(tg);tg.connect(ctx.destination);ts.start(now);ts.stop(now+0.37)}}
// ---- playback ----
const state={isPlaying:false,t:0,last:0};
function play(sound){state.t=0;state.isPlaying=true;state.last=performance.now();if(sound)playSound();requestAnimationFrame(tick)}
function tick(now){if(!state.isPlaying)return;state.t=Math.min(TIMELINE.exitEnd,state.t+Math.min(0.05,(now-state.last)/1000));state.last=now;renderFrame(state.t);if(state.t>=TIMELINE.exitEnd){state.isPlaying=false;return}requestAnimationFrame(tick)}
addEventListener('keydown',e=>{if(e.code==='Space'){e.preventDefault();play(true)}});addEventListener('click',()=>play(true));
renderFrame(0);
const q=new URLSearchParams(location.search);if(q.has('t')){renderFrame(parseFloat(q.get('t')))}else play(false);
</script></body></html>`;
  fs.writeFileSync(out, html);
  console.log(JSON.stringify(LAYOUT));
}
