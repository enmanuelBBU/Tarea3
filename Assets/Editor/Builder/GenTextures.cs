using System.IO;
using UnityEditor;
using UnityEngine;

namespace BocaDelValle.EditorTools
{
    /// <summary>
    /// Texturas procedurales propias: capas del terreno (albedo + normal map), piedra de los muros
    /// (albedo + normal map), skybox panorámico de día y de noche, y sprites para partículas.
    /// </summary>
    public static class GenTextures
    {
        public const string Dir = "Assets/Art/Generated/Textures";

        // ------------------------------------------------------------------ ruido

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static int Wrap(int v, int p) => ((v % p) + p) % p;

        /// <summary>Ruido de valor que se repite cada `period` celdas (textura sin costuras).</summary>
        public static float Value(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            int xa = Wrap(x0, period), xb = Wrap(x0 + 1, period), ya = Wrap(y0, period), yb = Wrap(y0 + 1, period);
            float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed), c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>fBm periódico: u, v en [0,1).</summary>
        public static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            int p = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Value(u * p, v * p, p, seed + o * 31);
                norm += amp;
                amp *= 0.5f;
                p *= 2;
            }
            return sum / norm;
        }

        // ------------------------------------------------------------------ escritura

        static void Save(Texture2D tex, string name)
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(Path.Combine(Dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        delegate float HeightFn(float u, float v);
        delegate Color ColorFn(float u, float v, float h);

        static void MakeMaterialPair(string name, int size, HeightFn height, ColorFn color, float bump)
        {
            var hmap = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    hmap[y * size + x] = height(x / (float)size, y / (float)size);
            var alb = new Texture2D(size, size, TextureFormat.RGB24, false);
            var nrm = new Texture2D(size, size, TextureFormat.RGB24, false);
            var ac = new Color[size * size];
            var nc = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float h = hmap[y * size + x];
                    ac[y * size + x] = color(x / (float)size, y / (float)size, h);
                    float hl = hmap[y * size + Wrap(x - 1, size)], hr = hmap[y * size + Wrap(x + 1, size)];
                    float hd = hmap[Wrap(y - 1, size) * size + x], hu = hmap[Wrap(y + 1, size) * size + x];
                    var n = new Vector3((hl - hr) * bump, (hd - hu) * bump, 1f).normalized;
                    nc[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f);
                }
            alb.SetPixels(ac); alb.Apply();
            nrm.SetPixels(nc); nrm.Apply();
            Save(alb, name + "_Albedo");
            Save(nrm, name + "_Normal");
        }

        // ------------------------------------------------------------------ texturas

        public static void GenerateAll()
        {
            const int S = 512;
            // Pasto: manchas suaves + briznas
            MakeMaterialPair("Grass", S,
                (u, v) => Fbm(u, v, 8, 5, 1) * 0.6f + Fbm(u, v, 64, 2, 2) * 0.4f,
                (u, v, h) =>
                {
                    float patch = Fbm(u, v, 4, 3, 3);
                    var c = Color.Lerp(new Color(0.26f, 0.45f, 0.17f), new Color(0.42f, 0.6f, 0.24f), patch);
                    return c * Mathf.Lerp(0.82f, 1.12f, h);
                }, 6f);
            // Tierra: con piedritas
            MakeMaterialPair("Dirt", S,
                (u, v) =>
                {
                    float pebbles = Smooth(0.62f, 0.75f, Fbm(u, v, 32, 2, 11));
                    return Fbm(u, v, 8, 4, 10) * 0.5f + pebbles * 0.5f;
                },
                (u, v, h) => Color.Lerp(new Color(0.36f, 0.26f, 0.17f), new Color(0.55f, 0.43f, 0.3f), h),
                9f);
            // Roca: grietas (ruido "ridged")
            MakeMaterialPair("Rock", S,
                (u, v) =>
                {
                    float r = 1f - Mathf.Abs(Fbm(u, v, 6, 5, 20) * 2f - 1f);
                    return Mathf.Pow(r, 3f) * 0.6f + Fbm(u, v, 16, 3, 21) * 0.4f;
                },
                (u, v, h) =>
                {
                    float tint = Fbm(u, v, 3, 2, 22);
                    var c = Color.Lerp(new Color(0.42f, 0.41f, 0.39f), new Color(0.58f, 0.55f, 0.5f), tint);
                    return c * Mathf.Lerp(0.7f, 1.15f, h);
                }, 10f);
            // Pasto seco (granja)
            MakeMaterialPair("DryGrass", S,
                (u, v) => Fbm(u, v, 8, 4, 30) * 0.5f + Fbm(u, v, 96, 1, 31) * 0.5f,
                (u, v, h) => Color.Lerp(new Color(0.55f, 0.48f, 0.25f), new Color(0.72f, 0.64f, 0.36f), Fbm(u, v, 4, 3, 32)) * Mathf.Lerp(0.85f, 1.1f, h),
                6f);
            // Bloques de piedra de los muros (4 hileras de ladrillos desplazados)
            MakeMaterialPair("StoneBlocks", S,
                (u, v) =>
                {
                    float rows = 4f, cols = 2f;
                    float ry = v * rows;
                    int row = Mathf.FloorToInt(ry);
                    float rx = u * cols + (row % 2) * 0.5f;
                    float fx = rx - Mathf.Floor(rx), fy = ry - row;
                    float edge = Mathf.Min(Mathf.Min(fx, 1 - fx) * cols * 2.2f, Mathf.Min(fy, 1 - fy) * rows * 0.55f);
                    float groove = Smooth(0f, 0.08f, edge);
                    return groove * (0.75f + 0.25f * Fbm(u, v, 16, 3, 40));
                },
                (u, v, h) =>
                {
                    int row = Mathf.FloorToInt(v * 4f);
                    int col = Mathf.FloorToInt(u * 2f + (row % 2) * 0.5f);
                    float tint = Hash(col, row, 41);
                    var c = Color.Lerp(new Color(0.45f, 0.43f, 0.4f), new Color(0.62f, 0.58f, 0.52f), tint);
                    return h < 0.3f ? new Color(0.25f, 0.23f, 0.21f) : c * Mathf.Lerp(0.8f, 1.1f, h);
                }, 14f);

            MakeParticleSprites();
            MakeSky(false);
            MakeSky(true);
        }

        static void MakeParticleSprites()
        {
            const int S = 64;
            var soft = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var star = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var edge = new Texture2D(64, 4, TextureFormat.RGBA32, false);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2 - 1, dy = (y + 0.5f) / S * 2 - 1;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1 - r);
                    soft.SetPixel(x, y, new Color(1, 1, 1, a * a));
                    float cross = Mathf.Clamp01(1 - Mathf.Abs(dx) * 8) * Mathf.Clamp01(1 - Mathf.Abs(dy)) +
                                  Mathf.Clamp01(1 - Mathf.Abs(dy) * 8) * Mathf.Clamp01(1 - Mathf.Abs(dx));
                    float sa = Mathf.Clamp01(cross + Mathf.Pow(Mathf.Clamp01(1 - r * 2.2f), 2));
                    star.SetPixel(x, y, new Color(1, 1, 1, sa));
                }
            for (int x = 0; x < 64; x++)
                for (int y = 0; y < 4; y++)
                {
                    float t = x / 63f; // 0 = borde interior del agujero, 1 = exterior
                    edge.SetPixel(x, y, new Color(0.02f, 0f, 0.04f, Mathf.Pow(1 - t, 1.6f)));
                }
            soft.Apply(); star.Apply(); edge.Apply();
            Save(soft, "FX_Soft");
            Save(star, "FX_Star");
            Save(edge, "Hole_EdgeGradient");
        }

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        /// <summary>Panorama equirectangular 2048x1024: cielo, nubes y cordillera lejana (día) o estrellas y luna (noche).</summary>
        static void MakeSky(bool night)
        {
            const int W = 2048, H = 1024;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            var px = new Color[W * H];
            Vector3 moon = new Vector3(-0.5f, 0.45f, 0.75f).normalized;
            for (int y = 0; y < H; y++)
            {
                float lat = (y + 0.5f) / H * Mathf.PI - Mathf.PI / 2f; // -90..90
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float lon = u * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon));
                    float el = lat / (Mathf.PI / 2f); // -1..1
                    Color c;
                    if (!night)
                    {
                        var zenith = new Color(0.2f, 0.42f, 0.82f);
                        var horizon = new Color(0.72f, 0.84f, 0.95f);
                        c = Color.Lerp(horizon, zenith, Mathf.Pow(Mathf.Clamp01(el), 0.55f));
                        if (el > 0)
                        {
                            float sc = 1f / (dir.y + 0.12f);
                            float cx = dir.x * sc * 0.35f, cz = dir.z * sc * 0.35f;
                            float n = Fbm(cx * 0.22f + 10f, cz * 0.22f + 10f, 8, 5, 7);
                            float cloud = Smooth(0.52f, 0.72f, n) * Smooth(0.02f, 0.15f, el);
                            var cc = Color.Lerp(new Color(0.85f, 0.88f, 0.93f), Color.white, Smooth(0.6f, 0.8f, n));
                            c = Color.Lerp(c, cc, cloud * 0.9f);
                        }
                        else
                        {
                            c = Color.Lerp(horizon, new Color(0.5f, 0.58f, 0.55f), Mathf.Clamp01(-el * 4f));
                        }
                    }
                    else
                    {
                        var zenith = new Color(0.008f, 0.012f, 0.04f);
                        var horizon = new Color(0.04f, 0.05f, 0.11f);
                        c = Color.Lerp(horizon, zenith, Mathf.Pow(Mathf.Clamp01(el), 0.5f));
                        if (el > 0.02f)
                        {
                            float st = Hash(x / 2, y / 2, 99);
                            if (st > 0.9965f) c += Color.white * Mathf.Lerp(0.3f, 1f, (st - 0.9965f) / 0.0035f) * Smooth(0.02f, 0.2f, el);
                            float milky = Fbm(u * 3f, (el + 1f) * 0.5f, 6, 4, 101) * Smooth(0.3f, 0f, Mathf.Abs(el - 0.5f * Mathf.Sin(lon)));
                            c += new Color(0.05f, 0.05f, 0.09f) * milky;
                        }
                        float md = Vector3.Angle(dir, moon);
                        if (md < 2.2f) c = new Color(0.92f, 0.93f, 0.85f) * (1f - 0.15f * Fbm(u * 50, el * 50, 64, 2, 5));
                        else c += new Color(0.25f, 0.28f, 0.4f) * Mathf.Pow(Mathf.Clamp01(1f - md / 25f), 3f) * 0.5f;
                        if (el < 0) c = Color.Lerp(horizon, new Color(0.01f, 0.01f, 0.02f), Mathf.Clamp01(-el * 4f));
                    }
                    // Cordillera lejana (se repite al dar la vuelta: ruido periódico en longitud)
                    float ridge = 0.035f + 0.07f * Fbm(u, 0.5f, 6, 4, night ? 55 : 55) + 0.02f * Fbm(u, 0.25f, 40, 2, 56);
                    float ridge2 = 0.02f + 0.045f * Fbm(u, 0.7f, 9, 4, 57);
                    if (el < ridge2 && el > -0.05f)
                        c = night ? new Color(0.012f, 0.014f, 0.025f) : Color.Lerp(new Color(0.38f, 0.45f, 0.42f), new Color(0.55f, 0.65f, 0.7f), el / ridge2 * 0.3f);
                    else if (el < ridge && el > -0.05f)
                        c = night ? new Color(0.02f, 0.025f, 0.045f) : Color.Lerp(c, new Color(0.5f, 0.6f, 0.7f), 0.75f);
                    px[y * W + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            Save(tex, night ? "Sky_Night" : "Sky_Day");
        }

        // ------------------------------------------------------------------ importación

        public static void ConfigureImporters()
        {
            foreach (var n in new[] { "Grass", "Dirt", "Rock", "DryGrass", "StoneBlocks" })
            {
                Configure(n + "_Albedo", TextureImporterType.Default, true, TextureWrapMode.Repeat, 1024);
                Configure(n + "_Normal", TextureImporterType.NormalMap, true, TextureWrapMode.Repeat, 1024);
            }
            Configure("FX_Soft", TextureImporterType.Default, true, TextureWrapMode.Clamp, 64, alpha: true);
            Configure("FX_Star", TextureImporterType.Default, true, TextureWrapMode.Clamp, 64, alpha: true);
            Configure("Hole_EdgeGradient", TextureImporterType.Default, false, TextureWrapMode.Clamp, 64, alpha: true);
            Configure("Sky_Day", TextureImporterType.Default, false, TextureWrapMode.Clamp, 2048, skybox: true);
            Configure("Sky_Night", TextureImporterType.Default, false, TextureWrapMode.Clamp, 2048, skybox: true);
        }

        static void Configure(string name, TextureImporterType type, bool mips, TextureWrapMode wrap, int maxSize, bool alpha = false, bool skybox = false)
        {
            string path = $"{Dir}/{name}.png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = type;
            imp.mipmapEnabled = mips;
            imp.wrapMode = wrap;
            if (skybox) imp.wrapModeU = TextureWrapMode.Repeat;
            imp.maxTextureSize = maxSize;
            imp.alphaIsTransparency = alpha;
            imp.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            imp.SaveAndReimport();
        }

        public static Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/{name}.png");
    }
}
