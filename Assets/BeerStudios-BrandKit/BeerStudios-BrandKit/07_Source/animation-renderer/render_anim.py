"""Render the Beer Studios splash animation deterministically from the ORIGINAL HTML timeline.
Usage: python3 render_anim.py <splash.html> <font_dir> <out_dir>
Calls the page's own renderFrame(t) for every frame (no screen recording => perfect frame pacing).
"""
import asyncio, sys, base64, os, re
from playwright.async_api import async_playwright

SRC, FONTS, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
FPS, DUR = 60, 3.4
N = round(FPS * DUR)  # 204 frames

def page_html(bg_mode, viewbox=None):
    html = open(SRC).read()
    bgcss = 'transparent' if bg_mode == 'alpha' else '#161513'
    css = f"html,body{{background:{bgcss}!important}}#hint{{display:none!important}}#splash-svg > rect{{display:none}}"
    return html.replace('</head>', f'<style>{css}</style></head>')

async def capture(name, width, height, scale=1, bg='solid', viewbox=None, t_max=None, subdir=None):
    d = os.path.join(OUT, name); os.makedirs(d, exist_ok=True)
    html_path = os.path.join(OUT, f'_{name}.html'); open(html_path, 'w').write(page_html(bg))
    async with async_playwright() as p:
        b = await p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--allow-file-access-from-files'])
        pg = await b.new_page(viewport={'width': width, 'height': height}, device_scale_factor=scale)
        await pg.route('**/*', lambda r: r.continue_() if r.request.url.startswith('file:') else r.abort())
        await pg.goto('file://' + html_path + '?t=0')
        await pg.evaluate("state.isPlaying=false")
        if viewbox:
            await pg.evaluate(f"document.getElementById('splash-svg').setAttribute('viewBox','{viewbox}')")
        await pg.wait_for_timeout(300)
        frames = N if t_max is None else int(t_max * FPS) + 1
        for i in range(frames):
            await pg.evaluate(f"state.isPlaying=false;renderFrame({i / FPS})")
            await pg.screenshot(path=os.path.join(d, f'f_{i:04d}.png'), omit_background=(bg == 'alpha'))
        await b.close()
    os.remove(html_path)
    print('captured', name, frames)

async def audio():
    html_path = os.path.join(OUT, '_audio.html'); open(html_path, 'w').write(page_html('solid'))
    js = r"""
async () => {
  // deterministic noise so renders are reproducible
  let s = 0x9E3779B9; Math.random = () => { s |= 0; s = s + 0x6D2B79F5 | 0; let t = Math.imul(s ^ s >>> 15, 1 | s); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
  const SR = 48000, ctx = new OfflineAudioContext(1, Math.ceil(SR * 3.4), SR);
  const T = TIMELINE;
  // --- swell (0.200s -> 1.2375s): copied from original playGlideAirSwell ---
  { const now = T.snapStart, dur = T.snapDur;
    const src = ctx.createBufferSource(); src.buffer = createPinkNoiseBuffer(ctx, dur + 0.06);
    const lp = ctx.createBiquadFilter(); lp.type = 'lowpass';
    lp.frequency.setValueAtTime(220, now); lp.frequency.exponentialRampToValueAtTime(640, now + dur * 0.94); lp.Q.setValueAtTime(0.9, now);
    const gain = ctx.createGain(); gain.gain.setValueAtTime(0.0001, now);
    gain.gain.exponentialRampToValueAtTime(0.085, now + dur * 0.92); gain.gain.exponentialRampToValueAtTime(0.0001, now + dur);
    src.connect(lp); lp.connect(gain); gain.connect(ctx.destination); src.start(now); src.stop(now + dur + 0.02); }
  // --- thock (1.2375s): copied from original playMagneticLockThock ---
  { const now = T.snapEnd;
    const subOsc = ctx.createOscillator(); subOsc.type = 'sine';
    subOsc.frequency.setValueAtTime(110, now); subOsc.frequency.exponentialRampToValueAtTime(52, now + 0.180);
    const subGain = ctx.createGain(); subGain.gain.setValueAtTime(0.001, now); subGain.gain.linearRampToValueAtTime(0.46, now + 0.004); subGain.gain.exponentialRampToValueAtTime(0.0008, now + 0.210);
    subOsc.connect(subGain); subGain.connect(ctx.destination); subOsc.start(now); subOsc.stop(now + 0.23);
    const clickDur = 0.025, clickLen = Math.floor(ctx.sampleRate * clickDur);
    const clickBuf = ctx.createBuffer(1, clickLen, ctx.sampleRate), cData = clickBuf.getChannelData(0);
    for (let i = 0; i < clickLen; i++) cData[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / clickLen, 2.4);
    const clickSrc = ctx.createBufferSource(); clickSrc.buffer = clickBuf;
    const clickBp = ctx.createBiquadFilter(); clickBp.type = 'bandpass'; clickBp.frequency.setValueAtTime(680, now); clickBp.Q.setValueAtTime(1.6, now);
    const clickGain = ctx.createGain(); clickGain.gain.setValueAtTime(0.55, now); clickGain.gain.exponentialRampToValueAtTime(0.001, now + clickDur);
    clickSrc.connect(clickBp); clickBp.connect(clickGain); clickGain.connect(ctx.destination); clickSrc.start(now);
    const tailDur = 0.350, tailSrc = ctx.createBufferSource(); tailSrc.buffer = createPinkNoiseBuffer(ctx, tailDur);
    const tailLp = ctx.createBiquadFilter(); tailLp.type = 'lowpass'; tailLp.frequency.setValueAtTime(360, now); tailLp.frequency.exponentialRampToValueAtTime(120, now + tailDur);
    const tailGain = ctx.createGain(); tailGain.gain.setValueAtTime(0.001, now); tailGain.gain.linearRampToValueAtTime(0.11, now + 0.012); tailGain.gain.exponentialRampToValueAtTime(0.0005, now + tailDur);
    tailSrc.connect(tailLp); tailLp.connect(tailGain); tailGain.connect(ctx.destination); tailSrc.start(now); tailSrc.stop(now + tailDur + 0.02); }
  const buf = await ctx.startRendering(); const d = buf.getChannelData(0);
  let peak = 0; for (const v of d) peak = Math.max(peak, Math.abs(v));
  const pcm = new Int16Array(d.length); for (let i = 0; i < d.length; i++) pcm[i] = Math.max(-1, Math.min(1, d[i])) * 32767;
  let bin = ''; const u8 = new Uint8Array(pcm.buffer); for (let i = 0; i < u8.length; i += 8192) bin += String.fromCharCode.apply(null, u8.subarray(i, i + 8192));
  return { peak, b64: btoa(bin) };
}"""
    async with async_playwright() as p:
        b = await p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--allow-file-access-from-files'])
        pg = await b.new_page()
        await pg.route('**/*', lambda r: r.continue_() if r.request.url.startswith('file:') else r.abort())
        await pg.goto('file://' + html_path + '?t=0')
        await pg.wait_for_timeout(300)
        res = await pg.evaluate(js)
        await b.close()
    os.remove(html_path)
    import wave
    raw = base64.b64decode(res['b64'])
    with wave.open(os.path.join(OUT, 'splash-sound.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(48000); w.writeframes(raw)
    print('audio peak', res['peak'])

async def main():
    os.makedirs(OUT, exist_ok=True)
    await audio()
    await capture('f_4k', 1920, 1080, scale=2)                       # 3840x2160 master
    await capture('f_alpha', 1920, 1080, bg='alpha')                  # transparent 1080p
    await capture('f_square', 1080, 1080, viewbox='340 60 600 600')   # 1:1 crop of same stage
    await capture('f_vertical', 1080, 1920, viewbox='340 -173 600 1067')  # 9:16 crop

asyncio.run(main())
