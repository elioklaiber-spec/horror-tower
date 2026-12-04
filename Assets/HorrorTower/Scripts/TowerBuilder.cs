using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HorrorTower
{
    /// <summary>Construit la géométrie 3D de l'immeuble à partir des données de <see cref="Tower"/>.</summary>
    public static class TowerBuilder
    {
        const float C = Tower.Cell;
        const float WallT = 0.15f; // demi-épaisseur des cloisons
        const float Size = Tower.N * Tower.Cell;

        public static void Build(Tower t, Mats m, Transform root)
        {
            for (int f = 0; f <= Tower.Floors; f++)
            {
                var floorRoot = new GameObject(f == Tower.Floors ? "Toit" : "Etage " + f).transform;
                floorRoot.SetParent(root, false);
                var colHost = new GameObject("Collisions");
                colHost.transform.SetParent(floorRoot, false);
                var gb = new GeometryBuilder(colHost);
                float y = f * Tower.FloorH;

                Slab(t, gb, m, f, y);
                if (f < Tower.Floors)
                {
                    Walls(t, gb, m, f, y);
                    Stairs(t, gb, m, f, y);
                    Props(t, gb, m, f, y, floorRoot);
                    EmergencyLights(t, gb, m, f, y, floorRoot);
                }
                else Ring(gb, m.concrete, y, y + 1.2f);
                if (f >= 1) Rail(t, gb, m, f, y);
                gb.Build(floorRoot);
            }
        }

        // ---------- Dalles ----------
        static void SlabRect(GeometryBuilder gb, Mats m, int f, float y, float x0, float x1, float z0, float z1)
        {
            var top = f == Tower.Floors ? m.roof : m.floor;
            gb.Box(new Vector3(x0, y - 0.05f, z0), new Vector3(x1, y, z1), top, false);
            if (f > 0) gb.Box(new Vector3(x0, y - Tower.Slab, z0), new Vector3(x1, y - 0.05f, z1), m.ceiling, false, 3f);
            gb.Collider(new Vector3(x0, y - Tower.Slab, z0), new Vector3(x1, y, z1));
        }

        static void Slab(Tower t, GeometryBuilder gb, Mats m, int f, float y)
        {
            var hole = t.Hole(f);
            if (!Tower.InGrid(hole)) { SlabRect(gb, m, f, y, 0, Size, 0, Size); return; }
            float hz0 = hole.y * C, hz1 = hz0 + C, hx0 = hole.x * C, hx1 = hx0 + C;
            if (hz0 > 0) SlabRect(gb, m, f, y, 0, Size, 0, hz0);
            if (hz1 < Size) SlabRect(gb, m, f, y, 0, Size, hz1, Size);
            if (hx0 > 0) SlabRect(gb, m, f, y, 0, hx0, hz0, hz1);
            if (hx1 < Size) SlabRect(gb, m, f, y, hx1, Size, hz0, hz1);
            // pièce de la trémie : 4 morceaux autour de l'ouverture
            SlabRect(gb, m, f, y, hx0, hx1, hz0 + Tower.StairZ1, hz1);
            SlabRect(gb, m, f, y, hx0, hx1, hz0, hz0 + Tower.StairZ0);
            SlabRect(gb, m, f, y, hx0, hx0 + Tower.StairX0, hz0 + Tower.StairZ0, hz0 + Tower.StairZ1);
            SlabRect(gb, m, f, y, hx0 + Tower.StairX1, hx1, hz0 + Tower.StairZ0, hz0 + Tower.StairZ1);
        }

        // ---------- Murs ----------
        static void Ring(GeometryBuilder gb, Material mat, float y0, float y1)
        {
            gb.Box(new Vector3(-0.3f, y0, -0.3f), new Vector3(WallT, y1, Size + 0.3f), mat, true, 4f);
            gb.Box(new Vector3(Size - WallT, y0, -0.3f), new Vector3(Size + 0.3f, y1, Size + 0.3f), mat, true, 4f);
            gb.Box(new Vector3(-0.3f, y0, -0.3f), new Vector3(Size + 0.3f, y1, WallT), mat, true, 4f);
            gb.Box(new Vector3(-0.3f, y0, Size - WallT), new Vector3(Size + 0.3f, y1, Size + 0.3f), mat, true, 4f);
        }

        static void Walls(Tower t, GeometryBuilder gb, Mats m, int f, float y)
        {
            Ring(gb, m.wall, y, y + Tower.FloorH);
            float top = y + Tower.FloorH - Tower.Slab;
            for (int x = 0; x < Tower.N - 1; x++)
                for (int z = 0; z < Tower.N; z++)
                    WallLine(gb, m, true, (x + 1) * C, z * C, z * C + C, y, top, t.openE[f, x, z]);
            for (int z = 0; z < Tower.N - 1; z++)
                for (int x = 0; x < Tower.N; x++)
                    WallLine(gb, m, false, (z + 1) * C, x * C, x * C + C, y, top, t.openN[f, x, z]);
        }

        static void WallLine(GeometryBuilder gb, Mats m, bool alongZ, float fixedC, float a0, float a1, float y0, float y1, bool open)
        {
            if (!open) { Seg(gb, m, alongZ, fixedC, a0, a1, y0, y1); return; }
            bool wide = Random.value < 0.25f;
            float gap = wide ? 5f : 1.8f;
            float mid = (a0 + a1) * 0.5f;
            Seg(gb, m, alongZ, fixedC, a0, mid - gap / 2, y0, y1);
            Seg(gb, m, alongZ, fixedC, mid + gap / 2, a1, y0, y1);
            if (!wide)
            {
                Seg(gb, m, alongZ, fixedC, mid - gap / 2, mid + gap / 2, y0 + 2.3f, y1);
                // chambranle métallique
                FrameSide(gb, m, alongZ, fixedC, mid - gap / 2, y0);
                FrameSide(gb, m, alongZ, fixedC, mid + gap / 2, y0);
            }
        }

        static void FrameSide(GeometryBuilder gb, Mats m, bool alongZ, float fixedC, float a, float y0)
        {
            var min = alongZ ? new Vector3(fixedC - WallT - 0.02f, y0, a - 0.05f) : new Vector3(a - 0.05f, y0, fixedC - WallT - 0.02f);
            var max = alongZ ? new Vector3(fixedC + WallT + 0.02f, y0 + 2.3f, a + 0.05f) : new Vector3(a + 0.05f, y0 + 2.3f, fixedC + WallT + 0.02f);
            gb.Box(min, max, m.metal, false, 1f);
        }

        static void Seg(GeometryBuilder gb, Mats m, bool alongZ, float fixedC, float s0, float s1, float y0, float y1)
        {
            if (s1 - s0 < 0.01f) return;
            if (alongZ) gb.Box(new Vector3(fixedC - WallT, y0, s0), new Vector3(fixedC + WallT, y1, s1), m.wall, true, 4f);
            else gb.Box(new Vector3(s0, y0, fixedC - WallT), new Vector3(s1, y1, fixedC + WallT), m.wall, true, 4f);
        }

        // ---------- Escaliers ----------
        static void Stairs(Tower t, GeometryBuilder gb, Mats m, int f, float y)
        {
            var c = t.stair[f];
            float x0 = c.x * C + Tower.StairX0, z0 = c.y * C + Tower.StairZ0, z1 = c.y * C + Tower.StairZ1;
            float run = (Tower.StairX1 - Tower.StairX0) / Tower.StairSteps;
            float rise = Tower.FloorH / Tower.StairSteps;
            for (int i = 0; i < Tower.StairSteps; i++)
            {
                gb.Box(new Vector3(x0 + run * i, y, z0), new Vector3(x0 + run * (i + 1), y + rise * (i + 1), z1), m.concrete, true, 1.5f);
                // nez de marche métallique
                gb.Box(new Vector3(x0 + run * i, y + rise * (i + 1), z0), new Vector3(x0 + run * i + 0.04f, y + rise * (i + 1) + 0.01f, z1), m.metal, false, 1f);
            }
            // rampe côté mur
            gb.Box(new Vector3(x0, y + 0.9f, z0 - 0.12f), new Vector3(x0 + run * Tower.StairSteps, y + 0.95f + Tower.FloorH, z0 - 0.06f), m.metal, false, 1f);
            // panneau "sortie" vert lumineux au pied de l'escalier
            gb.Box(new Vector3(x0 - 0.05f, y + 2.6f, (z0 + z1) / 2 - 0.35f), new Vector3(x0 + 0.02f, y + 2.85f, (z0 + z1) / 2 + 0.35f), m.exitSign, false, 1f);
        }

        static void Rail(Tower t, GeometryBuilder gb, Mats m, int f, float y)
        {
            var c = t.Hole(f);
            float cx = c.x * C, cz = c.y * C;
            gb.Box(new Vector3(cx + Tower.StairX0 - 0.1f, y, cz + Tower.StairZ1), new Vector3(cx + Tower.StairX1, y + 1.05f, cz + Tower.StairZ1 + 0.12f), m.metal, true, 1f);
            gb.Box(new Vector3(cx + Tower.StairX0 - 0.12f, y, cz + Tower.StairZ0), new Vector3(cx + Tower.StairX0, y + 1.05f, cz + Tower.StairZ1 + 0.12f), m.metal, true, 1f);
        }

        // ---------- Décor ----------
        static void Props(Tower t, GeometryBuilder gb, Mats m, int f, float y, Transform parent)
        {
            for (int x = 0; x < Tower.N; x++)
                for (int z = 0; z < Tower.N; z++)
                {
                    var cell = new Vector2Int(x, z);
                    var ctr = Tower.CellCenter(f, cell);
                    // néon mort au plafond
                    if (Random.value < 0.85f)
                    {
                        var p = ctr + new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f));
                        float drop = Random.value < 0.12f ? Random.Range(0.4f, 1.2f) : 0f; // néon décroché
                        t.lamps[f].Add(new Vector3(p.x, y + 3.58f - drop, p.z));
                        gb.Box(new Vector3(p.x - 0.62f, y + 3.6f - drop, p.z - 0.17f), new Vector3(p.x + 0.62f, y + 3.7f - drop, p.z + 0.17f), m.metal, false, 1f);
                        gb.Box(new Vector3(p.x - 0.58f, y + 3.585f - drop, p.z - 0.13f), new Vector3(p.x + 0.58f, y + 3.6f - drop, p.z + 0.13f), m.diffuser, false, 1f); // plafonnier éteint
                        if (drop > 0) gb.Box(new Vector3(p.x - 0.01f, y + 3.7f - drop, p.z - 0.01f), new Vector3(p.x + 0.01f, y + 3.7f, p.z + 0.01f), m.black, false, 1f);
                    }
                    if (Random.value < 0.4f) Blood(m, parent, ctr + new Vector3(Random.Range(-4f, 4f), 0.004f, Random.Range(-4f, 4f)), Random.Range(0.6f, 2.4f));
                    if (Random.value < 0.4f)
                        for (int i = Random.Range(2, 7); i > 0; i--)
                        {
                            var p = ctr + new Vector3(Random.Range(-4.5f, 4.5f), 0, Random.Range(-4.5f, 4.5f));
                            var s = new Vector3(Random.Range(0.08f, 0.45f), Random.Range(0.03f, 0.12f), Random.Range(0.08f, 0.45f));
                            gb.Box(new Vector3(p.x - s.x, y, p.z - s.z), new Vector3(p.x + s.x, y + s.y, p.z + s.z), Random.value < 0.5f ? m.concrete : m.wood, false, 1f);
                        }
                    if (t.IsStairCell(f, cell)) continue;

                    // chaque pièce a une fonction : bureau, réserve, infirmerie… (les axes centraux restent libres)
                    RoomTheme(gb, m, ctr, y, Random.Range(0, 8));
                    // papiers éparpillés au sol
                    for (int i = Random.Range(0, 6); i > 0; i--)
                    {
                        var p = ctr + new Vector3(Random.Range(-4.5f, 4.5f), 0, Random.Range(-4.5f, 4.5f));
                        float a = Random.Range(0.1f, 0.16f), b = Random.Range(0.14f, 0.2f);
                        gb.Box(new Vector3(p.x - a, y + 0.002f, p.z - b), new Vector3(p.x + a, y + 0.006f, p.z + b), m.paper, false, 0.5f);
                    }
                }
        }

        // ---------- pièces à thème ----------
        // Coordonnées « depuis le coin » : lx/lz = distance au mur (0..3.6 m), le reste de la pièce reste libre.
        static void Q(GeometryBuilder gb, Vector3 ctr, float y, float sx, float sz,
                      float lx0, float y0, float lz0, float lx1, float y1, float lz1, Material mat, bool col = true, float uv = 1f)
        {
            float half = Tower.Cell / 2f;
            float xa = ctr.x + sx * (half - lx0), xb = ctr.x + sx * (half - lx1);
            float za = ctr.z + sz * (half - lz0), zb = ctr.z + sz * (half - lz1);
            gb.Box(new Vector3(Mathf.Min(xa, xb), y + y0, Mathf.Min(za, zb)), new Vector3(Mathf.Max(xa, xb), y + y1, Mathf.Max(za, zb)), mat, col, uv);
        }

        static void RoomTheme(GeometryBuilder gb, Mats m, Vector3 ctr, float y, int theme)
        {
            // les 4 coins, dans un ordre aléatoire ; on en meuble 2 à 4
            var corners = new List<(float, float)> { (-1, -1), (-1, 1), (1, -1), (1, 1) };
            for (int i = 3; i > 0; i--) { int j = Random.Range(0, i + 1); (corners[i], corners[j]) = (corners[j], corners[i]); }
            int used = Random.Range(2, 5);
            for (int c = 0; c < used; c++)
            {
                var (sx, sz) = corners[c];
                bool alongX = Random.value < 0.5f; // le meuble longe le mur « x » ou le mur « z »
                switch (theme)
                {
                    case 0: OfficeCorner(gb, m, ctr, y, sx, sz, alongX); break;
                    case 1: StorageCorner(gb, m, ctr, y, sx, sz, alongX); break;
                    case 2: BreakRoomCorner(gb, m, ctr, y, sx, sz, c); break;
                    case 3: ArchiveCorner(gb, m, ctr, y, sx, sz, alongX); break;
                    case 4: InfirmaryCorner(gb, m, ctr, y, sx, sz, alongX); break;
                    case 5: LoungeCorner(gb, m, ctr, y, sx, sz, c); break;
                    case 6: LockerCorner(gb, m, ctr, y, sx, sz, alongX); break;
                    default: WreckCorner(gb, m, ctr, y, sx, sz); break;
                }
                // affiche défraîchie au mur
                if (Random.value < 0.45f)
                {
                    var poster = m.posters[Random.Range(0, m.posters.Length)];
                    float o = Random.Range(0.8f, 2.2f), w2 = Random.Range(0.25f, 0.45f), hh = Random.Range(0.35f, 0.6f);
                    if (Random.value < 0.5f) Q(gb, ctr, y, sx, sz, 0.15f, 1.5f - hh, o - w2, 0.17f, 1.5f + hh, o + w2, poster, false, 1f);
                    else Q(gb, ctr, y, sx, sz, o - w2, 1.5f - hh, 0.15f, o + w2, 1.5f + hh, 0.17f, poster, false, 1f);
                }
            }
        }

        // Boîte « le long d'un mur » : a = distance au mur (profondeur), b = position le long du mur.
        static void W(GeometryBuilder gb, Vector3 ctr, float y, float sx, float sz, bool alongX,
                      float a0, float y0, float b0, float a1, float y1, float b1, Material mat, bool col = true)
        {
            if (alongX) Q(gb, ctr, y, sx, sz, a0, y0, b0, a1, y1, b1, mat, col);
            else Q(gb, ctr, y, sx, sz, b0, y0, a0, b1, y1, a1, mat, col);
        }

        static void OfficeCorner(GeometryBuilder gb, Mats m, Vector3 ctr, float y, float sx, float sz, bool ax)
        {
            W(gb, ctr, y, sx, sz, ax, 0.2f, 0.72f, 0.4f, 1.0f, 0.77f, 2.2f, m.wood);                 // plateau du bureau
            W(gb, ctr, y, sx, sz, ax, 0.25f, 0f, 0.45f, 0.95f, 0.72f, 0.5f, m.metal, false);          // pieds (panneaux)
            W(gb, ctr, y, sx, sz, ax, 0.25f, 0f, 2.1f, 0.95f, 0.72f, 2.15f, m.metal, false);
            W(gb, ctr, y, sx, sz, ax, 0.3f, 0.77f, 1.0f, 0.36f, 1.2f, 1.6f, m.darkPlastic, false);    // écran
            W(gb, ctr, y, sx, sz, ax, 0.36f, 0.77f, 1.25f, 0.5f, 0.82f, 1.35f, m.darkPlastic, false); // pied d'écran
            W(gb, ctr, y, sx, sz, ax, 0.55f, 0.77f, 1.05f, 0.7f, 0.79f, 1.55f, m.plastic, false);     // clavier
            if (Random.value < 0.7f) W(gb, ctr, y, sx, sz, ax, 0.4f, 0.77f, 1.8f, 0.7f, 0.79f, 2.05f, m.paper, false); // dossiers
            // chaise (parfois renversée)
            if (Random.value < 0.75f)
            {
                W(gb, ctr, y, sx, sz, ax, 1.2f, 0.42f, 1.05f, 1.7f, 0.48f, 1.55f, m.fabric);
                W(gb, ctr, y, sx, sz, ax, 1.65f, 0.48f, 1.05f, 1.72f, 1.05f, 1.55f, m.fabric, false);
                W(gb, ctr, y, sx, sz, ax, 1.42f, 0f, 1.27f, 1.48f, 0.42f, 1.33f, m.metal, false);
            }
            else W(gb, ctr, y, sx, sz, ax, 1.4f, 0f, 2.4f, 1.95f, 0.5f, 2.9f, m.fabric);
            if (Random.value < 0.4f) PlantInCorner(gb, m, ctr, y, sx, sz);
        }

        static void StorageCorner(GeometryBuilder gb, Mats m, Vector3 ctr, float y, float sx, float sz, bool ax)
        {
            // étagère métallique à 4 niveaux chargée de cartons
            W(gb, ctr, y, sx, sz, ax, 0.15f, 0f, 0.3f, 0.75f, 2.2f, 0.35f, m.metal);
            W(gb, ctr, y, sx, sz, ax, 0.15f, 0f, 2.55f, 0.75f, 2.2f, 2.6f, m.metal);
            for (int l = 0; l < 4; l++)
            {
                float yy = 0.1f + l * 0.65f;
                W(gb, ctr, y, sx, sz, ax, 0.15f, yy, 0.3f, 0.75f, yy + 0.04f, 2.6f, m.metal, false);
                float b = 0.4f;
                while (b < 2.4f)
                {
                    float len = Random.Range(0.3f, 0.6f), hgt = Random.Range(0.25f, 0.5f);
                    if (Random.value < 0.8f) W(gb, ctr, y, sx, sz, ax, 0.2f, yy + 0.04f, b, Random.Range(0.5f, 0.7f), yy + 0.04f + hgt, Mathf.Min(b + len, 2.5f), m.cardboard, false);
                    b += len + 0.05f;
                }
            }
            // cartons empilés au sol
            for (int i = Random.Range(1, 4); i > 0; i--)
            {
                float a = Random.Range(1.0f, 2.6f), b2 = Random.Range(0.8f, 2.6f), s = Random.Range(0.25f, 0.4f);
                int stack = Random.Range(1, 4);
                for (int k = 0; k < stack; k++) W(gb, ctr, y, sx, sz, ax, a - s, k * s * 1.6f, b2 - s, a + s, (k + 1) * s * 1.6f, b2 + s, m.cardboard);
            }
        }

        static void BreakRoomCorner(GeometryBuilder gb, Mats m, Vector3 ctr, float y, float sx, float sz, int idx)
        {
            if (idx == 0) // frigo + micro-ondes sur un meuble
            {
                Q(gb, ctr, y, sx, sz, 0.2f, 0f, 0.3f, 0.9f, 1.85f, 1.0f, m.plastic);
                Q(gb, ctr, y, sx, sz, 0.88f, 1.1f, 0.85f, 0.92f, 1.6f, 0.9f, m.metal, false); // poignée
                Q(gb, ctr, y, sx, sz, 0.2f, 0f, 1.1f, 0.8f, 0.9f, 2.6f, m.wood);
                Q(gb, ctr, y, sx, sz, 0.2f, 0.9f, 1.1f, 0.8f, 0.94f, 2.6f, m.metal, false);    // plan de travail
                Q(gb, ctr, y, sx, sz, 0.25f, 0.94f, 1.3f, 0.65f, 1.22f, 1.8f, m.plastic, false);
                Q(gb, ctr, y, sx, sz, 0.25f, 0.94f, 2.0f, 0.6f, 0.96f, 2.4f, m.metal, false);   // évier
            }
            else // table ronde (carrée) et chaises
            {
                Q(gb, ctr, y, sx, sz, 1.0f, 0.72f, 1.0f, 2.2f, 0.76f, 2.2f, m.wood);
                Q(gb, ctr, y, sx, sz, 1.55f, 0f, 1.55f, 1.65f, 0.72f, 1.65f, m.metal, false);
                Q(gb, ctr, y, sx, sz, 0.4f, 0.45f, 1.35f, 0.85f, 0.5f, 1.85f, m.plastic);
                Q(gb, ctr, y, sx, sz, 1.35f, 0.45f, 0.4f, 1.85f, 0.5f, 0.85f, m.plastic);
                if (Random.value < 0.6f) Q(gb, ctr, y, sx, sz, 1.4f, 0.76f, 1.4f, 1.5f, 0.88f, 1.5f, m.plastic, false); // tasse
            }
        }

        static void ArchiveCorner(GeometryBuilder gb, Mats m, Vector3 ctr, float y, float sx, float sz, bool ax)
        {
            int n = Random.Range(3, 6);
            for (int i = 0; i < n; i++)
            {
                float b = 0.3f + i * 0.55f;
                W(gb, ctr, y, sx, sz, ax, 0.15f, 0f, b, 0.8f, 1.35f, b + 0.5f, m.metal);
                for (int d = 0; d < 4; d++) // tiroirs (dont certains ouverts)
                {
                    float open = Random.value < 0.15f ? 0.35f : 0f;
                    W(gb, ctr, y, sx, sz, ax, 0.78f, 0.08f + d * 0.32f, b + 0.05f, 0.82f + open, 0.36f + d * 0.32f, b + 0.45f, m.metal, false);
                }
            }
            if (Random.value < 0.6f) // dossiers tombés
                for (int i = 0; i < 4; i++) W(gb, ctr, y, sx, sz, ax, 1.0f + i * 0.2f, 0.002f, 0.5f + i * 0.35f, 1.3f + i * 0.2f, 0.02f, 0.75f + i * 0.35f, m.paper, false);
        }

        static void InfirmaryCorner(GeometryBuilder gb, Mats m, Vector3 ctr, float y, float sx, float sz, bool ax)
        {
            W(gb, ctr, y, sx, sz, ax, 0.2f, 0.35f, 0.3f, 1.1f, 0.42f, 2.4f, m.metal);          // cadre du lit
            W(gb, ctr, y, sx, sz, ax, 0.25f, 0.42f, 0.35f, 1.05f, 0.6f, 2.35f, m.mattress);    // matelas
            W(gb, ctr, y, sx, sz, ax, 0.3f, 0.6f, 0.4f, 1.0f, 0.72f, 0.75f, m.mattress, false); // oreiller
            W(gb, ctr, y, sx, sz, ax, 0.2f, 0f, 0.3f, 1.1f, 1.0f, 0.35f, m.metal, false);     // tête de lit
            for (int i = 0; i < 4; i++) W(gb, ctr, y, sx, sz, ax, i < 2 ? 0.22f : 1.05f, 0f, i % 2 == 0 ? 0.35f : 2.3f, i < 2 ? 0.27f : 1.1f, 0.35f, i % 2 == 0 ? 0.4f : 2.35f, m.metal, false);
            W(gb, ctr, y, sx, sz, ax, 1.4f, 0f, 0.6f, 1.45f, 1.9f, 0.65f, m.metal, false);    // pied à perfusion
            W(gb, ctr, y, sx, sz, ax, 1.36f, 1.6f, 0.56f, 1.5f, 1.8f, 0.7f, m.plastic, false); // poche
            if (Random.value < 0.5f) W(gb, ctr, y, sx, sz, ax, 0.4f, 0.605f, 1.2f, 0.9f, 0.61f, 1.9f, m.blood, false);
        }

        static void LoungeCorner(GeometryBuilder gb, Mats m, Vector3 ctr, float y, float sx, float sz, int idx)
        {
            if (idx % 2 == 0) // canapé d'angle + table basse
            {
                Q(gb, ctr, y, sx, sz, 0.2f, 0f, 0.2f, 0.95f, 0.45f, 2.8f, m.fabric);
                Q(gb, ctr, y, sx, sz, 0.15f, 0.45f, 0.2f, 0.4f, 0.95f, 2.8f, m.fabric, false);
                Q(gb, ctr, y, sx, sz, 0.2f, 0.45f, 2.6f, 0.95f, 0.65f, 2.8f, m.fabric, false);
                Q(gb, ctr, y, sx, sz, 1.3f, 0f, 0.8f, 2.0f, 0.4f, 2.0f, m.wood);
                if (Random.value < 0.6f) Q(gb, ctr, y, sx, sz, 1.4f, 0.4f, 1.2f, 1.7f, 0.42f, 1.5f, m.paper, false);
            }
            else // meuble télé
            {
                Q(gb, ctr, y, sx, sz, 0.2f, 0f, 0.4f, 0.7f, 0.55f, 2.2f, m.wood);
                Q(gb, ctr, y, sx, sz, 0.3f, 0.55f, 0.6f, 0.4f, 1.25f, 2.0f, m.darkPlastic, false);
                PlantInCorner(gb, m, ctr, y, sx, sz);
            }
        }

        static void LockerCorner(GeometryBuilder gb, Mats m, Vector3 ctr, float y, float sx, float sz, bool ax)
        {
            int n = Random.Range(3, 6);
            for (int i = 0; i < n; i++)
            {
                float b = 0.25f + i * 0.48f;
                W(gb, ctr, y, sx, sz, ax, 0.15f, 0f, b, 0.6f, 1.9f, b + 0.45f, m.lockerPaint);
                for (int s = 0; s < 3; s++) W(gb, ctr, y, sx, sz, ax, 0.6f, 1.55f + s * 0.06f, b + 0.12f, 0.61f, 1.57f + s * 0.06f, b + 0.33f, m.black, false); // aérations
                if (Random.value < 0.2f) W(gb, ctr, y, sx, sz, ax, 0.6f, 0.05f, b + 0.4f, 1.0f, 1.85f, b + 0.43f, m.lockerPaint, false); // porte ouverte
            }
            W(gb, ctr, y, sx, sz, ax, 1.2f, 0.4f, 0.4f, 1.55f, 0.46f, 2.4f, m.wood); // banc
            W(gb, ctr, y, sx, sz, ax, 1.33f, 0f, 0.5f, 1.42f, 0.4f, 0.6f, m.metal, false);
            W(gb, ctr, y, sx, sz, ax, 1.33f, 0f, 2.2f, 1.42f, 0.4f, 2.3f, m.metal, false);
        }

        static void WreckCorner(GeometryBuilder gb, Mats m, Vector3 ctr, float y, float sx, float sz)
        {
            // pièce saccagée : meubles renversés, gravats, planches
            Q(gb, ctr, y, sx, sz, 0.3f, 0f, 0.4f, 1.9f, 0.08f, 1.3f, m.wood);           // bureau renversé (plateau au sol)
            Q(gb, ctr, y, sx, sz, 0.35f, 0.08f, 0.45f, 0.42f, 0.8f, 0.52f, m.metal, false);
            Q(gb, ctr, y, sx, sz, 1.8f, 0.08f, 1.2f, 1.87f, 0.8f, 1.27f, m.metal, false);
            for (int i = 0; i < 6; i++)
            {
                float a = Random.Range(0.3f, 3.2f), b = Random.Range(0.3f, 3.2f), s = Random.Range(0.1f, 0.35f);
                Q(gb, ctr, y, sx, sz, a, 0f, b, a + s, Random.Range(0.05f, 0.3f), b + s * 1.5f, Random.value < 0.6f ? m.concrete : m.wood, false);
            }
            Q(gb, ctr, y, sx, sz, 0.2f, 0f, 2.6f, 0.3f, 2.4f, 2.75f, m.wood, false); // planche contre le mur
        }

        static void PlantInCorner(GeometryBuilder gb, Mats m, Vector3 ctr, float y, float sx, float sz)
        {
            Q(gb, ctr, y, sx, sz, 0.2f, 0f, 3.0f, 0.55f, 0.45f, 3.35f, m.terracotta);
            for (int i = 0; i < 5; i++)
            {
                float a = 0.37f + Random.Range(-0.15f, 0.15f), b = 3.17f + Random.Range(-0.15f, 0.15f);
                Q(gb, ctr, y, sx, sz, a - 0.03f, 0.45f, b - 0.03f, a + 0.03f, Random.Range(0.8f, 1.3f), b + 0.03f, m.deadPlant, false);
            }
        }

        static void Box(GeometryBuilder gb, Material mat, Vector3 p, float y, Vector3 half, bool stacked = false)
        {
            float baseY = stacked ? p.y : y;
            gb.Box(new Vector3(p.x - half.x, baseY, p.z - half.z), new Vector3(p.x + half.x, baseY + half.y, p.z + half.z), mat, true, 1f);
        }

        static void Desk(GeometryBuilder gb, Mats m, Vector3 p, float y, bool rot)
        {
            float hx = rot ? 0.4f : 0.8f, hz = rot ? 0.8f : 0.4f;
            gb.Box(new Vector3(p.x - hx, y + 0.72f, p.z - hz), new Vector3(p.x + hx, y + 0.77f, p.z + hz), m.wood, true, 1f);
            for (int i = 0; i < 4; i++)
            {
                float lx = p.x + (i % 2 == 0 ? -hx + 0.05f : hx - 0.05f), lz = p.z + (i < 2 ? -hz + 0.05f : hz - 0.05f);
                gb.Box(new Vector3(lx - 0.03f, y, lz - 0.03f), new Vector3(lx + 0.03f, y + 0.72f, lz + 0.03f), m.metal, false, 1f);
            }
        }

        static void Blood(Mats m, Transform parent, Vector3 pos, float size)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(q.GetComponent<Collider>());
            q.name = "Sang";
            q.transform.SetParent(parent, false);
            q.transform.position = pos;
            q.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            q.transform.localScale = new Vector3(size, size * Random.Range(0.6f, 1.4f), 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m.blood;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void EmergencyLights(Tower t, GeometryBuilder gb, Mats m, int f, float y, Transform parent)
        {
            for (int i = 0; i < 2; i++)
            {
                var cell = new Vector2Int(Random.Range(0, Tower.N), Random.Range(0, Tower.N));
                var p = Tower.CellCenter(f, cell) + new Vector3(0, 3.45f, 0);
                gb.Box(p - new Vector3(0.15f, 0.08f, 0.08f), p + new Vector3(0.15f, 0.08f, 0.08f), m.emergency, false, 1f);
                var go = new GameObject("LumiereSecours");
                go.transform.SetParent(parent, false);
                go.transform.position = p - new Vector3(0, 0.2f, 0);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.18f, 0.06f);
                l.range = 7f;
                l.intensity = 1.2f;
                l.shadows = LightShadows.None;
                go.AddComponent<FlickerLight>();
            }
        }
    }
}
