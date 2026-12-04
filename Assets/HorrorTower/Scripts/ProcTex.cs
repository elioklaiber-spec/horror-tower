using System;
using UnityEngine;

namespace HorrorTower
{
    /// <summary>Textures procédurales (albédo + normal map) : béton, carrelage, plâtre, métal rouillé, bois, peau, sang.</summary>
    public static class ProcTex
    {
        const int S = 256;

        static float Fbm(float x, float y, int oct, float seed)
        {
            float a = 0.5f, f = 1f, s = 0f, norm = 0f;
            for (int i = 0; i < oct; i++)
            {
                s += a * Mathf.PerlinNoise(x * f + seed + i * 13.7f, y * f + seed * 1.31f + i * 7.3f);
                norm += a; a *= 0.5f; f *= 2f;
            }
            return s / norm;
        }

        /// <summary>Bruit fractal raccordable sur [0,1]².</summary>
        public static float TFbm(float u, float v, float fx, float fy, int oct, float seed)
        {
            float x = u * fx, y = v * fy;
            float a = Fbm(x, y, oct, seed), b = Fbm(x - fx, y, oct, seed);
            float c = Fbm(x, y - fy, oct, seed), d = Fbm(x - fx, y - fy, oct, seed);
            float r = Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
            float k = 1f / Mathf.Sqrt(((1 - u) * (1 - u) + u * u) * ((1 - v) * (1 - v) + v * v));
            return Mathf.Clamp01(0.5f + (r - 0.5f) * k);
        }

        static float SStep(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        static Texture2D NewTex(bool linear, bool clamp = false)
        {
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true, linear)
            {
                wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            return t;
        }

        static Texture2D Build(Func<float, float, float> height, Func<float, float, float, Color> color, float bump, out Texture2D normal)
        {
            var h = new float[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                    h[y * S + x] = height((x + 0.5f) / S, (y + 0.5f) / S);

            var col = new Color[S * S];
            var nc = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S, v = (y + 0.5f) / S;
                    col[y * S + x] = color(u, v, h[y * S + x]);
                    float dx = h[y * S + (x + 1) % S] - h[y * S + (x + S - 1) % S];
                    float dy = h[((y + 1) % S) * S + x] - h[((y + S - 1) % S) * S + x];
                    var n = new Vector3(-dx * bump, -dy * bump, 1f).normalized;
                    // Encodage compatible UnpackNormalmapRGorAG (x dans A, y dans G).
                    nc[y * S + x] = new Color(1f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, n.x * 0.5f + 0.5f);
                }
            var tex = NewTex(false); tex.SetPixels(col); tex.Apply(true);
            normal = NewTex(true); normal.SetPixels(nc); normal.Apply(true);
            return tex;
        }

        public static Texture2D Concrete(out Texture2D n) => Build(
            (u, v) => TFbm(u, v, 6, 6, 5, 1) * 0.7f + TFbm(u, v, 24, 24, 3, 5) * 0.3f,
            (u, v, h) =>
            {
                float stain = SStep(0.55f, 0.72f, TFbm(u, v, 3, 3, 3, 9));
                var c = Color.Lerp(new Color(0.22f, 0.22f, 0.21f), new Color(0.52f, 0.51f, 0.49f), h);
                return Color.Lerp(c, c * 0.45f, stain);
            }, 18f, out n);

        public static Texture2D Tiles(out Texture2D n) => Build(
            (u, v) =>
            {
                float tu = Mathf.Repeat(u * 4, 1), tv = Mathf.Repeat(v * 4, 1);
                float edge = Mathf.Min(Mathf.Min(tu, 1 - tu), Mathf.Min(tv, 1 - tv));
                float crack = Mathf.Abs(TFbm(u, v, 5, 5, 4, 21) - 0.5f) < 0.008f ? 0.15f : 0f;
                return (edge < 0.025f ? 0f : 0.6f) + TFbm(u, v, 16, 16, 3, 2) * 0.08f - crack;
            },
            (u, v, h) =>
            {
                float tu = Mathf.Repeat(u * 4, 1), tv = Mathf.Repeat(v * 4, 1);
                float edge = Mathf.Min(Mathf.Min(tu, 1 - tu), Mathf.Min(tv, 1 - tv));
                if (edge < 0.025f) return new Color(0.12f, 0.11f, 0.1f);
                int id = Mathf.FloorToInt(u * 4) + Mathf.FloorToInt(v * 4) * 7;
                float tint = 0.85f + 0.15f * Mathf.PerlinNoise(id * 0.73f, 3.1f);
                float dirt = TFbm(u, v, 5, 5, 4, 3);
                var c = new Color(0.5f, 0.48f, 0.43f) * tint * Mathf.Lerp(0.45f, 1.05f, dirt);
                if (h < 0.5f) c *= 0.5f;
                c.a = 1; return c;
            }, 25f, out n);

        // Texture de mur : couvre 4 m (une hauteur d'étage) -> v = hauteur relative.
        public static Texture2D Plaster(out Texture2D n) => Build(
            (u, v) =>
            {
                float peel = TFbm(u, v, 4, 4, 4, 31);
                return (peel > 0.66f ? 0.2f : 0.6f) + TFbm(u, v, 20, 20, 3, 8) * 0.1f;
            },
            (u, v, h) =>
            {
                var c = new Color(0.40f, 0.44f, 0.40f);
                float streak = TFbm(u, v, 14, 2, 3, 12);
                c *= Mathf.Lerp(0.55f, 1.1f, streak);
                c *= Mathf.Lerp(0.35f, 1f, SStep(0f, 0.22f, v));        // crasse au pied du mur
                c *= Mathf.Lerp(1f, 0.45f, SStep(0.8f, 1f, v));         // suie au plafond
                if (h < 0.4f) c = new Color(0.27f, 0.27f, 0.26f) * Mathf.Lerp(0.7f, 1f, streak);
                float mold = SStep(0.62f, 0.75f, TFbm(u, v, 6, 6, 4, 44)) * SStep(0.5f, 0f, v);
                c = Color.Lerp(c, new Color(0.1f, 0.12f, 0.07f), mold * 0.8f);
                c.a = 1; return c;
            }, 14f, out n);

        public static Texture2D Metal(out Texture2D n) => Build(
            (u, v) => TFbm(u, v, 5, 5, 5, 51),
            (u, v, h) =>
            {
                var c = new Color(0.22f, 0.24f, 0.25f) * Mathf.Lerp(0.8f, 1.1f, TFbm(u, v, 30, 2, 2, 3));
                float rust = SStep(0.52f, 0.68f, h);
                c = Color.Lerp(c, new Color(0.33f, 0.15f, 0.06f), rust);
                c.a = 1; return c;
            }, 10f, out n);

        public static Texture2D Wood(out Texture2D n) => Build(
            (u, v) => 0.5f + 0.5f * Mathf.Sin((u * 32f + TFbm(u, v, 4, 4, 4, 61) * 8f) * Mathf.PI),
            (u, v, h) =>
            {
                var c = Color.Lerp(new Color(0.18f, 0.1f, 0.05f), new Color(0.36f, 0.22f, 0.11f), h);
                c *= Mathf.Lerp(0.6f, 1f, TFbm(u, v, 3, 3, 3, 62));
                c.a = 1; return c;
            }, 4f, out n);

        public static Texture2D Skin(out Texture2D n) => Build(
            (u, v) =>
            {
                float vein = Mathf.Abs(TFbm(u, v, 6, 6, 4, 71) - 0.5f) < 0.018f ? 1f : 0f;
                return TFbm(u, v, 12, 12, 4, 72) * 0.6f + vein * 0.5f;
            },
            (u, v, h) =>
            {
                var c = new Color(0.55f, 0.53f, 0.5f) * Mathf.Lerp(0.7f, 1.05f, TFbm(u, v, 3, 3, 3, 73));
                if (Mathf.Abs(TFbm(u, v, 6, 6, 4, 71) - 0.5f) < 0.018f) c = new Color(0.22f, 0.12f, 0.2f);
                float bruise = SStep(0.6f, 0.75f, TFbm(u, v, 4, 4, 3, 74));
                c = Color.Lerp(c, new Color(0.25f, 0.08f, 0.07f), bruise * 0.7f);
                c.a = 1; return c;
            }, 12f, out n);

        public static Texture2D Blood()
        {
            var t = NewTex(false, true);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S, v = (y + 0.5f) / S;
                    float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                    float n = Fbm(u * 6, v * 6, 4, 3);
                    bool main = d < 0.5f + (n - 0.5f) * 0.9f;
                    bool drop = Fbm(u * 28, v * 28, 2, 8) > 0.72f && d < 0.95f;
                    float a = (main || drop) ? 1f : 0f;
                    px[y * S + x] = new Color(0.2f + n * 0.1f, 0.005f, 0.005f, a);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }
    }

    /// <summary>Tous les matériaux URP du jeu.</summary>
    public class Mats
    {
        public Material floor, ceiling, wall, concrete, roof, metal, wood, blood, skin, mouth, teeth, eye,
            exitSign, paint, glass, helipad, yellow, redLamp, greenDot, lensOn, lensOff, emergency, black,
            paper, plastic, darkPlastic, fabric, cardboard, mattress, lockerPaint, terracotta, deadPlant, diffuser, medkit;
        public Material[] posters;

        static Shader lit;

        public static Material Lit(string name, Color c, float smooth, Texture2D tex = null, Texture2D nrm = null, float metallic = 0f, float bump = 1f)
        {
            if (lit == null)
            {
                var refMat = Resources.Load<Material>("HT_Lit");
                lit = refMat != null ? refMat.shader : Shader.Find("Universal Render Pipeline/Lit");
            }
            var m = new Material(lit) { name = name };
            m.SetColor("_BaseColor", c);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            if (nrm != null)
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", bump);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        public static Material Emissive(string name, Color baseC, Color emission)
        {
            var m = Lit(name, baseC, 0.6f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        public Mats()
        {
            var concT = ProcTex.Concrete(out var concN);
            var tileT = ProcTex.Tiles(out var tileN);
            var wallT = ProcTex.Plaster(out var wallN);
            var metT = ProcTex.Metal(out var metN);
            var woodT = ProcTex.Wood(out var woodN);
            var skinT = ProcTex.Skin(out var skinN);

            floor = Lit("Sol", Color.white, 0.4f, tileT, tileN);
            ceiling = Lit("Plafond", new Color(0.75f, 0.75f, 0.72f), 0.1f, concT, concN);
            wall = Lit("Mur", Color.white, 0.18f, wallT, wallN);
            concrete = Lit("Beton", new Color(0.85f, 0.85f, 0.85f), 0.15f, concT, concN);
            roof = Lit("Toit", new Color(0.6f, 0.6f, 0.62f), 0.3f, concT, concN);
            metal = Lit("Metal", Color.white, 0.5f, metT, metN, 0.6f);
            wood = Lit("Bois", Color.white, 0.25f, woodT, woodN);
            skin = Lit("Peau", Color.white, 0.6f, skinT, skinN);
            mouth = Lit("Gueule", new Color(0.02f, 0f, 0f), 0.9f);
            black = Lit("Noir", new Color(0.01f, 0.01f, 0.01f), 0.3f);
            teeth = Lit("Dents", new Color(0.6f, 0.55f, 0.38f), 0.7f);
            eye = Emissive("Yeux", Color.red, new Color(12f, 0.2f, 0.1f));
            exitSign = Emissive("Sortie", new Color(0.05f, 0.3f, 0.1f), new Color(0.1f, 1.6f, 0.4f));
            paint = Lit("Carlingue", new Color(0.13f, 0.16f, 0.13f), 0.6f, metT, metN, 0.4f, 0.4f);
            glass = Lit("Vitre", new Color(0.02f, 0.03f, 0.04f), 0.95f, null, null, 0.8f);
            helipad = Lit("Helipad", new Color(0.35f, 0.35f, 0.37f), 0.3f, concT, concN);
            yellow = Lit("PeintureJaune", new Color(0.8f, 0.62f, 0.08f), 0.35f);
            redLamp = Emissive("Balise", new Color(0.3f, 0f, 0f), new Color(6f, 0.1f, 0.05f));
            greenDot = Emissive("Tritium", Color.black, new Color(0.2f, 3f, 0.4f));
            lensOn = Lit("LentilleOn", new Color(0.85f, 0.83f, 0.75f), 0.95f);
            lensOff = Lit("LentilleOff", new Color(0.3f, 0.3f, 0.3f), 0.95f);
            emergency = Emissive("Secours", new Color(0.3f, 0.02f, 0f), new Color(3f, 0.25f, 0.05f));

            paper = Lit("Papier", new Color(0.78f, 0.76f, 0.68f), 0.1f, concT, null);
            plastic = Lit("Plastique", new Color(0.72f, 0.72f, 0.68f), 0.45f, concT, null);
            darkPlastic = Lit("PlastiqueNoir", new Color(0.04f, 0.04f, 0.045f), 0.6f);
            fabric = Lit("Tissu", new Color(0.22f, 0.25f, 0.32f), 0.1f, concT, concN);
            cardboard = Lit("Carton", new Color(0.62f, 0.45f, 0.26f), 0.15f, concT, concN, 0f, 0.5f);
            mattress = Lit("Matelas", new Color(0.7f, 0.72f, 0.7f), 0.15f, concT, concN, 0f, 0.4f);
            lockerPaint = Lit("Casier", new Color(0.25f, 0.35f, 0.32f), 0.45f, metT, metN, 0.4f);
            terracotta = Lit("TerreCuite", new Color(0.55f, 0.28f, 0.16f), 0.2f, concT, null);
            deadPlant = Lit("PlanteMorte", new Color(0.24f, 0.2f, 0.1f), 0.1f);
            diffuser = Lit("Diffuseur", new Color(0.8f, 0.8f, 0.76f), 0.5f);
            medkit = Emissive("Trousse", new Color(0.85f, 0.85f, 0.85f), new Color(0.06f, 0.06f, 0.06f));
            posters = new[]
            {
                Lit("Affiche1", new Color(0.55f, 0.18f, 0.12f), 0.2f, concT, null),
                Lit("Affiche2", new Color(0.18f, 0.32f, 0.45f), 0.2f, concT, null),
                Lit("Affiche3", new Color(0.62f, 0.56f, 0.3f), 0.2f, concT, null),
                Lit("Affiche4", new Color(0.3f, 0.42f, 0.25f), 0.2f, concT, null),
            };

            blood = Lit("Sang", Color.white, 0.85f, ProcTex.Blood());
            blood.SetFloat("_AlphaClip", 1f);
            blood.SetFloat("_Cutoff", 0.5f);
            blood.EnableKeyword("_ALPHATEST_ON");
            blood.renderQueue = 2450;
        }
    }
}
