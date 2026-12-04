using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HorrorTower
{
    /// <summary>
    /// De temps en temps le courant revient : tous les néons de l'étage s'allument d'un coup,
    /// grésillent, clignotent… puis tout se rééteint.
    /// </summary>
    public class PowerSurge : MonoBehaviour
    {
        const int MaxLights = 18;      // lumières réelles autour du joueur (performances)
        const float Radius = 38f;

        float nextT, blinkT;
        bool running;
        AudioClip hum, clunk;
        Material tubeOn;

        void Start()
        {
            nextT = Random.Range(45f, 90f);
            blinkT = Random.Range(12f, 30f);
            hum = HumClip();
            clunk = AmbientClips.Bang(42);
            tubeOn = Mats.Emissive("NeonAllume", new Color(0.9f, 0.95f, 1f), new Color(6f, 6.6f, 7f));
        }

        void Update()
        {
            var g = HorrorGame.I;
            if (g == null || g.state != GameState.Playing || running) return;
            // clignotement bref de tous les plafonniers de l'étage, à intervalles aléatoires
            blinkT -= Time.deltaTime;
            if (blinkT <= 0)
            {
                blinkT = Random.Range(15f, 45f);
                int bf = Tower.FloorOf(g.player.transform.position.y);
                if (bf < Tower.Floors) { StartCoroutine(Surge(bf, true)); return; }
            }
            nextT -= Time.deltaTime;
            if (nextT <= 0)
            {
                nextT = Random.Range(70f, 160f);
                int f = Tower.FloorOf(g.player.transform.position.y);
                if (f < Tower.Floors) StartCoroutine(Surge(f, false));
            }
        }

        IEnumerator Surge(int floor, bool quick)
        {
            running = true;
            var g = HorrorGame.I;
            var pp = g.player.transform.position;

            var root = new GameObject("Surtension").transform;
            root.SetParent(g.LevelRoot, false);
            var all = new List<Vector3>(g.tower.lamps[floor]);
            all.Sort((a, b) => (a - pp).sqrMagnitude.CompareTo((b - pp).sqrMagnitude));

            var lights = new List<Light>();
            var tubes = new List<Renderer>();
            foreach (var pos in all)
            {
                if ((pos - pp).magnitude > Radius && tubes.Count > 0) break;
                // tube lumineux (visible de loin, même sans lumière réelle)
                var tube = Parts.Part(PrimitiveType.Cube, root, pos - new Vector3(0, 0.03f, 0), new Vector3(1.1f, 0.04f, 0.12f), Vector3.zero, tubeOn, false);
                tubes.Add(tube.GetComponent<Renderer>());
                if (lights.Count < MaxLights)
                {
                    var l = Parts.Pivot(root, pos - new Vector3(0, 0.25f, 0), "Neon").gameObject.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(0.85f, 0.92f, 1f);
                    l.range = 11f;
                    l.intensity = 0f;
                    l.shadows = lights.Count < 3 ? LightShadows.Soft : LightShadows.None;
                    lights.Add(l);
                }
            }

            var hs = root.gameObject.AddComponent<AudioSource>();
            hs.clip = hum; hs.loop = true; hs.spatialBlend = 0f; hs.volume = 0f; hs.Play();

            void Set(float k)
            {
                foreach (var l in lights) l.intensity = 3.2f * k;
                foreach (var r in tubes) r.enabled = k > 0.05f;
                hs.volume = 0.35f * k;
            }

            void SetRandom()
            {
                for (int i = 0; i < lights.Count; i++) lights[i].intensity = Random.value < 0.6f ? 3.2f * Random.Range(0.4f, 1f) : 0f;
                foreach (var r in tubes) r.enabled = Random.value < 0.6f;
                hs.volume = Random.Range(0.1f, 0.45f);
            }

            if (quick)
            {
                // tous les plafonniers clignotent ensemble quelques fois puis se rééteignent
                int blinks = Random.Range(3, 8);
                g.player.PlayOneShot(g.sBuzz, 0.7f, Random.Range(0.8f, 1.1f));
                for (int b = 0; b < blinks; b++)
                {
                    Set(Random.Range(0.6f, 1f));
                    yield return new WaitForSeconds(Random.Range(0.04f, 0.14f));
                    Set(0f);
                    yield return new WaitForSeconds(Random.Range(0.05f, 0.35f));
                }
                Destroy(root.gameObject);
                running = false;
                yield break;
            }

            // 1. claquement du disjoncteur, tout s'allume d'un coup
            g.player.PlayOneShot(clunk, 0.8f, 1.4f);
            g.player.PlayOneShot(g.sBuzz, 0.9f, 0.8f);
            Set(1f);
            g.Show("…le courant revient ?", 2f);
            yield return new WaitForSeconds(Random.Range(0.8f, 1.6f));

            // 2. grésillements et clignotements
            float t = Random.Range(1.5f, 3f);
            while (t > 0)
            {
                SetRandom();
                float step = Random.Range(0.04f, 0.2f);
                t -= step;
                if (Random.value < 0.25f) g.player.PlayOneShot(g.sBuzz, 0.4f, Random.Range(0.8f, 1.3f));
                yield return new WaitForSeconds(step);
            }

            // 3. un dernier instant stable…
            Set(1f);
            yield return new WaitForSeconds(Random.Range(0.6f, 1.5f));

            // 4. extinction en cascade, des plus loin aux plus proches
            for (int i = lights.Count - 1; i >= 0; i--) { lights[i].intensity = 0f; if (i % 3 == 0) yield return new WaitForSeconds(0.05f); }
            foreach (var r in tubes) r.enabled = false;
            hs.volume = 0f;
            g.player.PlayOneShot(clunk, 0.6f, 0.7f);
            g.Noise(pp, 40f); // le vacarme attire les monstres
            yield return new WaitForSeconds(0.5f);
            Destroy(root.gameObject);
            running = false;
        }

        // Ronflement 50 Hz des néons
        static AudioClip HumClip()
        {
            const int SR = 44100; const float dur = 2f;
            int n = (int)(SR * dur); var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                d[i] = (Mathf.Sin(t * 2 * Mathf.PI * 100f) * 0.5f + Mathf.Sin(t * 2 * Mathf.PI * 200f) * 0.25f + Mathf.Sin(t * 2 * Mathf.PI * 300f) * 0.12f) * 0.5f;
            }
            var c = AudioClip.Create("Bourdonnement", n, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
