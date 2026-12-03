using UnityEngine;

namespace HorrorTower
{
    /// <summary>Plan d'un étage (murs, portes, escalier de sortie) dessiné dans une texture.</summary>
    public static class Minimap
    {
        public const int Px = 10;                 // pixels par mètre / 1  -> 10 px par pièce de 10 m... (voir S)
        const int CellPx = 22;                    // pixels par pièce
        public const int Size = CellPx * Tower.N; // 220 px

        static readonly Color Bg = new Color(0.03f, 0.035f, 0.04f, 0.78f);
        static readonly Color WallC = new Color(0.55f, 0.58f, 0.6f, 0.95f);
        static readonly Color ExitC = new Color(0.15f, 0.95f, 0.35f, 1f);
        static readonly Color HoleC = new Color(0.35f, 0.35f, 0.38f, 0.9f);

        public static Texture2D Build(Tower t, int f, Vector2Int heliCell)
        {
            var px = new Color[Size * Size];
            for (int i = 0; i < px.Length; i++) px[i] = Bg;

            void Rect(float x0, float z0, float x1, float z1, Color c)
            {
                int ix0 = Mathf.Clamp(Mathf.FloorToInt(x0 / Tower.Cell * CellPx), 0, Size - 1);
                int ix1 = Mathf.Clamp(Mathf.CeilToInt(x1 / Tower.Cell * CellPx), 0, Size);
                int iz0 = Mathf.Clamp(Mathf.FloorToInt(z0 / Tower.Cell * CellPx), 0, Size - 1);
                int iz1 = Mathf.Clamp(Mathf.CeilToInt(z1 / Tower.Cell * CellPx), 0, Size);
                for (int y = iz0; y < iz1; y++) for (int x = ix0; x < ix1; x++) px[y * Size + x] = c;
            }

            const float wt = 0.45f; // demi-épaisseur des murs dessinés (m)
            float S = Tower.N * Tower.Cell;

            if (f < Tower.Floors)
            {
                // murs extérieurs
                Rect(0, 0, S, wt * 2, WallC); Rect(0, S - wt * 2, S, S, WallC);
                Rect(0, 0, wt * 2, S, WallC); Rect(S - wt * 2, 0, S, S, WallC);

                void Line(bool alongZ, float c, float a0, float a1, bool open)
                {
                    void Seg(float s0, float s1)
                    {
                        if (alongZ) Rect(c - wt, s0, c + wt, s1, WallC); else Rect(s0, c - wt, s1, c + wt, WallC);
                    }
                    if (!open) { Seg(a0, a1); return; }
                    float mid = (a0 + a1) / 2f;
                    Seg(a0, mid - 1.6f); Seg(mid + 1.6f, a1);
                }
                for (int x = 0; x < Tower.N - 1; x++)
                    for (int z = 0; z < Tower.N; z++)
                        Line(true, (x + 1) * Tower.Cell, z * Tower.Cell, (z + 1) * Tower.Cell, t.openE[f, x, z]);
                for (int z = 0; z < Tower.N - 1; z++)
                    for (int x = 0; x < Tower.N; x++)
                        Line(false, (z + 1) * Tower.Cell, x * Tower.Cell, (x + 1) * Tower.Cell, t.openN[f, x, z]);

                // escalier d'arrivée (trémie) et escalier de sortie vers le haut
                var h = t.Hole(f);
                if (Tower.InGrid(h))
                    Rect(h.x * Tower.Cell + Tower.StairX0, h.y * Tower.Cell + Tower.StairZ0, h.x * Tower.Cell + Tower.StairX1, h.y * Tower.Cell + Tower.StairZ1, HoleC);
                var s = t.stair[f];
                Rect(s.x * Tower.Cell + Tower.StairX0, s.y * Tower.Cell + Tower.StairZ0, s.x * Tower.Cell + Tower.StairX1, s.y * Tower.Cell + Tower.StairZ1, ExitC);
            }
            else
            {
                // toit : parapet, trémie et héliport
                Rect(0, 0, S, wt * 2, WallC); Rect(0, S - wt * 2, S, S, WallC);
                Rect(0, 0, wt * 2, S, WallC); Rect(S - wt * 2, 0, S, S, WallC);
                var h = t.Hole(f);
                Rect(h.x * Tower.Cell + Tower.StairX0, h.y * Tower.Cell + Tower.StairZ0, h.x * Tower.Cell + Tower.StairX1, h.y * Tower.Cell + Tower.StairZ1, HoleC);
                var c = Tower.CellCenter(f, heliCell);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float wx = (x + 0.5f) / CellPx * Tower.Cell, wz = (y + 0.5f) / CellPx * Tower.Cell;
                        float d = Vector2.Distance(new Vector2(wx, wz), new Vector2(c.x, c.z));
                        if (d < 6f && d > 5.2f) px[y * Size + x] = ExitC;
                    }
                // « H »
                Rect(c.x - 2f, c.z - 2.5f, c.x - 1.2f, c.z + 2.5f, ExitC);
                Rect(c.x + 1.2f, c.z - 2.5f, c.x + 2f, c.z + 2.5f, ExitC);
                Rect(c.x - 2f, c.z - 0.4f, c.x + 2f, c.z + 0.4f, ExitC);
            }

            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Dessine la carte et le joueur dans le coin inférieur droit.</summary>
        public static void Draw(Texture2D map, Rect r, Vector3 playerPos, float yaw, bool exitBlink)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(r, map);
            float S = Tower.N * Tower.Cell;
            float px = r.x + playerPos.x / S * r.width;
            float py = r.y + (1f - playerPos.z / S) * r.height;
            // direction du regard
            var dir = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), -Mathf.Cos(yaw * Mathf.Deg2Rad));
            GUI.color = new Color(1f, 0.85f, 0.4f, 0.9f);
            for (int i = 3; i < 11; i++)
                GUI.DrawTexture(new Rect(px + dir.x * i - 1, py + dir.y * i - 1, 2, 2), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 0.3f, 0.2f);
            GUI.DrawTexture(new Rect(px - 4, py - 4, 8, 8), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
