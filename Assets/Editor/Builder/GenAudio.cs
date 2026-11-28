using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BocaDelValle.EditorTools
{
    /// <summary>
    /// Música y efectos de sonido sintetizados por código (propios, sin licencias de terceros).
    /// Se escriben como WAV PCM de 16 bits.
    /// </summary>
    public static class GenAudio
    {
        public const string Dir = "Assets/Art/Generated/Audio";
        const int SR = 22050;
        static System.Random rng = new System.Random(7);

        static float Noise() => (float)(rng.NextDouble() * 2 - 1);
        static float Midi(float note) => 440f * Mathf.Pow(2f, (note - 69f) / 12f);

        static void WriteWav(string name, float[] data)
        {
            Directory.CreateDirectory(Dir);
            float peak = 0.0001f;
            foreach (var s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
            float gain = peak > 0.95f ? 0.95f / peak : 1f;
            using (var fs = new FileStream(Path.Combine(Dir, name + ".wav"), FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int bytes = data.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes);
                w.Write(new[] { 'W', 'A', 'V', 'E' }); w.Write(new[] { 'f', 'm', 't', ' ' });
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(SR); w.Write(SR * 2); w.Write((short)2); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
                foreach (var s in data) w.Write((short)Mathf.Clamp(s * gain * 32767f, -32768f, 32767f));
            }
        }

        // ------------------------------------------------------------------ instrumentos (escriben con índice circular -> loop perfecto)

        static void AddPluck(float[] buf, float start, float freq, float dur, float vol)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt(SR / freq));
            var ring = new float[n];
            for (int i = 0; i < n; i++) ring[i] = Noise();
            int s0 = Mathf.RoundToInt(start * SR), len = Mathf.RoundToInt(dur * SR);
            int p = 0;
            for (int i = 0; i < len; i++)
            {
                int nx = (p + 1) % n;
                float v = ring[p];
                ring[p] = (ring[p] + ring[nx]) * 0.5f * 0.996f;
                p = nx;
                float env = Mathf.Clamp01(1f - i / (float)len);
                buf[(s0 + i) % buf.Length] += v * vol * env;
            }
        }

        static void AddTone(float[] buf, float start, float freq, float dur, float vol, float attack = 0.01f, float harmonics = 0.3f, float vibrato = 0f)
        {
            int s0 = Mathf.RoundToInt(start * SR), len = Mathf.RoundToInt(dur * SR);
            float ph = 0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float f = freq * (1f + vibrato * Mathf.Sin(t * 2 * Mathf.PI * 5f));
                ph += f / SR;
                float env = Mathf.Min(1f, t / attack) * Mathf.Exp(-3f * t / dur) * Mathf.Clamp01((dur - t) / 0.05f);
                float s = Mathf.Sin(ph * 2 * Mathf.PI) + harmonics * Mathf.Sin(ph * 4 * Mathf.PI) + harmonics * 0.4f * Mathf.Sin(ph * 6 * Mathf.PI);
                buf[(s0 + i) % buf.Length] += s * env * vol;
            }
        }

        static void AddPad(float[] buf, float start, float[] freqs, float dur, float vol)
        {
            int s0 = Mathf.RoundToInt(start * SR), len = Mathf.RoundToInt(dur * SR);
            var ph = new float[freqs.Length * 2];
            float lp = 0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float env = Mathf.Clamp01(t / 0.6f) * Mathf.Clamp01((dur - t) / 0.8f);
                float s = 0;
                for (int k = 0; k < freqs.Length; k++)
                    for (int d = 0; d < 2; d++)
                    {
                        int j = k * 2 + d;
                        ph[j] += freqs[k] * (d == 0 ? 0.997f : 1.003f) / SR;
                        s += (ph[j] % 1f) * 2f - 1f; // diente de sierra
                    }
                lp += (s - lp) * 0.04f; // filtro paso bajo suave
                buf[(s0 + i) % buf.Length] += lp * env * vol;
            }
        }

        // ------------------------------------------------------------------ música

        static float[] DayMusic()
        {
            float bpm = 96f, beat = 60f / bpm;
            int bars = 16;
            var buf = new float[Mathf.RoundToInt(bars * 4 * beat * SR)];
            int[][] chords = { new[] { 60, 64, 67 }, new[] { 55, 59, 62 }, new[] { 57, 60, 64 }, new[] { 53, 57, 60 } }; // C G Am F
            int[] pent = { 72, 74, 76, 79, 81, 84 };
            var mel = new System.Random(3);
            for (int bar = 0; bar < bars; bar++)
            {
                var ch = chords[bar % 4];
                float t0 = bar * 4 * beat;
                AddPad(buf, t0, new[] { Midi(ch[0]), Midi(ch[1]), Midi(ch[2]) }, 4 * beat, 0.035f);
                AddTone(buf, t0, Midi(ch[0] - 24), beat * 1.8f, 0.28f, 0.01f, 0.2f);
                AddTone(buf, t0 + 2 * beat, Midi(ch[0] - 24 + 7), beat * 1.8f, 0.22f, 0.01f, 0.2f);
                for (int e = 0; e < 8; e++)
                {
                    int note = ch[e % 3] + (e >= 4 ? 12 : 0);
                    AddPluck(buf, t0 + e * beat * 0.5f, Midi(note), beat * 1.5f, 0.16f);
                }
                if (bar >= 4 && bar % 2 == 0)
                    for (int m = 0; m < 4; m++)
                        if (mel.NextDouble() > 0.25)
                            AddTone(buf, t0 + m * beat * (mel.NextDouble() > 0.5 ? 1f : 0.5f) * 2f, Midi(pent[mel.Next(pent.Length)]), beat * 0.9f, 0.09f, 0.02f, 0.15f, 0.004f);
            }
            return buf;
        }

        static float[] NightMusic()
        {
            float beat = 1f;
            int bars = 8;
            var buf = new float[Mathf.RoundToInt(bars * 4 * beat * SR)];
            int[][] chords = { new[] { 57, 60, 64 }, new[] { 52, 55, 59 }, new[] { 53, 57, 60 }, new[] { 52, 56, 59 } }; // Am Em F E
            var mel = new System.Random(9);
            for (int bar = 0; bar < bars; bar++)
            {
                var ch = chords[bar % 4];
                float t0 = bar * 4 * beat;
                AddPad(buf, t0, new[] { Midi(ch[0] - 12), Midi(ch[1] - 12), Midi(ch[2]) }, 4 * beat + 0.5f, 0.05f);
                AddTone(buf, t0, Midi(ch[0] - 24), 4 * beat, 0.18f, 0.3f, 0.1f);
                for (int k = 0; k < 2; k++)
                    if (mel.NextDouble() > 0.35)
                        AddTone(buf, t0 + (k * 2 + (float)mel.NextDouble()) * beat, Midi(ch[mel.Next(3)] + 12 + (mel.NextDouble() > 0.6 ? 12 : 0)), 3f, 0.07f, 0.005f, 0.5f);
            }
            return buf;
        }

        // ------------------------------------------------------------------ efectos

        static float[] Make(float seconds) => new float[Mathf.RoundToInt(seconds * SR)];

        static float[] Sweep(float seconds, float f0, float f1, float vol, float noiseAmt = 0f, float harmonics = 0f)
        {
            var b = Make(seconds);
            float ph = 0, lp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float f = Mathf.Lerp(f0, f1, t);
                ph += f / SR;
                float env = Mathf.Min(1f, t * 30f) * (1f - t);
                lp += (Noise() - lp) * 0.2f;
                b[i] = (Mathf.Sin(ph * 2 * Mathf.PI) + harmonics * Mathf.Sign(Mathf.Sin(ph * 2 * Mathf.PI)) + lp * noiseAmt) * env * vol;
            }
            return b;
        }

        static float[] Notes(float[] midi, float step, float noteDur, float vol, float harmonics = 0.3f)
        {
            var b = Make(step * midi.Length + noteDur);
            for (int i = 0; i < midi.Length; i++) AddToneLinear(b, i * step, Midi(midi[i]), noteDur, vol, harmonics);
            return b;
        }

        static void AddToneLinear(float[] b, float start, float f, float dur, float vol, float harmonics)
        {
            int s0 = Mathf.RoundToInt(start * SR), len = Mathf.RoundToInt(dur * SR);
            for (int i = 0; i < len && s0 + i < b.Length; i++)
            {
                float t = i / (float)SR;
                float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-4f * t / dur);
                b[s0 + i] += (Mathf.Sin(t * f * 2 * Mathf.PI) + harmonics * Mathf.Sin(t * f * 4 * Mathf.PI)) * env * vol;
            }
        }

        static float[] NoiseBurst(float seconds, float smooth, float vol, float decay)
        {
            var b = Make(seconds);
            float lp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                lp += (Noise() - lp) * smooth;
                b[i] = lp * Mathf.Exp(-decay * t) * Mathf.Min(1f, t * 200f) * vol;
            }
            return b;
        }

        static float[] Mix(params float[][] parts)
        {
            int n = 0;
            foreach (var p in parts) n = Mathf.Max(n, p.Length);
            var b = new float[n];
            foreach (var p in parts) for (int i = 0; i < p.Length; i++) b[i] += p[i];
            return b;
        }

        static float[] Whoosh(float seconds, float vol)
        {
            var b = Make(seconds);
            float lp = 0, bp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float cutoff = Mathf.Lerp(0.02f, 0.25f, Mathf.Sin(t * Mathf.PI));
                lp += (Noise() - lp) * cutoff;
                bp += (lp - bp) * 0.5f;
                b[i] = (lp - bp) * Mathf.Sin(t * Mathf.PI) * vol * 3f;
            }
            return b;
        }

        /// <summary>
        /// Burbuja / gota: seno puro cuyo tono cae (o sube) de forma exponencial, con un ataque suave
        /// y un final redondeado. Suena a "blup" amable en vez de ruido.
        /// </summary>
        static float[] Bloop(float seconds, float f0, float f1, float vol, float delay = 0f)
        {
            int d = Mathf.RoundToInt(delay * SR);
            var b = new float[Mathf.RoundToInt(seconds * SR) + d];
            float ph = 0;
            int len = b.Length - d;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float f = f0 * Mathf.Pow(f1 / f0, t);
                ph += f / SR;
                float env = Mathf.Min(1f, t * 25f) * Mathf.Pow(1f - t, 1.6f);
                b[d + i] = (Mathf.Sin(ph * 2 * Mathf.PI) + 0.12f * Mathf.Sin(ph * 4 * Mathf.PI)) * env * vol;
            }
            return b;
        }

        static float[] VacuumLoop()
        {
            var b = Make(2f);
            float lp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                lp += (Noise() - lp) * 0.15f;
                b[i] = lp * 0.5f + 0.25f * Mathf.Sin(t * 2 * Mathf.PI * 120f) + 0.1f * Mathf.Sin(t * 2 * Mathf.PI * 240f);
            }
            int fade = SR / 10; // cruce suave al final para que el loop no haga "click"
            for (int i = 0; i < fade; i++)
            {
                float a = i / (float)fade;
                b[b.Length - fade + i] = Mathf.Lerp(b[b.Length - fade + i], b[i], a);
            }
            return b;
        }

        public static void GenerateAll()
        {
            WriteWav("Music_Day", DayMusic());
            WriteWav("Music_Night", NightMusic());
            // Tragar: dos burbujas cortas que bajan ("glu-up"), sin ruido
            WriteWav("Sfx_Gulp", Mix(Bloop(0.2f, 520f, 190f, 0.55f), Bloop(0.16f, 380f, 150f, 0.4f, 0.08f)));
            // Salto: un "hop" corto que sube, suave
            WriteWav("Sfx_Jump", Mix(Bloop(0.13f, 300f, 560f, 0.32f), Bloop(0.09f, 600f, 820f, 0.08f, 0.02f)));
            WriteWav("Sfx_Coin", Notes(new[] { 83f, 88f }, 0.08f, 0.35f, 0.4f, 0.5f));
            WriteWav("Sfx_Pickup", Sweep(0.09f, 500f, 900f, 0.5f));
            WriteWav("Sfx_Throw", Whoosh(0.35f, 0.7f));
            WriteWav("Sfx_Buy", Notes(new[] { 72f, 76f, 79f, 84f }, 0.07f, 0.4f, 0.35f, 0.4f));
            WriteWav("Sfx_WallBreak", Mix(NoiseBurst(1.4f, 0.08f, 1.2f, 3f), Sweep(0.6f, 80f, 35f, 0.8f), NoiseBurst(0.8f, 0.6f, 0.25f, 6f)));
            WriteWav("Sfx_VacuumPop", Sweep(0.07f, 420f, 200f, 0.6f));
            WriteWav("Sfx_Shoot", Mix(Sweep(0.12f, 160f, 60f, 0.7f), Whoosh(0.25f, 0.5f)));
            WriteWav("Sfx_Sleep", Notes(new[] { 79f, 76f, 72f }, 0.35f, 1.2f, 0.3f, 0.2f));
            WriteWav("Sfx_Defeat", Notes(new[] { 64f, 63f, 62f, 57f }, 0.4f, 1.0f, 0.35f, 0.6f));
            WriteWav("Sfx_Victory", Mix(Notes(new[] { 72f, 76f, 79f, 84f }, 0.14f, 0.7f, 0.35f, 0.4f), Notes(new[] { 84f, 88f, 91f }, 0f, 1.6f, 0.2f, 0.3f)));
            WriteWav("Sfx_Error", Sweep(0.18f, 150f, 130f, 0.35f, 0f, 0.8f));
            WriteWav("Sfx_Spit", Mix(Sweep(0.16f, 200f, 520f, 0.5f, 0.6f), NoiseBurst(0.1f, 0.3f, 0.4f, 30f)));
            WriteWav("Sfx_Night", Notes(new[] { 45f, 52f, 57f }, 0.5f, 2.5f, 0.35f, 0.6f));
            WriteWav("Sfx_Morning", Notes(new[] { 72f, 74f, 79f, 84f, 86f }, 0.1f, 0.6f, 0.3f, 0.3f));
            WriteWav("Sfx_Click", Sweep(0.035f, 1200f, 900f, 0.35f));
            WriteWav("Sfx_VacuumLoop", VacuumLoop());
            AssetDatabase.Refresh();
        }

        public static readonly string[] SfxOrder = { "Gulp", "Coin", "Pickup", "Throw", "Buy", "WallBreak", "VacuumPop", "Shoot", "Sleep", "Defeat", "Victory", "Error", "Spit", "Night", "Morning", "Click", "Jump" };

        public static AudioClip Load(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/{name}.wav");

        public static void ConfigureImporters()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Dir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (AudioImporter)AssetImporter.GetAtPath(path);
                var s = imp.defaultSampleSettings;
                bool music = path.Contains("Music_");
                s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
            }
        }
    }
}
