using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BocaDelValle
{
    /// <summary>
    /// Efecto visual de texto rojo derritiéndose: estira los vértices inferiores de cada letra
    /// hacia abajo de forma orgánica/viscosa y genera gotas rojas cayendo desde la base del texto.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class MeltingTextEffect : BaseMeshEffect
    {
        public Color topColor = new Color(1f, 0.12f, 0.1f, 1f);
        public Color bottomColor = new Color(0.45f, 0f, 0.02f, 1f);
        public float maxDrop = 62f;

        float elapsed;
        float duration = 5f;
        bool playing;
        float meltAmount;
        float alpha;

        struct Drip
        {
            public RectTransform rt;
            public Image img;
            public float x, y, startY;
            public float vy;
            public float hold;
            public float baseW, baseH;
            public float life, maxLife;
            public float delay;
        }

        readonly List<Drip> drips = new List<Drip>();
        readonly List<UIVertex> verts = new List<UIVertex>();
        static Sprite dripSprite;

        public void Play(float dur)
        {
            duration = Mathf.Max(0.5f, dur);
            elapsed = 0f;
            meltAmount = 0f;
            alpha = 0f;
            playing = true;
            gameObject.SetActive(true);
            EnsureDrips();
            ResetDrips();
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public void StopAndHide()
        {
            playing = false;
            alpha = 0f;
            meltAmount = 0f;
            foreach (var d in drips)
                if (d.img != null) d.img.enabled = false;
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (!playing) return;
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / duration);

            // Entrada rápida (0..0.4s), derretimiento progresivo y salida escurriendo al final (4.3..5.0s)
            float fadeIn = Mathf.Clamp01(elapsed / 0.4f);
            float fadeOut = 1f - Mathf.Clamp01((elapsed - (duration - 0.75f)) / 0.75f);
            alpha = fadeIn * fadeOut;
            meltAmount = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 0.35f) / (duration - 0.55f)));

            UpdateDrips(Time.deltaTime);
            if (graphic != null) graphic.SetVerticesDirty();

            if (elapsed >= duration)
                StopAndHide();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            verts.Clear();
            vh.GetUIVertexStream(verts);

            // GetUIVertexStream entrega 6 vértices (2 triángulos) por cada carácter/glifo
            for (int i = 0; i + 5 < verts.Count; i += 6)
            {
                float minY = float.MaxValue, maxY = float.MinValue;
                float minX = float.MaxValue, maxX = float.MinValue;
                for (int k = 0; k < 6; k++)
                {
                    var p = verts[i + k].position;
                    if (p.y < minY) minY = p.y;
                    if (p.y > maxY) maxY = p.y;
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                }
                float midY = (minY + maxY) * 0.5f;
                float midX = (minX + maxX) * 0.5f;
                float h1 = Hash(Mathf.RoundToInt(midX / 14f) * 31 + Mathf.RoundToInt(midY / 28f) * 17);
                float h2 = Hash(Mathf.RoundToInt(midX / 14f) * 53 + Mathf.RoundToInt(midY / 28f) * 29 + 7);

                float m = Mathf.Clamp01(meltAmount * (0.72f + 0.55f * h1));
                float m2 = m * m;
                float dropL = maxDrop * m2 * (0.5f + 0.85f * h1);
                float dropR = maxDrop * m2 * (0.5f + 0.85f * h2);
                float sagTop = 14f * m2;
                float sway = Mathf.Sin(elapsed * 2.3f + midX * 0.08f) * 2.5f * m;

                for (int k = 0; k < 6; k++)
                {
                    var v = verts[i + k];
                    bool isBottom = v.position.y < midY;
                    bool isLeft = v.position.x < midX;

                    if (isBottom)
                    {
                        v.position.y -= (isLeft ? dropL : dropR);
                        v.position.x += sway + (isLeft ? 1.2f : -1.2f) * m2;
                    }
                    else
                    {
                        v.position.y -= sagTop;
                    }

                    // Si es sombra oscura (de Shadow), conservamos tono oscuro y solo modulamos el alfa
                    Color c = v.color;
                    bool isShadow = (c.r + c.g + c.b) < 0.45f;
                    if (isShadow)
                    {
                        c.a *= alpha;
                    }
                    else
                    {
                        Color target = isBottom ? Color.Lerp(topColor, bottomColor, Mathf.Clamp01(m * 1.15f)) : topColor;
                        target.a = alpha;
                        c = target;
                    }
                    v.color = c;
                    verts[i + k] = v;
                }
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(verts);
        }

        static float Hash(int seed)
        {
            unchecked
            {
                uint x = (uint)seed * 747796405u + 2891336453u;
                x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
                x = (x >> 22) ^ x;
                return (x & 0xFFFFu) / 65535f;
            }
        }

        // ------------------------------------------------------------------ gotas rojas cayendo

        static Sprite GetDripSprite()
        {
            if (dripSprite != null) return dripSprite;
            const int w = 16, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1); // 0 = punta inferior redonda, 1 = cuello fino superior
                // Perfil de gota: bulbo en la base (ny ~ 0.25) y estrechándose arriba
                float halfW = ny < 0.28f
                    ? Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((0.28f - ny) / 0.28f, 2f))) * 0.48f
                    : Mathf.Lerp(0.48f, 0.06f, Mathf.Pow((ny - 0.28f) / 0.72f, 1.35f));
                for (int x = 0; x < w; x++)
                {
                    float nx = Mathf.Abs((x + 0.5f) / w - 0.5f);
                    float a = Mathf.Clamp01((halfW - nx) * 8f);
                    // Degradado sutil: más oscuro en el bulbo inferior
                    Color col = Color.Lerp(new Color(0.55f, 0.02f, 0.03f, a), new Color(1f, 0.12f, 0.1f, a * 0.9f), ny);
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            dripSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 1f));
            return dripSprite;
        }

        void EnsureDrips()
        {
            if (drips.Count > 0) return;
            var spr = GetDripSprite();
            for (int i = 0; i < 22; i++)
            {
                var go = new GameObject($"Gota_{i}", typeof(RectTransform)) { layer = 5 };
                var rt = (RectTransform)go.transform;
                rt.SetParent(transform, false);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 1f);
                var img = go.AddComponent<Image>();
                img.sprite = spr;
                img.raycastTarget = false;
                img.enabled = false;
                drips.Add(new Drip { rt = rt, img = img });
            }
        }

        void ResetDrips()
        {
            var rect = ((RectTransform)transform).rect;
            float spanX = Mathf.Max(400f, rect.width * 0.78f);
            for (int i = 0; i < drips.Count; i++)
            {
                var d = drips[i];
                SpawnDrip(ref d, spanX, Random.Range(0.25f, 2.6f));
                drips[i] = d;
            }
        }

        void SpawnDrip(ref Drip d, float spanX, float delay)
        {
            bool line1 = Random.value < 0.45f;
            float width = line1 ? spanX * 0.55f : spanX * 0.85f;
            d.x = Random.Range(-width * 0.5f, width * 0.5f);
            // Dos líneas de texto centradas: nacen desde la base de cada línea
            d.startY = line1 ? 26f : -36f;
            d.y = d.startY;
            d.vy = 0f;
            d.hold = Random.Range(0.35f, 0.95f);
            d.baseW = Random.Range(8f, 15f);
            d.baseH = Random.Range(18f, 34f);
            d.life = 0f;
            d.maxLife = Random.Range(1.2f, 2.2f);
            d.delay = delay;
            d.img.enabled = false;
        }

        void UpdateDrips(float dt)
        {
            var rect = ((RectTransform)transform).rect;
            float spanX = Mathf.Max(400f, rect.width * 0.78f);
            for (int i = 0; i < drips.Count; i++)
            {
                var d = drips[i];
                if (d.delay > 0f)
                {
                    d.delay -= dt;
                    drips[i] = d;
                    continue;
                }
                d.life += dt;
                if (d.life >= d.maxLife)
                {
                    if (elapsed < duration - 1.1f)
                        SpawnDrip(ref d, spanX, Random.Range(0.05f, 0.45f));
                    else
                        d.img.enabled = false;
                    drips[i] = d;
                    continue;
                }

                d.img.enabled = alpha > 0.01f;
                float w = d.baseW, h = d.baseH;
                if (d.life < d.hold)
                {
                    // Se forma y se estira colgada de la letra antes de soltarse
                    float p = d.life / d.hold;
                    h = Mathf.Lerp(6f, d.baseH * 1.45f, p);
                    w = Mathf.Lerp(d.baseW * 0.6f, d.baseW, p);
                    d.y = d.startY - p * 10f;
                }
                else
                {
                    // Cae por gravedad
                    d.vy += 320f * dt;
                    d.y -= d.vy * dt;
                    h = d.baseH * (1.2f + Mathf.Min(0.8f, d.vy / 420f));
                    w = d.baseW * 0.85f;
                }

                float dripFade = 1f - Mathf.Clamp01((d.life - d.maxLife * 0.65f) / (d.maxLife * 0.35f));
                d.rt.anchoredPosition = new Vector2(d.x, d.y);
                d.rt.sizeDelta = new Vector2(w, h);
                d.img.color = new Color(1f, 1f, 1f, alpha * dripFade);
                drips[i] = d;
            }
        }
    }
}
