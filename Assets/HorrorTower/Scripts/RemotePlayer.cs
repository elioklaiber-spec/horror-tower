using UnityEngine;

namespace HorrorTower
{
    /// <summary>Ce que les monstres peuvent poursuivre : le joueur local ou un coéquipier distant.</summary>
    public class Target
    {
        public ulong Id;
        public bool Local;
        public Transform Tr;
        public Vector3 Pos, Eye;
        public bool Lit, Alive = true;
        public float Speed;
        public string Name;
    }

    /// <summary>Avatar d'un coéquipier en ligne : silhouette, lampe, pseudo.</summary>
    public class RemotePlayer : MonoBehaviour
    {
        public ulong clientId;
        public string playerName = "Joueur";
        public readonly Target target = new Target();
        Vector3 netPos; float netYaw, netPitch; bool hasNet;
        Transform head, lampPivot;
        Light lamp;
        int item; bool lit;
        float speed; Vector3 lastPos;
        Transform lLeg, rLeg; float phase;
        public bool alive = true;
        public byte hp = 100;

        public static RemotePlayer Create(Transform parent, ulong id, string name, int skin, Mats m, Vector3 pos)
        {
            var go = new GameObject("Joueur_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var rp = go.AddComponent<RemotePlayer>();
            rp.clientId = id; rp.playerName = name;
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 1.8f; col.radius = 0.35f; col.center = new Vector3(0, 0.9f, 0);

            Skins.Build(go.transform, skin, m, out rp.head, out rp.lLeg, out rp.rLeg, out _);
            // la lampe / le pistolet au bout du bras tendu
            rp.lampPivot = Parts.Pivot(rp.head, new Vector3(0.2f, -0.3f, 0.45f));
            Parts.Part(PrimitiveType.Cylinder, rp.lampPivot, Vector3.zero, new Vector3(0.05f, 0.1f, 0.05f), new Vector3(90, 0, 0), m.metal);
            rp.lamp = rp.lampPivot.gameObject.AddComponent<Light>();
            rp.lamp.type = LightType.Spot; rp.lamp.spotAngle = 50f; rp.lamp.innerSpotAngle = 10f;
            rp.lamp.range = 40f; rp.lamp.intensity = 200f; rp.lamp.color = new Color(1f, 0.93f, 0.8f);
            rp.lamp.shadows = LightShadows.Soft;

            rp.target.Id = id; rp.target.Local = false; rp.target.Tr = go.transform; rp.target.Name = name;
            rp.lastPos = pos;
            return rp;
        }

        public void SetNet(Vector3 pos, float yaw, float pitch, int it, bool lightOn, bool isAlive)
        {
            if (!hasNet) { transform.position = pos; hasNet = true; }
            netPos = pos; netYaw = yaw; netPitch = pitch; item = it; lit = lightOn;
            if (alive && !isAlive) { alive = false; transform.rotation = Quaternion.Euler(-85f, netYaw, 0); }
            alive = isAlive;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (alive)
            {
                transform.position = Vector3.Lerp(transform.position, netPos, dt * 12f);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, netYaw, 0), dt * 12f);
                head.localRotation = Quaternion.Euler(netPitch, 0, 0);
            }
            var flat = transform.position - lastPos; flat.y = 0;
            speed = Mathf.Lerp(speed, flat.magnitude / Mathf.Max(dt, 0.0001f), dt * 8f);
            lastPos = transform.position;
            phase += dt * speed * 2.2f;
            float sw = Mathf.Sin(phase) * Mathf.Clamp01(speed / 3f) * 35f;
            lLeg.localRotation = Quaternion.Euler(sw, 0, 0);
            rLeg.localRotation = Quaternion.Euler(-sw, 0, 0);
            lamp.enabled = lit && alive;
            lamp.spotAngle = item == 0 ? 50f : 32f;

            target.Pos = transform.position;
            target.Eye = transform.position + Vector3.up * 1.65f;
            target.Lit = lit;
            target.Speed = speed;
            target.Alive = alive;
        }

        public Vector3 LabelPos => transform.position + Vector3.up * 2.15f;
    }
}
