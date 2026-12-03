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
                    if (Random.value < 0.7f)
                    {
                        var p = ctr + new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f));
                        float drop = Random.value < 0.12f ? Random.Range(0.4f, 1.2f) : 0f; // néon décroché
                        t.lamps[f].Add(new Vector3(p.x, y + 3.58f - drop, p.z));
                        gb.Box(new Vector3(p.x - 0.6f, y + 3.6f - drop, p.z - 0.15f), new Vector3(p.x + 0.6f, y + 3.7f - drop, p.z + 0.15f), m.metal, false, 1f);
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

                    // gros mobilier dans les coins (les axes centraux restent libres pour les passages)
                    int props = Random.Range(0, 3);
                    for (int i = 0; i < props; i++)
                    {
                        float sx = Random.value < 0.5f ? -1 : 1, sz = Random.value < 0.5f ? -1 : 1;
                        var p = ctr + new Vector3(sx * Random.Range(2.6f, 3.4f), 0, sz * Random.Range(2.6f, 3.4f));
                        float r = Random.value;
                        if (r < 0.4f) Desk(gb, m, p, y, Random.value < 0.5f);
                        else if (r < 0.65f) Box(gb, m.metal, p, y, new Vector3(0.45f, 1.4f, 0.3f)); // armoire
                        else if (r < 0.85f)
                        {
                            Box(gb, m.wood, p, y, new Vector3(0.4f, 0.8f, 0.4f));
                            if (Random.value < 0.5f) Box(gb, m.wood, p + new Vector3(0.05f, 0.8f, -0.05f), y + 0.8f, new Vector3(0.35f, 0.7f, 0.35f), true);
                        }
                        else Box(gb, m.metal, p, y, new Vector3(0.3f, 0.9f, 0.3f)); // fût
                    }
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
