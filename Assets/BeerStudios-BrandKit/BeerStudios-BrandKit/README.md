# Beer Studios — Brand Kit v1.1

Start with **08_Brand_Guidelines/Beer-Studios_Brand-Guidelines.pdf** (10 pages: logos, clear space, colours, type, misuse, motion, file guide).

| Folder | What's inside |
|---|---|
| 01_Logos | 4 lockups (horizontal, stacked, mark, wordmark) × 6 colourways. **SVG** (editable, outlined text, `tight/` = no margin), **PDF + EPS** (print), **PNG** transparent 256–4096 px, **PNG-on-background** |
| 02_Icons_Favicons | `web/` favicon.ico/svg/png, apple-touch, Safari pinned tab · `ios/` · `android/` adaptive layers + Play Store · `pwa/` + manifest |
| 03_Web_Optimized | Minified SVGs, PNG/WebP @1x/@2x, email-signature PNGs, `head-snippet.html` |
| 04_Social_Media | Avatars, X, LinkedIn, Facebook, YouTube, OG/GitHub/Twitter cards, Instagram, itch.io, Twitch |
| 05_Presentation | 1920×1080 slide backgrounds (dark/light), transparent logos |
| 06_Animation | `mp4/` 1080p60, 4K60, with sound, square, vertical, 2.6 s intro-hold · `webm/` · `transparent/` (WebM alpha + PNG sequence) · `gif/` · stills · sound · **`editable-source/`** |
| 07_Source | Generator scripts, original prototypes, Space Grotesk fonts + OFL licence |
| 08_Brand_Guidelines | PDF + colour files (`.ase`, CSS, JSON, Tailwind) |

## Editable animation (06_Animation/editable-source)
- `beer-studios-splash.lottie.json` (+ `_transparent`) — Lottie. Layers: 5 named facets, mark-mover, wordmark, curtain matte, background. Real easing keyframes (not baked). Preview at lottiefiles.com, use in web/iOS/Android, or import into After Effects with the free LottieFiles plugin.
- `beer-studios-splash_after-effects-build.jsx` — in After Effects: File ▸ Scripts ▸ Run Script File. Builds the comp with editable layers and easing. **Generated but not tested inside After Effects** (not available here); if it errors, send me the message.
- `beer-studios-splash.html` — dependency-free web version (click / Space replays with sound; `?t=1.5` shows a single frame).

## v1.1 changes
1. **3-tone mark everywhere** (vibrant spine, mid-teal roofs, deep-teal bars) — animation, logos, icons, social. The animation's final frame now matches the horizontal logo file (same mark, spacing and wordmark).
2. **1-colour mark rebuilt**: the over/under gaps are cut from one side only, so the spine keeps a straight unbroken edge and the waist no longer has a hook/notch.
3. **Wordmark reveal fixed**: the curtain now rides on the B's right edge and the text starts fully hidden, so it only ever emerges from behind the B — nothing appears left of it. Mark, text and curtain share one easing value, so they cannot drift out of sync.

## Things you should know
- The animation's final lockup now uses the logo's spacing, which is slightly wider than your original splash prototype (that one was tighter than the logo file).
- CMYK values are plain conversions; no Pantone/ICC profile. Proof before print.
- iOS `Contents.json` follows the iOS 18 format but is untested in Xcode.
- Video backgrounds decode to #151311 instead of #161513 (1 level, normal for YUV video); PNG/SVG are exact.
- Lottie easing uses standard cubic-bezier approximations of the original curves (visually identical; edge-pixel differences only).
- Fonts are WOFF/WOFF2 only; get TTF/OTF from Google Fonts if you want to install Space Grotesk.
- Trademark clearance is not included.
