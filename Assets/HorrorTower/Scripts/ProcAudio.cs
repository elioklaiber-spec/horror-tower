using UnityEngine;

namespace HorrorTower
{
    /// <summary>Sons synthétisés à l'exécution (aucun fichier audio requis).</summary>
    public static class ProcAudio
    {
        const int SR = 44100;

        static AudioClip Clip(string name, float[] d, bool loop = false)
        {
            var c = AudioClip.Create(name, d.Length, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }

        static float Tanh(float x) => (float)System.Math.Tanh(x);

        public static AudioClip Scream(string name, float baseF, float dur, int seed)
        {
            int n = (int)(SR * dur);
            var d = new float[n];
            var r = new System.Random(seed);
            double ph = 0; float lp = 0, bp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR, k = t / dur;
                float sweep = baseF * (1f + 1.3f * Mathf.Sin(Mathf.Min(k * 3f, 1f) * Mathf.PI * 0.5f) - 0.5f * k);
                float vib = 1f + 0.07f * Mathf.Sin(t * 2 * Mathf.PI * 9f) + 0.04f * (float)(r.NextDouble() * 2 - 1);
                ph += 2 * System.Math.PI * sweep * vib / SR;
                float s = 0;
                for (int h = 1; h <= 9; h++) s += (float)System.Math.Sin(ph * h) / h * (h % 2 == 0 ? 0.8f : 1f);
                float noise = (float)(r.NextDouble() * 2 - 1);
                lp += (noise - lp) * 0.35f; bp += (lp - bp) * 0.1f;
                s = s * 0.55f + (lp - bp) * 0.9f;
                float env = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((dur - t) / 0.35f);
                d[i] = Tanh(s * 3f) * env * 0.9f;
            }
            return Clip(name, d);
        }

        public static AudioClip Gunshot()
        {
            int n = (int)(SR * 0.9f);
            var d = new float[n];
            var r = new System.Random(4);
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float noise = (float)(r.NextDouble() * 2 - 1);
                lp += (noise - lp) * Mathf.Lerp(0.9f, 0.05f, Mathf.Clamp01(t * 6));
                float crack = noise * Mathf.Exp(-t * 60f);
                float body = lp * Mathf.Exp(-t * 7f) * 1.6f;
                float thump = Mathf.Sin(t * 2 * Mathf.PI * (70f - 30f * t)) * Mathf.Exp(-t * 14f);
                d[i] = Tanh((crack + body + thump) * 2.2f) * 0.95f;
            }
            return Clip("Tir", d);
        }

        public static AudioClip Step()
        {
            int n = (int)(SR * 0.18f);
            var d = new float[n];
            var r = new System.Random(7);
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                lp += ((float)(r.NextDouble() * 2 - 1) - lp) * 0.12f;
                d[i] = (lp * 2.5f + Mathf.Sin(t * 2 * Mathf.PI * 90) * 0.3f) * Mathf.Exp(-t * 28f);
            }
            return Clip("Pas", d);
        }

        public static AudioClip Click()
        {
            int n = (int)(SR * 0.06f);
            var d = new float[n];
            var r = new System.Random(9);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                d[i] = ((float)(r.NextDouble() * 2 - 1) * 0.6f + Mathf.Sin(t * 2 * Mathf.PI * 2400) * 0.4f) * Mathf.Exp(-t * 120f);
            }
            return Clip("Clic", d);
        }

        public static AudioClip Buzz()
        {
            int n = (int)(SR * 0.6f);
            var d = new float[n];
            var r = new System.Random(11);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float sq = Mathf.Sign(Mathf.Sin(t * 2 * Mathf.PI * 100f)) * 0.15f;
                float crackle = r.NextDouble() < 0.004 ? (float)(r.NextDouble() * 2 - 1) : 0f;
                d[i] = (sq + crackle) * (0.5f + 0.5f * Mathf.PerlinNoise(t * 20f, 0.3f));
            }
            return Clip("Gresillement", d);
        }

        /// <summary>Nappe d'ambiance grave qui boucle sans coupure (12 s).</summary>
        public static AudioClip Drone()
        {
            const float dur = 12f;
            int n = (int)(SR * dur);
            var d = new float[n];
            var r = new System.Random(13);
            float lp = 0, lp2 = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float lfo = 0.5f + 0.5f * Mathf.Sin(t * 2 * Mathf.PI / dur);
                float s = Mathf.Sin(t * 2 * Mathf.PI * 41f) * 0.35f
                        + Mathf.Sin(t * 2 * Mathf.PI * 55f) * 0.25f * lfo
                        + Mathf.Sin(t * 2 * Mathf.PI * 61.5f) * 0.2f * (1 - lfo);
                lp += ((float)(r.NextDouble() * 2 - 1) - lp) * 0.02f;
                lp2 += (lp - lp2) * 0.05f;
                s += lp2 * 3f;
                float fade = Mathf.Clamp01(t / 0.5f) * Mathf.Clamp01((dur - t) / 0.5f);
                d[i] = s * Mathf.Lerp(0.85f, 1f, fade) * 0.5f;
            }
            return Clip("Ambiance", d, true);
        }

        public static AudioClip Rotor()
        {
            const float dur = 2f;
            int n = (int)(SR * dur);
            var d = new float[n];
            var r = new System.Random(17);
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                lp += ((float)(r.NextDouble() * 2 - 1) - lp) * 0.08f;
                float chop = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 2 * Mathf.PI * 12f), 4f);
                d[i] = (lp * 2.5f * (0.3f + chop) + Mathf.Sin(t * 2 * Mathf.PI * 48f) * 0.2f) * 0.6f;
            }
            return Clip("Rotor", d, true);
        }

        public static AudioClip Heartbeat()
        {
            const float dur = 0.8f;
            int n = (int)(SR * dur);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float b1 = Mathf.Sin(t * 2 * Mathf.PI * 50f) * Mathf.Exp(-t * 30f);
                float t2 = t - 0.22f;
                float b2 = t2 > 0 ? Mathf.Sin(t2 * 2 * Mathf.PI * 45f) * Mathf.Exp(-t2 * 30f) * 0.7f : 0f;
                d[i] = (b1 + b2) * 0.9f;
            }
            return Clip("Coeur", d, true);
        }
    }
}
