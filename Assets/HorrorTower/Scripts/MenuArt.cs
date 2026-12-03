using UnityEngine;

namespace HorrorTower
{
    /// <summary>
    /// Illustration du menu peinte par le code : la tour de 10 étages de nuit, sous la lune,
    /// l'hélicoptère sur le toit, une seule fenêtre où brillent des yeux rouges.
    /// </summary>
    public static class MenuArt
    {
        public const int W = 1280, H = 720;

        static float Fbm(float x, float y, int oct)
        {
            float a = 0.5f, f = 1f, s = 0f, n = 0f;
            for (int i = 0; i < oct; i++) { s += a * Mathf.PerlinNoise(x * f + i * 17.1f, y * f + i * 9.7f); n += a; a *= 0.5f; f *= 2f; }
            return s / n;
        }

        static float Hash(int x, int y) { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return (h & 0xFFFFFF) / 16777215f; }

        public static Texture2D Paint()
        {
            var px = new Color[W * H];

            // tour : centrée, en légère contre-plongée
            float tx0 = W * 0.50f, tx1 = W * 0.76f;     // base
            float topY = H * 0.80f, baseY = H * 0.08f;  // y vers le haut
            float shrink = 0.06f;                         // perspective : plus étroite en haut
            const int floors = 10, cols = 9;
            Vector2 moon = new Vector2(W * 0.88f, H * 0.82f);
            float moonR = H * 0.075f;

            for (int y = 0; y < H; y++)
            {
                float v = (float)y / H;
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / W;
                    // --- ciel ---
                    var c = Color.Lerp(new Color(0.07f, 0.09f, 0.13f), new Color(0.005f, 0.006f, 0.012f), Mathf.Pow(v, 0.7f));
                    float dm = Vector2.Distance(new Vector2(x, y), moon);
                    c += new Color(0.5f, 0.55f, 0.65f) * Mathf.Exp(-dm / (moonR * 2.2f)) * 0.35f; // halo
                    if (dm < moonR)
                    {
                        float crater = Fbm(x * 0.03f, y * 0.03f, 4);
                        c = Color.Lerp(new Color(0.75f, 0.76f, 0.72f), new Color(0.5f, 0.5f, 0.48f), crater) * (1f - 0.25f * dm / moonR);
                    }
                    // nuages sombres qui passent devant la lune
                    float cloud = Mathf.Clamp01((Fbm(u * 4f + 3f, v * 9f, 5) - 0.48f) * 3.5f) * Mathf.Clamp01((v - 0.45f) * 3f);
                    var cloudCol = new Color(0.05f, 0.055f, 0.07f) + new Color(0.25f, 0.27f, 0.3f) * Mathf.Exp(-dm / (moonR * 3f)) * 0.6f;
                    c = Color.Lerp(c, cloudCol, cloud * 0.85f);

                    // --- immeubles lointains ---
                    float skyline = 0.18f + 0.14f * Fbm(Mathf.Floor(u * 22f) * 0.37f, 0.5f, 1);
                    if (v < skyline)
                    {
                        c = new Color(0.02f, 0.022f, 0.03f);
                        int wx = x / 7, wy = y / 9;
                        if (x % 7 > 3 && y % 9 > 4 && Hash(wx, wy) > 0.985f) c = new Color(0.25f, 0.2f, 0.1f) * 0.5f;
                    }

                    // --- la tour ---
                    float k = Mathf.InverseLerp(baseY, topY, y);
                    float half = Mathf.Lerp((tx1 - tx0) * 0.5f, (tx1 - tx0) * 0.5f * (1 - shrink), k);
                    float cx = (tx0 + tx1) * 0.5f;
                    if (y >= baseY && y <= topY && Mathf.Abs(x - cx) <= half)
                    {
                        float lu = (x - (cx - half)) / (2 * half); // 0..1 sur la façade
                        // béton sale éclairé par la lune sur le bord droit
                        float grime = Fbm(lu * 8f, k * 20f, 4);
                        c = new Color(0.07f, 0.075f, 0.085f) * Mathf.Lerp(0.6f, 1.3f, grime);
                        c += new Color(0.12f, 0.13f, 0.16f) * Mathf.Pow(lu, 6f);
                        // coulures verticales
                        c *= 0.85f + 0.15f * Fbm(lu * 60f, k * 2f, 2);

                        float fl = k * floors;
                        int floor = Mathf.FloorToInt(fl);
                        float fy = fl - floor;
                        float col = lu * cols;
                        int ci = Mathf.FloorToInt(col);
                        float fx = col - ci;
                        if (fy < 0.06f) c *= 0.55f; // dalle entre étages
                        bool window = fx > 0.18f && fx < 0.82f && fy > 0.22f && fy < 0.82f;
                        if (window)
                        {
                            float r = Hash(ci, floor);
                            var wc = new Color(0.012f, 0.014f, 0.02f);
                            if (r > 0.93f) wc = new Color(0.35f, 0.28f, 0.12f) * (0.3f + 0.4f * Hash(ci + 7, floor)); // lumière mourante
                            else if (r > 0.85f) wc = new Color(0.05f, 0.08f, 0.06f);                                // reflet verdâtre
                            if (r < 0.06f) { wc = new Color(0.04f, 0.04f, 0.05f); if (Hash(x, y) > 0.7f) wc *= 2.5f; } // vitre brisée
                            // lune reflétée dans les vitres côté droit
                            wc += new Color(0.08f, 0.09f, 0.12f) * Mathf.Pow(lu, 3f) * (0.5f + 0.5f * Fbm(x * 0.05f, y * 0.05f, 2));
                            // la fenêtre des yeux rouges
                            if (floor == 6 && ci == 2)
                            {
                                wc = new Color(0.015f, 0.01f, 0.01f);
                                float ex = fx - 0.5f, ey = fy - 0.55f;
                                float e1 = Mathf.Exp(-((ex + 0.11f) * (ex + 0.11f) * 900f + ey * ey * 2500f));
                                float e2 = Mathf.Exp(-((ex - 0.11f) * (ex - 0.11f) * 900f + ey * ey * 2500f));
                                wc += new Color(1.4f, 0.05f, 0.02f) * (e1 + e2);
                                wc += new Color(0.25f, 0f, 0f) * Mathf.Exp(-(ex * ex + ey * ey) * 12f);
                            }
                            c = wc;
                        }
                        // escalier de secours en façade (zigzag)
                    }
                    // parapet + héliport + hélicoptère sur le toit
                    float roofTop = topY;
                    if (y > roofTop && y < roofTop + 8 && Mathf.Abs(x - cx) < (tx1 - tx0) * 0.5f * (1 - shrink)) c = new Color(0.05f, 0.05f, 0.06f);
                    {
                        float hx = cx + 20f, hy = roofTop + 8f;
                        float dx = x - hx, dy = y - hy;
                        bool body = (dx * dx) / (60f * 60f) + ((dy - 26f) * (dy - 26f)) / (22f * 22f) < 1f;
                        bool cockpit = ((dx - 45f) * (dx - 45f)) / (26f * 26f) + ((dy - 26f) * (dy - 26f)) / (20f * 20f) < 1f;
                        bool tail = dx < -40f && dx > -140f && Mathf.Abs(dy - 32f + (dx + 40f) * -0.05f) < 5f;
                        bool fin = dx < -125f && dx > -145f && dy > 28f && dy < 62f;
                        bool mast = Mathf.Abs(dx) < 4f && dy > 44f && dy < 56f;
                        bool rotor = Mathf.Abs(dy - 56f) < 1.6f && Mathf.Abs(dx) < 150f;
                        bool skid = (Mathf.Abs(dy - 2f) < 2f && dx > -55f && dx < 60f) || ((Mathf.Abs(dx - 30f) < 2f || Mathf.Abs(dx + 30f) < 2f) && dy > 0 && dy < 8f);
                        if (body || tail || fin || mast || rotor || skid) c = new Color(0.015f, 0.017f, 0.02f) + new Color(0.06f, 0.07f, 0.09f) * Mathf.Clamp01(dy / 50f);
                        if (cockpit) c = new Color(0.03f, 0.05f, 0.06f) + new Color(0.15f, 0.18f, 0.2f) * Mathf.Clamp01((dx - 40f) / 30f);
                        // balise rouge sur le toit
                        float db = Vector2.Distance(new Vector2(x, y), new Vector2(hx - 10f, hy + 50f));
                        c += new Color(1f, 0.05f, 0.02f) * Mathf.Exp(-db * db / 30f) * 1.2f;
                        c += new Color(0.5f, 0f, 0f) * Mathf.Exp(-db / 25f) * 0.25f;
                    }

                    // --- brouillard au sol ---
                    float fog = Mathf.Clamp01((0.32f - v) * 3.5f) * (0.6f + 0.4f * Fbm(u * 5f, v * 12f + 4f, 4));
                    c = Color.Lerp(c, new Color(0.09f, 0.1f, 0.12f), fog * 0.75f);

                    // --- pluie ---
                    float rx = x + y * 0.22f;
                    if (Hash((int)(rx / 3f), (int)(y / 26f + Hash((int)(rx / 3f), 1) * 30f)) > 0.985f) c += new Color(0.06f, 0.065f, 0.08f);

                    // --- vignette + grain ---
                    float vig = Mathf.Clamp01(1.25f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 1.35f);
                    c *= Mathf.Lerp(0.15f, 1f, vig);
                    c += new Color(1, 1, 1) * (Hash(x * 3, y * 7) - 0.5f) * 0.025f;
                    c.a = 1f;
                    px[y * W + x] = c;
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }
    }
}
