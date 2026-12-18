using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Procedurally generates the layered battlefield backdrop (sky gradient, far mountains, rolling hills, clouds)
/// and the UI star icon. All textures are white/alpha masks so <see cref="BattlefieldThemeController"/> can tint
/// them per chapter at runtime. Re-running is idempotent and deterministic (fixed noise seeds).
/// </summary>
public static class SiegeFrontEnvironmentArtBuilder {
    public const string EnvFolder = "Assets/_Assets/Sprites/Environment";
    public const string SkyGradientPath = EnvFolder + "/env_sky_gradient.png";
    public const string MountainsPath = EnvFolder + "/env_mountains.png";
    public const string HillsPath = EnvFolder + "/env_hills.png";
    public const string CloudPath = EnvFolder + "/env_cloud.png";
    public const string IconStarPath = SiegeFrontUIArtBuilder.UIFolder + "/icon_star.png";

    [MenuItem("Tools/SiegeFront/Generate Environment Backdrop Art")]
    public static void BuildAll() {
        Directory.CreateDirectory(EnvFolder);
        GenerateSkyGradient(SkyGradientPath, 8, 256);
        GenerateRidge(MountainsPath, 1024, 256, 0.62f, 0.30f, 3, 7.3f, true);
        GenerateRidge(HillsPath, 1024, 192, 0.55f, 0.22f, 2, 2.1f, false);
        GenerateCloud(CloudPath, 256, 128);
        GenerateStarIcon(IconStarPath, 96);
        AssetDatabase.Refresh();

        ConfigureSprite(SkyGradientPath, 32f, TextureWrapMode.Clamp);
        ConfigureSprite(MountainsPath, 100f, TextureWrapMode.Clamp);
        ConfigureSprite(HillsPath, 100f, TextureWrapMode.Clamp);
        ConfigureSprite(CloudPath, 100f, TextureWrapMode.Clamp);
        ConfigureSprite(IconStarPath, 100f, TextureWrapMode.Clamp);
    }

    public static bool AllAssetsExist() {
        return File.Exists(SkyGradientPath) && File.Exists(MountainsPath) && File.Exists(HillsPath) &&
               File.Exists(CloudPath) && File.Exists(IconStarPath);
    }

    // Alpha ramps from 0 at the top to 1 at the bottom (used as a horizon glow over the sky base color).
    private static void GenerateSkyGradient(string path, int w, int h) {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++) {
            float t = 1f - y / (float)(h - 1); // 1 at bottom row (y=0)
            float a = Mathf.Pow(t, 1.6f);
            for (int x = 0; x < w; x++) px[y * w + x] = new Color(1f, 1f, 1f, a);
        }
        Save(tex, px, path);
    }

    /// <summary>
    /// Silhouette ridge: opaque below a noisy skyline. Mountains get sharper octaves plus a faint lit edge,
    /// hills stay smooth. Vertical shading darkens toward the base for depth.
    /// </summary>
    private static void GenerateRidge(string path, int w, int h, float baseHeight, float amplitude, int octaves, float seed, bool sharp) {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        var skyline = new float[w];
        for (int x = 0; x < w; x++) {
            float u = x / (float)w;
            float n = 0f, amp = 1f, freq = sharp ? 3.2f : 1.6f, norm = 0f;
            for (int o = 0; o < octaves; o++) {
                float sample = Mathf.PerlinNoise(u * freq * 4f + seed, seed * 1.7f + o * 13.1f);
                if (sharp) sample = 1f - Mathf.Abs(sample * 2f - 1f); // ridged noise for peaks
                n += sample * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.1f;
            }
            n /= norm;
            // Fade edges toward the base height so the texture tiles visually when placed side by side.
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) * 8f);
            skyline[x] = Mathf.Clamp01(baseHeight - amplitude * 0.5f + n * amplitude * edge + (1f - edge) * 0.02f);
        }

        for (int y = 0; y < h; y++) {
            float v = y / (float)(h - 1);
            for (int x = 0; x < w; x++) {
                float top = skyline[x];
                float alpha = Mathf.Clamp01((top - v) * h * 0.6f); // ~1.5px anti-aliased edge
                float shade = Mathf.Lerp(0.82f, 1f, Mathf.Clamp01(v / Mathf.Max(0.001f, top)));
                if (sharp && top - v < 0.035f && top - v > 0f) shade = 1.12f; // lit ridge line
                px[y * w + x] = new Color(Mathf.Min(1f, shade), Mathf.Min(1f, shade), Mathf.Min(1f, shade), alpha);
            }
        }
        Save(tex, px, path);
    }

    private static void GenerateCloud(string path, int w, int h) {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        Vector3[] puffs = {
            new Vector3(0.30f, 0.42f, 0.22f), new Vector3(0.50f, 0.55f, 0.28f), new Vector3(0.70f, 0.44f, 0.22f),
            new Vector3(0.18f, 0.34f, 0.15f), new Vector3(0.84f, 0.36f, 0.14f), new Vector3(0.42f, 0.36f, 0.20f)
        };
        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                float u = x / (float)(w - 1);
                float v = y / (float)(h - 1);
                float d = 0f;
                foreach (Vector3 p in puffs) {
                    float dx = (u - p.x) / p.z;
                    float dy = (v - p.y) / (p.z * 1.9f);
                    d = Mathf.Max(d, 1f - (dx * dx + dy * dy));
                }
                float flatBottom = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((v - 0.18f) * 6f));
                float a = Mathf.Clamp01(d * 2.2f) * flatBottom;
                float shade = Mathf.Lerp(0.86f, 1f, v);
                px[y * w + x] = new Color(shade, shade, shade, a * 0.95f);
            }
        }
        Save(tex, px, path);
    }

    private static void GenerateStarIcon(string path, int size) {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        Vector2 c = new Vector2(size * 0.5f, size * 0.47f);
        float outer = size * 0.47f;
        float inner = outer * 0.45f;
        var pts = new Vector2[10];
        for (int i = 0; i < 10; i++) {
            float ang = Mathf.Deg2Rad * (90f + i * 36f);
            float r = (i % 2 == 0) ? outer : inner;
            pts[i] = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
        }

        for (int y = 0; y < size; y++) {
            for (int x = 0; x < size; x++) {
                // 4x supersampling for smooth edges.
                float cover = 0f;
                for (int sy = 0; sy < 2; sy++) {
                    for (int sx = 0; sx < 2; sx++) {
                        Vector2 p = new Vector2(x + 0.25f + sx * 0.5f, y + 0.25f + sy * 0.5f);
                        if (InsidePolygon(p, pts)) cover += 0.25f;
                    }
                }
                Vector2 q = new Vector2(x + 0.5f, y + 0.5f);
                float distFromCenter = Vector2.Distance(q, c) / outer;
                // White body with a soft inner bevel (lighter at top-left) so runtime tinting keeps depth.
                float bevel = Mathf.Lerp(1f, 0.78f, Mathf.Clamp01(distFromCenter * 0.9f + (c.y - q.y) / outer * 0.25f));
                float rim = distFromCenter > 0.80f ? 0.72f : 1f;
                float shade = Mathf.Clamp01(bevel * rim);
                px[y * size + x] = new Color(shade, shade, shade, cover);
            }
        }
        Save(tex, px, path);
    }

    private static bool InsidePolygon(Vector2 p, Vector2[] poly) {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++) {
            if (((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)) {
                inside = !inside;
            }
        }
        return inside;
    }

    private static void Save(Texture2D tex, Color[] px, string path) {
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void ConfigureSprite(string path, float ppu, TextureWrapMode wrap) {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = ppu;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = wrap;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
    }
}
