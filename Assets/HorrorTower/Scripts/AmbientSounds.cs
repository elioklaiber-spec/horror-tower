using UnityEngine;

namespace HorrorTower
{
    /// <summary>Sons d'ambiance effrayants synthétisés : grincements, coups, chuchotements, etc.</summary>
    public static class AmbientClips
    {
        const int SR = 44100;
        static float Rnd(System.Random r) => (float)(r.NextDouble() * 2 - 1);
        static AudioClip Clip(string n, float[] d) { var c = AudioClip.Create(n, d.Length, 1, SR, false); c.SetData(d, 0); return c; }
        static float Tanh(float x) => (float)System.Math.Tanh(x);

        // Porte / métal qui grince : frottement saccadé à hauteur glissante
        public static AudioClip Creak(int seed)
        {
            var r = new System.Random(seed);
            float dur = 1.5f + (float)r.NextDouble() * 1.5f;
            int n = (int)(SR * dur); var d = new float[n];
            double ph = 0; float f0 = 180 + (float)r.NextDouble() * 200, f1 = f0 * (0.5f + (float)r.NextDouble());
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR, k = t / dur;
                float f = Mathf.Lerp(f0, f1, k) * (1 + 0.15f * Mathf.PerlinNoise(t * 8, seed));
                ph += 2 * System.Math.PI * f / SR;
                float stick = Mathf.PerlinNoise(t * 40f, seed * 3.1f) > 0.45f ? 1f : 0.15f; // stick-slip
                float s = (float)(System.Math.Sin(ph) + 0.5 * System.Math.Sin(ph * 2.01) + 0.3 * System.Math.Sin(ph * 3.03));
                float env = Mathf.Sin(Mathf.PI * k);
                d[i] = Tanh(s * stick * 1.5f) * env * 0.5f;
            }
            return Clip("Grincement", d);
        }

        // Coup sourd lointain + résonance métallique
        public static AudioClip Bang(int seed)
        {
            var r = new System.Random(seed);
            int n = (int)(SR * 2.5f); var d = new float[n]; float lp = 0;
            float metal = 220 + (float)r.NextDouble() * 300;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                lp += (Rnd(r) - lp) * 0.05f;
                float thud = Mathf.Sin(t * 2 * Mathf.PI * (55 - 15 * t)) * Mathf.Exp(-t * 6f);
                float ring = (Mathf.Sin(t * 2 * Mathf.PI * metal) + 0.6f * Mathf.Sin(t * 2 * Mathf.PI * metal * 2.76f)) * Mathf.Exp(-t * 2.2f) * 0.25f;
                d[i] = Tanh((thud + lp * 3f * Mathf.Exp(-t * 10f) + ring) * 1.8f) * 0.8f;
            }
            return Clip("Coup", d);
        }

        // Coups répétés contre une porte
        public static AudioClip Knock(int seed)
        {
            var r = new System.Random(seed);
            int hits = 3 + r.Next(4);
            float gap = 0.25f + (float)r.NextDouble() * 0.35f;
            int n = (int)(SR * (hits * gap + 0.6f)); var d = new float[n];
            for (int h = 0; h < hits; h++)
            {
                int start = (int)(SR * h * gap * (0.9f + 0.2f * (float)r.NextDouble()));
                float amp = 0.6f + 0.4f * (float)r.NextDouble();
                float lp = 0;
                for (int i = 0; i < SR * 0.4f && start + i < n; i++)
                {
                    float t = (float)i / SR;
                    lp += (Rnd(r) - lp) * 0.2f;
                    d[start + i] += (Mathf.Sin(t * 2 * Mathf.PI * 95) * 0.8f + lp * 1.5f) * Mathf.Exp(-t * 22f) * amp;
                }
            }
            for (int i = 0; i < n; i++) d[i] = Tanh(d[i] * 1.5f) * 0.8f;
            return Clip("Frappe", d);
        }

        // Chuchotement : bruit filtré en formants, syllabes irrégulières
        public static AudioClip Whisper(int seed)
        {
            var r = new System.Random(seed);
            float dur = 2f + (float)r.NextDouble() * 2f;
            int n = (int)(SR * dur); var d = new float[n];
            float b1 = 0, b2 = 0, lp = 0, hp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float x = Rnd(r);
                // deux filtres passe-bande grossiers qui bougent (voyelles chuchotées)
                float fA = 0.05f + 0.06f * Mathf.PerlinNoise(t * 3f, seed);
                float fB = 0.15f + 0.1f * Mathf.PerlinNoise(t * 4f, seed + 9);
                b1 += (x - b1) * fA; b2 += (x - b2) * fB;
                float s = (b2 - b1);
                lp += (s - lp) * 0.6f; hp = s - lp * 0.3f;
                float syll = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 2 * Mathf.PI * (3.2f + Mathf.PerlinNoise(t, seed) * 2f))), 2f);
                float env = Mathf.Clamp01(t / 0.2f) * Mathf.Clamp01((dur - t) / 0.4f);
                d[i] = hp * syll * env * 2.2f;
            }
            return Clip("Chuchotement", d);
        }

        // Quelque chose qu'on traîne sur le sol
        public static AudioClip Scrape(int seed)
        {
            var r = new System.Random(seed);
            float dur = 2.5f + (float)r.NextDouble() * 2f;
            int n = (int)(SR * dur); var d = new float[n]; float lp = 0, lp2 = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR, k = t / dur;
                lp += (Rnd(r) - lp) * 0.25f; lp2 += (lp - lp2) * 0.08f;
                float grit = Mathf.PerlinNoise(t * 60f, seed) > 0.55f ? 1.4f : 0.6f;
                float pull = 0.4f + 0.6f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 0.9f)); // tirages successifs
                d[i] = (lp - lp2) * grit * pull * Mathf.Sin(Mathf.PI * k) * 1.6f;
            }
            return Clip("Trainee", d);
        }

        // Respiration rauque, lente
        public static AudioClip Breath(int seed)
        {
            var r = new System.Random(seed);
            float dur = 4f;
            int n = (int)(SR * dur); var d = new float[n]; float b = 0, lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float cyc = Mathf.Repeat(t, 2f);
                float env = cyc < 0.9f ? Mathf.Sin(Mathf.PI * cyc / 0.9f) : (cyc > 1.1f ? Mathf.Sin(Mathf.PI * (cyc - 1.1f) / 0.9f) * 0.7f : 0f);
                b += (Rnd(r) - b) * (cyc < 1f ? 0.12f : 0.07f);
                lp += (b - lp) * 0.3f;
                float rasp = 1f + 0.6f * Mathf.Sin(t * 2 * Mathf.PI * 38f);
                d[i] = (b - lp * 0.5f) * env * rasp * 1.6f;
            }
            return Clip("Respiration", d);
        }

        // Cri humain lointain, étouffé
        public static AudioClip DistantScream(int seed)
        {
            var c = ProcAudio.Scream("CriLointain", 600f + seed * 37 % 200, 1.4f, seed);
            var d = new float[c.samples]; c.GetData(d, 0);
            float lp = 0;
            for (int i = 0; i < d.Length; i++) { lp += (d[i] - lp) * 0.12f; d[i] = lp * 0.9f; }
            return Clip("CriLointain", d);
        }

        // Nappe aiguë dissonante (acouphène) qui boucle sur 8 s
        public static AudioClip Tension()
        {
            const float dur = 8f;
            int n = (int)(SR * dur); var d = new float[n];
            float[] fr = { 1760f, 1866.25f, 2489f, 311.125f, 329.75f }; // intervalles dissonants, cycles entiers sur 8 s
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float s = 0;
                for (int k = 0; k < fr.Length; k++)
                    s += Mathf.Sin(t * 2 * Mathf.PI * fr[k]) * (k < 3 ? 0.08f : 0.25f) * (0.5f + 0.5f * Mathf.Sin(t * 2 * Mathf.PI * (k + 1) / dur));
                d[i] = s * 0.6f;
            }
            return Clip("Tension", d);
        }

        // Vent qui siffle dans la cage d'escalier (boucle 10 s)
        public static AudioClip Wind()
        {
            const float dur = 10f;
            int n = (int)(SR * dur); var d = new float[n];
            var r = new System.Random(77); float b = 0, lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float f = 0.01f + 0.03f * (0.5f + 0.5f * Mathf.Sin(t * 2 * Mathf.PI / dur * 2f));
                b += (Rnd(r) - b) * f; lp += (b - lp) * f;
                float gust = 0.5f + 0.5f * Mathf.Sin(t * 2 * Mathf.PI / dur * 3f + 1f);
                float fade = Mathf.Clamp01(t / 0.6f) * Mathf.Clamp01((dur - t) / 0.6f);
                d[i] = (b - lp) * 6f * gust * Mathf.Lerp(0.7f, 1f, fade);
            }
            return Clip("Vent", d);
        }
    }

    /// <summary>
    /// Joue des sons effrayants au hasard, placés en 3D autour du joueur (derrière un mur, au-dessus,
    /// dans le dos…), plus des nappes de fond qui montent pendant les poursuites.
    /// </summary>
    public class AmbientSounds : MonoBehaviour
    {
        AudioClip[] creaks, bangs, knocks, whispers, scrapes, breaths, screams;
        AudioSource tension, wind;
        float nextT, nextBreathT;
        Transform listener;

        public void Init(Transform cam)
        {
            listener = cam;
            creaks = new[] { AmbientClips.Creak(1), AmbientClips.Creak(2), AmbientClips.Creak(3) };
            bangs = new[] { AmbientClips.Bang(4), AmbientClips.Bang(5) };
            knocks = new[] { AmbientClips.Knock(6), AmbientClips.Knock(7) };
            whispers = new[] { AmbientClips.Whisper(8), AmbientClips.Whisper(9), AmbientClips.Whisper(10) };
            scrapes = new[] { AmbientClips.Scrape(11), AmbientClips.Scrape(12) };
            breaths = new[] { AmbientClips.Breath(13) };
            screams = new[] { AmbientClips.DistantScream(14), AmbientClips.DistantScream(15) };

            tension = Loop(AmbientClips.Tension(), 0f);
            wind = Loop(AmbientClips.Wind(), 0.18f);
            nextT = Random.Range(6f, 12f);
            nextBreathT = Random.Range(60f, 120f);
        }

        AudioSource Loop(AudioClip c, float vol)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = c; s.loop = true; s.volume = vol; s.spatialBlend = 0f; s.Play();
            return s;
        }

        void Play3D(AudioClip c, Vector3 pos, float vol, float pitch, float maxDist = 60f)
        {
            var go = new GameObject("SonAmbiance");
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = c; s.volume = vol; s.pitch = pitch;
            s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 2f; s.maxDistance = maxDist; s.dopplerLevel = 0;
            s.Play();
            Destroy(go, c.length / Mathf.Max(0.1f, pitch) + 0.2f);
        }

        static AudioClip Pick(AudioClip[] a) => a[Random.Range(0, a.Length)];

        void Update()
        {
            var g = HorrorGame.I;
            if (g == null || g.InMenu || listener == null) return;
            float dt = Time.deltaTime;

            // nappes : tension pendant les poursuites, vent plus fort près du toit
            tension.volume = Mathf.MoveTowards(tension.volume, g.AnyChasing ? 0.22f : 0.03f, dt * 0.15f);
            float floor01 = Mathf.Clamp01(listener.position.y / (Tower.Floors * Tower.FloorH));
            wind.volume = Mathf.Lerp(0.12f, 0.4f, floor01);
            wind.pitch = Mathf.Lerp(0.9f, 1.2f, floor01);

            if (g.state != GameState.Playing) return;

            nextT -= dt;
            if (nextT <= 0)
            {
                nextT = Random.Range(7f, 20f);
                var p = listener.position;
                Vector3 Around(float dMin, float dMax, float yOff = 0f)
                {
                    var dir = Random.insideUnitCircle.normalized;
                    float dist = Random.Range(dMin, dMax);
                    return p + new Vector3(dir.x * dist, yOff, dir.y * dist);
                }
                float roll = Random.value;
                if (roll < 0.2f) Play3D(Pick(creaks), Around(6, 20), 0.6f, Random.Range(0.8f, 1.2f));
                else if (roll < 0.33f) Play3D(Pick(bangs), Around(10, 35, Random.value < 0.5f ? 4f : 0f), 0.9f, Random.Range(0.7f, 1.1f), 80f);
                else if (roll < 0.45f) Play3D(Pick(knocks), Around(5, 15), 0.7f, Random.Range(0.85f, 1.1f));
                else if (roll < 0.6f) Play3D(Pick(whispers), p - listener.forward * Random.Range(1.2f, 2.5f) + listener.right * Random.Range(-1f, 1f), 0.45f, Random.Range(0.85f, 1.05f), 12f); // dans votre dos
                else if (roll < 0.75f) Play3D(Pick(scrapes), Around(8, 25, Random.value < 0.4f ? 4f : 0f), 0.6f, Random.Range(0.8f, 1.1f));
                else if (roll < 0.87f) Play3D(Pick(screams), Around(25, 45, Random.Range(-8f, 8f)), 0.5f, Random.Range(0.8f, 1.2f), 90f);
                else Play3D(g.sGroan, Around(10, 25, 4f), 0.5f, Random.Range(0.4f, 0.6f)); // grognement à l'étage du dessus
            }

            // rare : une respiration juste derrière l'oreille
            nextBreathT -= dt;
            if (nextBreathT <= 0)
            {
                nextBreathT = Random.Range(80f, 160f);
                Play3D(breaths[0], listener.position - listener.forward * 0.8f + listener.right * (Random.value < 0.5f ? -0.5f : 0.5f), 0.5f, Random.Range(0.85f, 1f), 6f);
            }
        }
    }
}
