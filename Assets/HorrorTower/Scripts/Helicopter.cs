using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HorrorTower
{
    /// <summary>Hélicoptère d'évacuation posé sur l'héliport du toit.</summary>
    public class Helicopter : MonoBehaviour
    {
        Transform mainRotor, tailRotor, seat;
        AudioSource rotorSrc;
        float rotorSpeed = 90f;
        bool boarded;

        public static Helicopter Create(Tower t, Mats m, Transform parent)
        {
            Vector2Int c; int guard = 0;
            do c = new Vector2Int(Random.Range(1, Tower.N - 1), Random.Range(1, Tower.N - 1));
            while ((Tower.Manhattan(c, t.stair[Tower.Floors - 1]) < 3 || (Mathf.Abs(c.x - 4.5f) < 2f && Mathf.Abs(c.y - 4.5f) < 2f)) && ++guard < 200); // le centre est l'arène du boss
            var pos = Tower.CellCenter(Tower.Floors, c);
            HorrorGame.I.heliCell = c;

            // héliport
            var pad = new GameObject("Heliport").transform;
            pad.SetParent(parent, false); pad.position = pos;
            Parts.Part(PrimitiveType.Cylinder, pad, new Vector3(0, 0.01f, 0), new Vector3(12f, 0.01f, 12f), Vector3.zero, m.helipad);
            Parts.Part(PrimitiveType.Cylinder, pad, new Vector3(0, 0.015f, 0), new Vector3(10.5f, 0.01f, 10.5f), Vector3.zero, m.yellow);
            Parts.Part(PrimitiveType.Cylinder, pad, new Vector3(0, 0.02f, 0), new Vector3(10f, 0.01f, 10f), Vector3.zero, m.helipad);
            Parts.Part(PrimitiveType.Cube, pad, new Vector3(-1.2f, 0.025f, 0), new Vector3(0.6f, 0.01f, 4f), Vector3.zero, m.yellow);
            Parts.Part(PrimitiveType.Cube, pad, new Vector3(1.2f, 0.025f, 0), new Vector3(0.6f, 0.01f, 4f), Vector3.zero, m.yellow);
            Parts.Part(PrimitiveType.Cube, pad, new Vector3(0, 0.025f, 0), new Vector3(2f, 0.01f, 0.6f), Vector3.zero, m.yellow);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var b = Parts.Part(PrimitiveType.Sphere, pad, new Vector3(Mathf.Cos(a) * 6.2f, 0.1f, Mathf.Sin(a) * 6.2f), Vector3.one * 0.18f, Vector3.zero, m.redLamp, false);
                var l = Parts.Pivot(b, new Vector3(0, 1.5f, 0)).gameObject.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1, 0.1f, 0.05f); l.range = 4f; l.intensity = 1.5f;
                var bl = b.gameObject.AddComponent<Blinker>(); bl.period = 1.6f; bl.offset = i * 0.2f;
            }

            // appareil
            var root = new GameObject("Helicoptere").transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0, Random.Range(0, 360f), 0);
            var h = root.gameObject.AddComponent<Helicopter>();
            Parts.Part(PrimitiveType.Capsule, root, new Vector3(0, 1.6f, 0), new Vector3(2.2f, 2.6f, 2.2f), new Vector3(0, 0, 90), m.paint);
            Parts.Part(PrimitiveType.Sphere, root, new Vector3(2.4f, 1.75f, 0), new Vector3(2.1f, 1.8f, 2.0f), Vector3.zero, m.glass);
            Parts.Part(PrimitiveType.Cube, root, new Vector3(0.3f, 1.6f, 1.08f), new Vector3(1.6f, 1.2f, 0.06f), Vector3.zero, m.black); // porte ouverte
            Parts.Part(PrimitiveType.Cylinder, root, new Vector3(-5.2f, 2.1f, 0), new Vector3(0.38f, 3.2f, 0.38f), new Vector3(0, 0, 90), m.paint);
            Parts.Part(PrimitiveType.Cube, root, new Vector3(-8.2f, 2.8f, 0), new Vector3(0.9f, 1.7f, 0.1f), new Vector3(0, 0, -20), m.paint);
            Parts.Part(PrimitiveType.Cube, root, new Vector3(-7.6f, 2.15f, 0), new Vector3(0.5f, 0.06f, 1.6f), Vector3.zero, m.paint);
            Parts.Part(PrimitiveType.Cylinder, root, new Vector3(0, 2.9f, 0), new Vector3(0.25f, 0.3f, 0.25f), Vector3.zero, m.metal);
            Parts.Part(PrimitiveType.Cube, root, new Vector3(-0.3f, 2.75f, 0), new Vector3(2.4f, 0.4f, 1.1f), Vector3.zero, m.paint); // capot moteur
            foreach (float sz in new[] { -1.1f, 1.1f })
            {
                Parts.Part(PrimitiveType.Cylinder, root, new Vector3(0, 0.08f, sz), new Vector3(0.09f, 2.3f, 0.09f), new Vector3(0, 0, 90), m.metal);
                Parts.Part(PrimitiveType.Cube, root, new Vector3(1f, 0.45f, sz * 0.9f), new Vector3(0.08f, 0.8f, 0.08f), new Vector3(sz * 15, 0, 0), m.metal);
                Parts.Part(PrimitiveType.Cube, root, new Vector3(-1f, 0.45f, sz * 0.9f), new Vector3(0.08f, 0.8f, 0.08f), new Vector3(sz * 15, 0, 0), m.metal);
            }
            h.mainRotor = Parts.Pivot(root, new Vector3(0, 3.2f, 0), "RotorPrincipal");
            for (int i = 0; i < 4; i++)
            {
                var bp = Parts.Pivot(h.mainRotor, Vector3.zero);
                bp.localRotation = Quaternion.Euler(0, i * 90f, 0);
                Parts.Part(PrimitiveType.Cube, bp, new Vector3(2.9f, 0, 0), new Vector3(5.6f, 0.04f, 0.28f), new Vector3(4, 0, 0), m.black);
            }
            h.tailRotor = Parts.Pivot(root, new Vector3(-8.4f, 2.8f, 0.15f), "RotorAnticouple");
            Parts.Part(PrimitiveType.Cube, h.tailRotor, Vector3.zero, new Vector3(0.12f, 1.5f, 0.03f), Vector3.zero, m.black);
            Parts.Part(PrimitiveType.Cube, h.tailRotor, Vector3.zero, new Vector3(1.5f, 0.12f, 0.03f), Vector3.zero, m.black);

            // feux anticollision
            var beacon = Parts.Part(PrimitiveType.Sphere, root, new Vector3(-1.2f, 3.0f, 0), Vector3.one * 0.15f, Vector3.zero, m.redLamp, false);
            var bl2 = Parts.Pivot(beacon, Vector3.up * 2f).gameObject.AddComponent<Light>();
            bl2.type = LightType.Point; bl2.color = Color.red; bl2.range = 9f; bl2.intensity = 4f;
            beacon.gameObject.AddComponent<Blinker>().period = 1.1f;
            // lueur du tableau de bord
            var dash = Parts.Pivot(root, new Vector3(2.6f, 1.5f, 0)).gameObject.AddComponent<Light>();
            dash.type = LightType.Point; dash.color = new Color(0.2f, 1f, 0.5f); dash.range = 2.5f; dash.intensity = 0.8f;

            var col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0.2f, 1.6f, 0); col.size = new Vector3(5.5f, 2.4f, 2.2f);

            h.seat = Parts.Pivot(root, new Vector3(1.4f, 1.0f, 0.35f), "Siege");
            h.seat.localRotation = Quaternion.Euler(0, 90f, 0);

            h.rotorSrc = root.gameObject.AddComponent<AudioSource>();
            h.rotorSrc.clip = HorrorGame.I.sRotor; h.rotorSrc.loop = true; h.rotorSrc.spatialBlend = 1f;
            h.rotorSrc.minDistance = 4f; h.rotorSrc.maxDistance = 70f; h.rotorSrc.rolloffMode = AudioRolloffMode.Linear;
            h.rotorSrc.volume = 0.5f; h.rotorSrc.pitch = 0.6f; h.rotorSrc.Play();
            return h;
        }

        void Update()
        {
            mainRotor.Rotate(0, rotorSpeed * Time.deltaTime, 0, Space.Self);
            tailRotor.Rotate(0, 0, rotorSpeed * 3f * Time.deltaTime, Space.Self);
            var g = HorrorGame.I;
            if (boarded || g.state != GameState.Playing || g.player == null) return;
            var p = g.player.transform.position;
            if (Tower.FloorOf(p.y) == Tower.Floors && Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(transform.position.x, 0, transform.position.z)) < 6.5f)
            {
                g.prompt = "[E] Monter dans l'hélicoptère";
                if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) { if (g.Online) NetSession.I.SendEscape(); else StartCoroutine(Escape(true)); }
            }
        }

        /// <summary>En ligne : quelqu'un a pris l'hélicoptère. Les survivants proches montent à bord.</summary>
        public void NetEscape(bool iBoarded)
        {
            if (boarded) return;
            var g = HorrorGame.I;
            var p = g.player.transform.position;
            bool near = Tower.FloorOf(p.y) == Tower.Floors && Vector3.Distance(p, transform.position) < 14f;
            bool aboard = (iBoarded || near) && (g.state == GameState.Playing || g.state == GameState.Paused);
            if (!aboard) g.Show("L'hélicoptère décolle ! Votre équipe s'échappe…", 4f);
            StartCoroutine(Escape(aboard));
        }

        IEnumerator Escape(bool aboard)
        {
            boarded = true;
            var g = HorrorGame.I;
            var pl = g.player;
            if (aboard)
            {
            g.state = GameState.Escaping;
            pl.Freeze();
            pl.transform.SetParent(seat, false);
            pl.transform.localPosition = new Vector3(0, -0.8f, 0);
            pl.transform.localRotation = Quaternion.identity;
            pl.LookAtPoint(seat.position + seat.forward * 10f + Vector3.up * 2f);
            }
            g.Show("Décollage !", 3f);
            float t = 0;
            while (t < 9f)
            {
                t += Time.deltaTime;
                rotorSpeed = Mathf.Lerp(rotorSpeed, 1600f, Time.deltaTime * 0.8f);
                rotorSrc.pitch = Mathf.Lerp(0.6f, 1.3f, Mathf.Clamp01(t / 3f));
                rotorSrc.volume = 1f;
                if (t > 2.5f)
                {
                    float up = (t - 2.5f);
                    transform.position += (Vector3.up * (1.5f + up * 1.5f) + transform.right * up * 0.8f) * Time.deltaTime;
                    transform.rotation *= Quaternion.Euler(0, 0, -2f * Time.deltaTime);
                }
                if (aboard) pl.Shake(0.15f);
                yield return null;
            }
            if (aboard || g.state != GameState.Dead) g.Win();
        }
    }
}
