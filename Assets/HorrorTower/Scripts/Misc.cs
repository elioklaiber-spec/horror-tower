using UnityEngine;
using UnityEngine.Rendering;

namespace HorrorTower
{
    public static class Parts
    {
        public static Transform Pivot(Transform parent, Vector3 pos, string name = "Pivot")
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.gameObject.layer = parent.gameObject.layer;
            return t;
        }

        public static Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool shadows = true)
        {
            var g = GameObject.CreatePrimitive(type);
            Object.Destroy(g.GetComponent<Collider>());
            g.layer = parent.gameObject.layer;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.transform.localRotation = Quaternion.Euler(euler);
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return g.transform;
        }
    }

    /// <summary>Lumière de secours défaillante.</summary>
    public class FlickerLight : MonoBehaviour
    {
        Light l; float baseI, t;
        void Start() { l = GetComponent<Light>(); baseI = l.intensity; }
        void Update()
        {
            t -= Time.deltaTime;
            if (t > 0) return;
            bool off = Random.value < 0.15f;
            l.intensity = off ? 0f : baseI * Random.Range(0.6f, 1.1f);
            t = off ? Random.Range(0.05f, 0.6f) : Random.Range(0.05f, 2f);
        }
    }

    /// <summary>Balise clignotante (lumière + matériau émissif).</summary>
    public class Blinker : MonoBehaviour
    {
        public float period = 1.2f, offset;
        Light l; Renderer r;
        void Start() { l = GetComponentInChildren<Light>(); r = GetComponent<Renderer>(); }
        void Update()
        {
            bool on = Mathf.Repeat(Time.time + offset, period) < period * 0.25f;
            if (l) l.enabled = on;
            if (r) r.enabled = on;
        }
    }

    /// <summary>Tremblement nerveux (tête du screamer).</summary>
    public class Jitter : MonoBehaviour
    {
        Vector3 p0; Quaternion r0;
        void Start() { p0 = transform.localPosition; r0 = transform.localRotation; }
        void Update()
        {
            transform.localPosition = p0 + Random.insideUnitSphere * 0.02f;
            transform.localRotation = r0 * Quaternion.Euler(Random.insideUnitSphere * 9f);
        }
    }

    /// <summary>Trousse de soins (médicaments) : rend 40 PV, ramassée en passant dessus si on est blessé.</summary>
    public class MedkitPickup : MonoBehaviour
    {
        void Update()
        {
            var g = HorrorGame.I;
            if (g == null || g.player == null || g.player.hp >= PlayerController.MaxHp) return;
            if (Vector3.Distance(g.player.transform.position + Vector3.up * 0.5f, transform.position) < 1.4f)
            {
                g.player.Heal(40f);
                g.Show("Médicaments : +40 PV", 2.5f);
                g.player.PlayClick();
                Destroy(gameObject);
            }
        }

        public static void Create(Transform parent, Vector3 pos, Mats m)
        {
            var root = new GameObject("Medicaments").transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0, Random.Range(0, 360f), 0);
            Parts.Part(PrimitiveType.Cube, root, new Vector3(0, 0.1f, 0), new Vector3(0.42f, 0.2f, 0.28f), Vector3.zero, m.medkit);
            Parts.Part(PrimitiveType.Cube, root, new Vector3(0, 0.205f, 0), new Vector3(0.22f, 0.012f, 0.06f), Vector3.zero, m.redLamp, false);
            Parts.Part(PrimitiveType.Cube, root, new Vector3(0, 0.205f, 0), new Vector3(0.06f, 0.012f, 0.22f), Vector3.zero, m.redLamp, false);
            Parts.Part(PrimitiveType.Cube, root, new Vector3(0, 0.22f, 0), new Vector3(0.14f, 0.03f, 0.03f), Vector3.zero, m.black, false); // poignée
            root.gameObject.AddComponent<MedkitPickup>();
        }
    }

    /// <summary>Boîte de munitions ramassée automatiquement.</summary>
    public class AmmoPickup : MonoBehaviour
    {
        void Update()
        {
            var g = HorrorGame.I;
            if (g == null || g.player == null) return;
            if (Vector3.Distance(g.player.transform.position + Vector3.up * 0.5f, transform.position) < 1.4f)
            {
                g.player.spare += 8;
                g.Show("+8 balles");
                g.player.PlayClick();
                Destroy(gameObject);
            }
        }

        public static void Create(Transform parent, Vector3 pos, Mats m)
        {
            var root = new GameObject("Munitions").transform;
            root.SetParent(parent, false);
            root.position = pos;
            Parts.Part(PrimitiveType.Cube, root, new Vector3(0, 0.08f, 0), new Vector3(0.3f, 0.16f, 0.2f), new Vector3(0, Random.Range(0, 360f), 0), m.yellow);
            root.gameObject.AddComponent<AmmoPickup>();
        }
    }
}
