using UnityEngine;
using UnityEngine.Rendering;

namespace HorrorTower
{
    /// <summary>
    /// Faisceau de lampe réaliste : spot avec « cookie » (point chaud central, bord qui s'estompe,
    /// pas de disque net) + cône translucide qui rend le faisceau visible dans l'air poussiéreux.
    /// </summary>
    public static class Beam
    {
        static Texture2D cookie, coneTex;
        static Material coneMat;

        public static Light Create(Transform parent, float angle, float range, float intensity, Color color, out GameObject cone)
        {
            var l = parent.gameObject.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.15f;
            l.range = range;
            l.intensity = intensity;
            l.color = color;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 1f;
            l.shadowNearPlane = 0.2f;
            l.shadowBias = 0.08f;
            l.shadowNormalBias = 0.8f;
            l.cookie = Cookie();

            cone = new GameObject("CôneLumineux");
            cone.transform.SetParent(parent, false);
            cone.AddComponent<MeshFilter>().sharedMesh = ConeMesh(angle * 0.42f, 7f);
            var r = cone.AddComponent<MeshRenderer>();
            r.sharedMaterial = ConeMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return l;
        }

        static Texture2D Cookie()
        {
            if (cookie != null) return cookie;
            const int S = 256;
            cookie = new Texture2D(S, S, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float hot = Mathf.Exp(-d * d * 18f);                       // point chaud central
                    float body = Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d); // décroissance douce vers le bord
                    float ring = Mathf.Exp(-Mathf.Pow((d - 0.32f) * 14f, 2f)) * 0.15f; // léger anneau du réflecteur
                    float n = 0.92f + 0.08f * Mathf.PerlinNoise(dx * 9f + 5f, dy * 9f + 5f); // imperfections de la lentille
                    float v = Mathf.Clamp01((hot * 0.75f + body * 0.45f + ring) * n);
                    if (d > 0.98f) v = 0f;
                    px[y * S + x] = new Color(v, v, v, v);
                }
            cookie.SetPixels(px);
            cookie.Apply(true);
            return cookie;
        }

        static Mesh ConeMesh(float halfAngleDeg, float length)
        {
            const int seg = 32;
            float r1 = Mathf.Tan(halfAngleDeg * Mathf.Deg2Rad) * length;
            var v = new Vector3[(seg + 1) * 2];
            var uv = new Vector2[v.Length];
            var t = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                v[i * 2] = dir * 0.025f;
                v[i * 2 + 1] = dir * r1 + Vector3.forward * length;
                uv[i * 2] = new Vector2(i / (float)seg, 0);
                uv[i * 2 + 1] = new Vector2(i / (float)seg, 1);
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                t[i * 6] = a; t[i * 6 + 1] = c; t[i * 6 + 2] = b;
                t[i * 6 + 3] = b; t[i * 6 + 4] = c; t[i * 6 + 5] = d;
            }
            var m = new Mesh { name = "CôneFaisceau", vertices = v, uv = uv, triangles = t };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Material ConeMaterial()
        {
            if (coneMat != null) return coneMat;
            var refMat = Resources.Load<Material>("HT_BeamAdditive");
            var sh = refMat != null ? refMat.shader : Shader.Find("Universal Render Pipeline/Particles/Unlit");
            coneMat = new Material(sh) { name = "Faisceau" };
            coneMat.SetFloat("_Surface", 1f);
            coneMat.SetFloat("_Blend", 2f); // additif
            coneMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            coneMat.SetFloat("_DstBlend", (float)BlendMode.One);
            coneMat.SetFloat("_ZWrite", 0f);
            coneMat.SetFloat("_Cull", 0f);
            coneMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            coneMat.renderQueue = 3000;
            coneMat.SetTexture("_BaseMap", ConeTex());
            coneMat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.85f, 1f));
            return coneMat;
        }

        // Dégradé le long du faisceau : invisible à la lampe, s'estompe au loin, avec de la poussière.
        static Texture2D ConeTex()
        {
            if (coneTex != null) return coneTex;
            const int W = 64, H = 128;
            coneTex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float v = y / (H - 1f);
                    float a = Mathf.SmoothStep(0f, 1f, (v - 0.2f) / 0.2f) * Mathf.Pow(1f - v, 1.6f);
                    a *= 0.6f + 0.4f * Mathf.PerlinNoise(x * 0.25f, y * 0.08f);
                    px[y * W + x] = new Color(1, 1, 1, a * 0.045f);
                }
            coneTex.SetPixels(px);
            coneTex.Apply(true);
            return coneTex;
        }
    }
}
