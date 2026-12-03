using UnityEngine;

namespace HorrorTower
{
    /// <summary>
    /// Tenues des joueurs, construites avec des tissus procéduraux (trame, usure, camouflage,
    /// bandes réfléchissantes…). Visibles par les coéquipiers et sur la manche en vue subjective.
    /// </summary>
    public static class Skins
    {
        public static readonly string[] Names =
        {
            "Civil", "Agent de sécurité", "Pompier", "Militaire", "Ouvrier de chantier", "Médecin urgentiste"
        };
        public static int Count => Names.Length;

        static Material[] torso, legs, extra;
        static Material boots, reflect, skinTone, skinTone2, hair, camoTex;

        // --------- tissus ---------
        static float Hash(int x, int y) { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return (h & 0xFFFF) / 65535f; }

        static Texture2D Fabric(Color baseC, float weave, float wear, int seed, bool camo = false)
        {
            const int S = 128;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color[S * S];
            Color[] camoCols = { new Color(0.27f, 0.3f, 0.18f), new Color(0.38f, 0.34f, 0.22f), new Color(0.16f, 0.18f, 0.12f), new Color(0.3f, 0.25f, 0.16f) };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    var c = baseC;
                    if (camo)
                    {
                        float n1 = Mathf.PerlinNoise(u * 5f + seed, v * 5f), n2 = Mathf.PerlinNoise(u * 7f + 30, v * 7f + seed);
                        int k = n1 > 0.55f ? 0 : n2 > 0.55f ? 1 : n1 < 0.38f ? 2 : 3;
                        c = camoCols[k];
                    }
                    // trame du tissu (fils croisés)
                    float wv = ((x % 4 < 2) ^ (y % 4 < 2) ? 1f : 0.9f) * (0.95f + 0.05f * Hash(x, y + seed));
                    c *= Mathf.Lerp(1f, wv, weave);
                    // usure / taches de saleté
                    float dirt = Mathf.PerlinNoise(u * 3f + seed * 1.7f, v * 3f + 11f);
                    c *= Mathf.Lerp(1f, Mathf.Lerp(0.6f, 1.05f, dirt), wear);
                    c.a = 1f;
                    px[y * S + x] = c;
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static Material Cloth(string name, Color c, float weave = 0.5f, float wear = 0.5f, int seed = 1, float smooth = 0.15f, bool camo = false)
        {
            var m = Mats.Lit(name, Color.white, smooth, Fabric(c, weave, wear, seed, camo));
            m.SetTextureScale("_BaseMap", new Vector2(3, 3));
            return m;
        }

        static void Init()
        {
            if (torso != null) return;
            boots = Mats.Lit("Bottes", new Color(0.06f, 0.05f, 0.045f), 0.45f);
            reflect = Mats.Emissive("Reflechissant", new Color(0.75f, 0.78f, 0.75f), new Color(0.05f, 0.05f, 0.05f));
            reflect.SetFloat("_Smoothness", 0.85f);
            reflect.SetFloat("_Metallic", 0.6f);
            skinTone = Mats.Lit("PeauHumaine", new Color(0.62f, 0.47f, 0.38f), 0.35f);
            skinTone2 = Mats.Lit("PeauHumaine2", new Color(0.36f, 0.25f, 0.18f), 0.35f);
            hair = Mats.Lit("Cheveux", new Color(0.05f, 0.04f, 0.03f), 0.3f);
            torso = new[]
            {
                Cloth("Sweat", new Color(0.32f, 0.33f, 0.35f), 0.6f, 0.5f, 3),                // civil
                Cloth("ChemiseSecu", new Color(0.08f, 0.1f, 0.2f), 0.4f, 0.3f, 5),             // sécurité
                Cloth("VestePompier", new Color(0.5f, 0.42f, 0.25f), 0.5f, 0.7f, 7),           // pompier
                Cloth("VesteCamo", Color.white, 0.4f, 0.45f, 9, 0.12f, true),                  // militaire
                Cloth("ChemiseOuvrier", new Color(0.3f, 0.3f, 0.28f), 0.5f, 0.75f, 11),        // ouvrier
                Cloth("Blouse", new Color(0.88f, 0.9f, 0.9f), 0.3f, 0.25f, 13, 0.25f),         // médecin
            };
            legs = new[]
            {
                Cloth("Jean", new Color(0.13f, 0.17f, 0.3f), 0.8f, 0.6f, 4),
                Cloth("PantalonNoir", new Color(0.05f, 0.05f, 0.06f), 0.4f, 0.3f, 6),
                Cloth("PantalonPompier", new Color(0.48f, 0.4f, 0.24f), 0.5f, 0.7f, 8),
                Cloth("PantalonCamo", Color.white, 0.4f, 0.45f, 10, 0.12f, true),
                Cloth("JeanUse", new Color(0.18f, 0.22f, 0.32f), 0.8f, 0.9f, 12),
                Cloth("PantalonBlocBleu", new Color(0.32f, 0.5f, 0.62f), 0.3f, 0.3f, 14),
            };
            extra = new[]
            {
                Mats.Lit("Baskets", new Color(0.75f, 0.75f, 0.72f), 0.3f),
                Mats.Lit("Casquette", new Color(0.05f, 0.06f, 0.12f), 0.3f),
                Mats.Lit("CasquePompier", new Color(0.75f, 0.6f, 0.08f), 0.75f),
                Cloth("GiletTactique", new Color(0.2f, 0.22f, 0.14f), 0.7f, 0.5f, 15),
                Mats.Emissive("GiletOrange", new Color(1f, 0.38f, 0.02f), new Color(0.25f, 0.08f, 0f)),
                Cloth("TuniqueBleue", new Color(0.32f, 0.5f, 0.62f), 0.3f, 0.3f, 16),
            };
        }

        public static Material TorsoMat(int skin) { Init(); return torso[Mathf.Clamp(skin, 0, Count - 1)]; }

        /// <summary>Construit un personnage complet (pieds à l'origine).</summary>
        public static void Build(Transform root, int skin, Mats m, out Transform head, out Transform lLeg, out Transform rLeg, out Transform rArm)
        {
            Init();
            skin = Mathf.Clamp(skin, 0, Count - 1);
            var T = torso[skin]; var L = legs[skin]; var X = extra[skin];
            var face = skin == 3 || skin == 1 ? skinTone2 : skinTone;

            // jambes
            lLeg = Parts.Pivot(root, new Vector3(-0.11f, 0.88f, 0));
            rLeg = Parts.Pivot(root, new Vector3(0.11f, 0.88f, 0));
            foreach (var leg in new[] { lLeg, rLeg })
            {
                Parts.Part(PrimitiveType.Capsule, leg, new Vector3(0, -0.42f, 0), new Vector3(0.16f, 0.42f, 0.17f), Vector3.zero, L);
                var shoe = skin == 0 ? X : boots;
                Parts.Part(PrimitiveType.Cube, leg, new Vector3(0, -0.84f, 0.05f), new Vector3(0.13f, 0.09f, 0.28f), Vector3.zero, shoe);
                if (skin == 2) Parts.Part(PrimitiveType.Cylinder, leg, new Vector3(0, -0.55f, 0), new Vector3(0.175f, 0.025f, 0.175f), Vector3.zero, reflect);
            }
            // buste
            Parts.Part(PrimitiveType.Capsule, root, new Vector3(0, 1.22f, 0), new Vector3(0.44f, 0.36f, 0.26f), Vector3.zero, T);
            Parts.Part(PrimitiveType.Cylinder, root, new Vector3(0, 1.55f, 0), new Vector3(0.12f, 0.06f, 0.12f), Vector3.zero, face); // cou
            switch (skin)
            {
                case 0: // capuche
                    Parts.Part(PrimitiveType.Sphere, root, new Vector3(0, 1.55f, -0.12f), new Vector3(0.3f, 0.18f, 0.16f), Vector3.zero, T);
                    break;
                case 1: // insigne
                    Parts.Part(PrimitiveType.Cube, root, new Vector3(-0.1f, 1.35f, 0.13f), new Vector3(0.06f, 0.07f, 0.01f), Vector3.zero, Mats.Lit("Insigne", new Color(0.8f, 0.65f, 0.2f), 0.8f, null, null, 0.8f));
                    break;
                case 2: // bandes réfléchissantes
                    Parts.Part(PrimitiveType.Cylinder, root, new Vector3(0, 1.05f, 0), new Vector3(0.45f, 0.025f, 0.28f), Vector3.zero, reflect);
                    Parts.Part(PrimitiveType.Cylinder, root, new Vector3(0, 1.38f, 0), new Vector3(0.45f, 0.025f, 0.28f), Vector3.zero, reflect);
                    Parts.Part(PrimitiveType.Cube, root, new Vector3(0, 1.25f, -0.2f), new Vector3(0.3f, 0.4f, 0.12f), Vector3.zero, Mats.Lit("Bouteille", new Color(0.6f, 0.6f, 0.62f), 0.8f, null, null, 0.9f)); // ARI
                    break;
                case 3: // gilet tactique + sac
                    Parts.Part(PrimitiveType.Cube, root, new Vector3(0, 1.25f, 0.02f), new Vector3(0.42f, 0.42f, 0.3f), Vector3.zero, X);
                    for (int i = -1; i <= 1; i++) Parts.Part(PrimitiveType.Cube, root, new Vector3(i * 0.1f, 1.12f, 0.17f), new Vector3(0.08f, 0.12f, 0.05f), Vector3.zero, X);
                    Parts.Part(PrimitiveType.Cube, root, new Vector3(0, 1.25f, -0.22f), new Vector3(0.34f, 0.45f, 0.18f), Vector3.zero, X);
                    break;
                case 4: // gilet haute visibilité
                    Parts.Part(PrimitiveType.Cube, root, new Vector3(0, 1.24f, 0), new Vector3(0.46f, 0.44f, 0.29f), Vector3.zero, X);
                    Parts.Part(PrimitiveType.Cube, root, new Vector3(0, 1.12f, 0), new Vector3(0.47f, 0.04f, 0.3f), Vector3.zero, reflect);
                    Parts.Part(PrimitiveType.Cube, root, new Vector3(0, 1.32f, 0), new Vector3(0.47f, 0.04f, 0.3f), Vector3.zero, reflect);
                    break;
                case 5: // blouse longue + stéthoscope
                    Parts.Part(PrimitiveType.Capsule, root, new Vector3(0, 1.05f, 0), new Vector3(0.48f, 0.5f, 0.3f), Vector3.zero, T);
                    Parts.Part(PrimitiveType.Cube, root, new Vector3(0, 1.3f, 0.06f), new Vector3(0.2f, 0.3f, 0.2f), Vector3.zero, X);
                    Parts.Part(PrimitiveType.Cylinder, root, new Vector3(0, 1.42f, 0.12f), new Vector3(0.18f, 0.01f, 0.1f), new Vector3(70, 0, 0), m.black);
                    break;
            }
            // bras
            var lArm = Parts.Pivot(root, new Vector3(-0.27f, 1.47f, 0));
            rArm = Parts.Pivot(root, new Vector3(0.27f, 1.47f, 0));
            foreach (var arm in new[] { lArm, rArm })
            {
                Parts.Part(PrimitiveType.Capsule, arm, new Vector3(0, -0.3f, 0), new Vector3(0.11f, 0.32f, 0.11f), Vector3.zero, T);
                Parts.Part(PrimitiveType.Sphere, arm, new Vector3(0, -0.64f, 0), new Vector3(0.08f, 0.1f, 0.08f), Vector3.zero, face); // main
                if (skin == 2) Parts.Part(PrimitiveType.Cylinder, arm, new Vector3(0, -0.4f, 0), new Vector3(0.115f, 0.02f, 0.115f), Vector3.zero, reflect);
            }
            lArm.localRotation = Quaternion.Euler(0, 0, -6);
            rArm.localRotation = Quaternion.Euler(-70, 0, 0); // bras tendu (lampe / arme)

            // tête
            head = Parts.Pivot(root, new Vector3(0, 1.72f, 0));
            Parts.Part(PrimitiveType.Sphere, head, Vector3.zero, new Vector3(0.2f, 0.25f, 0.22f), Vector3.zero, face);
            Parts.Part(PrimitiveType.Sphere, head, new Vector3(0, -0.02f, 0.1f), new Vector3(0.04f, 0.05f, 0.05f), Vector3.zero, face); // nez
            foreach (float sx in new[] { -0.045f, 0.045f })
                Parts.Part(PrimitiveType.Sphere, head, new Vector3(sx, 0.03f, 0.095f), new Vector3(0.03f, 0.02f, 0.02f), Vector3.zero, m.black); // yeux
            switch (skin)
            {
                case 0: Parts.Part(PrimitiveType.Sphere, head, new Vector3(0, 0.07f, -0.02f), new Vector3(0.21f, 0.16f, 0.22f), Vector3.zero, hair); break;
                case 1:
                    Parts.Part(PrimitiveType.Cylinder, head, new Vector3(0, 0.1f, 0), new Vector3(0.22f, 0.04f, 0.23f), Vector3.zero, X);
                    Parts.Part(PrimitiveType.Cube, head, new Vector3(0, 0.08f, 0.14f), new Vector3(0.17f, 0.012f, 0.1f), Vector3.zero, X);
                    break;
                case 2:
                    Parts.Part(PrimitiveType.Sphere, head, new Vector3(0, 0.07f, 0), new Vector3(0.27f, 0.22f, 0.29f), Vector3.zero, X);
                    Parts.Part(PrimitiveType.Cylinder, head, new Vector3(0, 0.02f, -0.02f), new Vector3(0.33f, 0.01f, 0.36f), Vector3.zero, X);
                    break;
                case 3:
                    Parts.Part(PrimitiveType.Sphere, head, new Vector3(0, 0.07f, -0.01f), new Vector3(0.25f, 0.2f, 0.27f), Vector3.zero, torso[3]);
                    break;
                case 4:
                    Parts.Part(PrimitiveType.Sphere, head, new Vector3(0, 0.08f, 0), new Vector3(0.25f, 0.19f, 0.27f), Vector3.zero, Mats.Lit("CasqueBlanc", new Color(0.9f, 0.9f, 0.88f), 0.7f));
                    Parts.Part(PrimitiveType.Cube, head, new Vector3(0, 0.04f, 0.13f), new Vector3(0.2f, 0.012f, 0.07f), Vector3.zero, Mats.Lit("CasqueBlanc", new Color(0.9f, 0.9f, 0.88f), 0.7f));
                    break;
                case 5:
                    Parts.Part(PrimitiveType.Sphere, head, new Vector3(0, 0.07f, -0.02f), new Vector3(0.21f, 0.16f, 0.22f), Vector3.zero, hair);
                    Parts.Part(PrimitiveType.Cube, head, new Vector3(0, -0.05f, 0.1f), new Vector3(0.13f, 0.08f, 0.03f), Vector3.zero, Mats.Lit("Masque", new Color(0.7f, 0.85f, 0.9f), 0.2f));
                    break;
            }
        }
    }

    /// <summary>Aperçu 3D tournant de la tenue choisie (rendu dans une texture pour le menu).</summary>
    public class SkinPreview : MonoBehaviour
    {
        public RenderTexture rt;
        Transform model;
        int shown = -1;
        Mats mats;

        public static SkinPreview Create(Mats m)
        {
            var go = new GameObject("ApercuTenue");
            go.transform.position = new Vector3(0, -500, 0);
            var p = go.AddComponent<SkinPreview>();
            p.mats = m;
            p.rt = new RenderTexture(512, 640, 24);
            var camGo = new GameObject("CameraApercu");
            camGo.transform.SetParent(go.transform, false);
            camGo.transform.localPosition = new Vector3(0, 1.1f, 2.6f);
            camGo.transform.localRotation = Quaternion.Euler(4, 180, 0);
            var cam = camGo.AddComponent<Camera>();
            cam.targetTexture = p.rt; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.03f, 0.03f, 0.04f, 1f);
            cam.fieldOfView = 40; cam.farClipPlane = 10f;
            foreach (var (pos, col, inten) in new[] { (new Vector3(1.5f, 2.2f, 2f), new Color(1f, 0.95f, 0.85f), 6f), (new Vector3(-1.8f, 1.8f, -1.5f), new Color(0.5f, 0.6f, 1f), 4f), (new Vector3(0, 0.3f, 1.5f), new Color(0.9f, 0.3f, 0.2f), 1.5f) })
            {
                var lg = new GameObject("Lumiere"); lg.transform.SetParent(go.transform, false); lg.transform.localPosition = pos;
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 6f; l.color = col; l.intensity = inten;
            }
            return p;
        }

        public void Show(int skin)
        {
            if (skin == shown) return;
            shown = skin;
            if (model != null) Destroy(model.gameObject);
            model = new GameObject("Modele").transform;
            model.SetParent(transform, false);
            Skins.Build(model, skin, mats, out _, out _, out _, out var arm);
            arm.localRotation = Quaternion.Euler(-10, 0, 6);
        }

        void Update()
        {
            if (model != null) model.Rotate(0, 40f * Time.unscaledDeltaTime, 0);
        }

        void OnDestroy() { if (rt != null) rt.Release(); }
    }
}
