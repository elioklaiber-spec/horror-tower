using System.Collections.Generic;
using UnityEngine;

namespace HorrorTower
{
    /// <summary>
    /// Données logiques de l'immeuble : 10 étages de 100 m x 100 m découpés en une grille 10 x 10
    /// de pièces de 10 m. Chaque étage est un labyrinthe de pièces ; l'escalier vers l'étage supérieur
    /// est placé aléatoirement (et loin de celui de l'étage précédent).
    /// </summary>
    public class Tower
    {
        public const int N = 10;            // pièces par côté
        public const int Floors = 10;       // étages habitables (0 = RDC). Le toit est l'indice 10.
        public const float Cell = 10f;      // taille d'une pièce (m)
        public const float FloorH = 4f;     // hauteur d'étage (m)
        public const float Slab = 0.3f;     // épaisseur des dalles

        // Escalier : 20 marches dans une bande le long du bord sud de la pièce.
        public const float StairX0 = 1.2f, StairX1 = 8.6f, StairZ0 = 0.6f, StairZ1 = 3.4f;
        public const int StairSteps = 20;

        public readonly bool[,,] openE = new bool[Floors, N, N]; // passage (x,z) <-> (x+1,z)
        public readonly bool[,,] openN = new bool[Floors, N, N]; // passage (x,z) <-> (x,z+1)
        public readonly Vector2Int[] stair = new Vector2Int[Floors]; // escalier montant depuis l'étage f
        public Vector2Int spawn;
        /// <summary>Position des néons au plafond, par étage (remplie à la construction).</summary>
        public readonly List<Vector3>[] lamps = new List<Vector3>[Floors];

        static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        public Tower()
        {
            for (int f = 0; f < Floors; f++)
            {
                Vector2Int c; int guard = 0;
                do c = RandCell(); while (f > 0 && Manhattan(c, stair[f - 1]) < 6 && ++guard < 500);
                stair[f] = c;
            }
            int g2 = 0;
            do spawn = RandCell(); while (Manhattan(spawn, stair[0]) < 6 && ++g2 < 500);
            for (int f = 0; f < Floors; f++) { GenerateMaze(f); lamps[f] = new List<Vector3>(); }
        }

        static Vector2Int RandCell() => new Vector2Int(Random.Range(0, N), Random.Range(0, N));
        public static int Manhattan(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

        /// <summary>Pièce de l'étage f où débouche l'escalier venant d'en dessous (trou dans la dalle).</summary>
        public Vector2Int Hole(int f) => (f >= 1 && f <= Floors) ? stair[f - 1] : new Vector2Int(-99, -99);
        public bool IsStairCell(int f, Vector2Int c) => (f < Floors && c == stair[f]) || c == Hole(f);

        public static bool InGrid(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < N && c.y < N;
        public static Vector3 CellCenter(int f, Vector2Int c) => new Vector3((c.x + 0.5f) * Cell, f * FloorH, (c.y + 0.5f) * Cell);
        public static Vector2Int CellOf(Vector3 p) => new Vector2Int(
            Mathf.Clamp(Mathf.FloorToInt(p.x / Cell), 0, N - 1),
            Mathf.Clamp(Mathf.FloorToInt(p.z / Cell), 0, N - 1));
        public static int FloorOf(float y) => Mathf.Clamp(Mathf.FloorToInt((y + 0.8f) / FloorH), 0, Floors);

        // Le mur sud d'une pièce d'escalier (ou de trémie) reste fermé : la bande de l'escalier longe ce mur.
        bool Forbidden(int f, Vector2Int a, Vector2Int b)
        {
            if (a.x != b.x) return false;
            Vector2Int upper = a.y > b.y ? a : b;
            if (upper == stair[f]) return true;
            if (f > 0 && upper == stair[f - 1]) return true;
            return false;
        }

        void SetOpen(int f, Vector2Int a, Vector2Int b, bool v)
        {
            if (a.x != b.x) openE[f, Mathf.Min(a.x, b.x), a.y] = v;
            else openN[f, a.x, Mathf.Min(a.y, b.y)] = v;
        }

        public bool CanMove(int f, Vector2Int a, Vector2Int b)
        {
            if (f < 0 || f >= Floors || !InGrid(a) || !InGrid(b) || Manhattan(a, b) != 1) return false;
            return a.x != b.x ? openE[f, Mathf.Min(a.x, b.x), a.y] : openN[f, a.x, Mathf.Min(a.y, b.y)];
        }

        void GenerateMaze(int f)
        {
            var visited = new bool[N, N];
            var stack = new Stack<Vector2Int>();
            var start = RandCell();
            visited[start.x, start.y] = true;
            stack.Push(start);
            var options = new List<Vector2Int>(4);
            while (stack.Count > 0)
            {
                var c = stack.Peek();
                options.Clear();
                foreach (var d in Dirs)
                {
                    var n = c + d;
                    if (InGrid(n) && !visited[n.x, n.y] && !Forbidden(f, c, n)) options.Add(n);
                }
                if (options.Count == 0) { stack.Pop(); continue; }
                var next = options[Random.Range(0, options.Count)];
                SetOpen(f, c, next, true);
                visited[next.x, next.y] = true;
                stack.Push(next);
            }
            // Quelques ouvertures supplémentaires pour créer des boucles (fuir / être pris à revers).
            for (int x = 0; x < N; x++)
                for (int z = 0; z < N; z++)
                {
                    var c = new Vector2Int(x, z);
                    var e = c + Vector2Int.right;
                    if (InGrid(e) && !Forbidden(f, c, e) && Random.value < 0.28f) SetOpen(f, c, e, true);
                    var n = c + Vector2Int.up;
                    if (InGrid(n) && !Forbidden(f, c, n) && Random.value < 0.28f) SetOpen(f, c, n, true);
                }
        }

        /// <summary>Chemin BFS de pièce en pièce (exclut la pièce de départ).</summary>
        public List<Vector2Int> Path(int f, Vector2Int from, Vector2Int to)
        {
            var result = new List<Vector2Int>();
            if (from == to) return result;
            var prev = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            var q = new Queue<Vector2Int>();
            q.Enqueue(from);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                if (c == to) break;
                foreach (var d in Dirs)
                {
                    var n = c + d;
                    if (!prev.ContainsKey(n) && CanMove(f, c, n)) { prev[n] = c; q.Enqueue(n); }
                }
            }
            if (!prev.ContainsKey(to)) return result;
            for (var c = to; c != from; c = prev[c]) result.Add(c);
            result.Reverse();
            return result;
        }
    }
}
