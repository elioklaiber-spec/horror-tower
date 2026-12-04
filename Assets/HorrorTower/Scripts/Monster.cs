using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorTower
{
    /// <summary>
    /// Créature décharnée de 2,3 m aux yeux rouges lumineux. Erre au hasard de pièce en pièce ;
    /// quand elle repère le joueur, elle hurle puis le poursuit.
    /// </summary>
    public enum MonsterKind { Rodeur, Rampant, Geant, Aveugle, Spectre, Araignee }

    public class Monster : MonoBehaviour
    {
        enum St { Wander, Alert, Chase, Dead }
        St st = St.Wander;

        public int floor;
        public MonsterKind kind;
        Tower T;
        int hp = 3;
        float wanderSpeed = 1.4f, chaseSpeed = 4.7f, darkRange = 18f, killDist = 1.35f;
        Transform body;
        static Material curSkin;
        readonly List<Renderer> allRenderers = new();
        float teleportT, flickerT;

        public static string KindName(MonsterKind k) => k switch
        {
            MonsterKind.Rampant => "Rampants",
            MonsterKind.Geant => "Géants",
            MonsterKind.Aveugle => "Aveugles",
            MonsterKind.Spectre => "Spectres",
            MonsterKind.Araignee => "Araignée géante",
            _ => "Rôdeurs"
        };

        static readonly Dictionary<string, Material> skinCache = new();
        static Material Skin(Mats m, Color tint, bool ghost)
        {
            string key = tint.ToString() + ghost;
            if (skinCache.TryGetValue(key, out var mat) && mat != null) return mat;
            mat = new Material((curSkin != null ? curSkin : m.skin)) { name = "Peau_" + key };
            mat.SetColor("_BaseColor", tint);
            if (ghost)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.12f, 0.14f, 0.16f));
            }
            skinCache[key] = mat;
            return mat;
        }
        readonly List<Vector2Int> path = new();
        Vector3 lastKnown;
        float stT, lostT, repathT, groanT, twitchT, seeT, idleT, curSpeed, phase, flinch;
        bool sees;
        Quaternion headTarget = Quaternion.identity;
        Transform spine, neck, head, lSh, rSh, lEl, rEl, lHip, rHip, lKnee, rKnee;
        AudioSource src;
        Light eyeLight;
        readonly List<Renderer> eyes = new();

        public bool Chasing => st == St.Chase || st == St.Alert;
        public Vector3 HeadPos => head.position;

        bool phantom; float phantomSpeed;

        /// <summary>Monstre « fantôme » sans IA ni collision, utilisé par les screamers.</summary>
        public static Monster CreatePhantom(Tower t, int floor, Transform parent, Mats m, float animSpeed = 6f)
        {
            var mo = Create(t, floor, Vector2Int.zero, parent, m);
            mo.phantom = true; mo.phantomSpeed = animSpeed;
            if (animSpeed > 0) mo.st = St.Chase;
            foreach (var c in mo.GetComponentsInChildren<Collider>()) c.enabled = false;
            return mo;
        }

        public static Monster Create(Tower t, int floor, Vector2Int cell, Transform parent, Mats m,
                                     MonsterKind kind = MonsterKind.Rodeur, bool variant = false)
        {
            var go = new GameObject("Monstre_" + kind) { layer = 2 }; // Ignore Raycast : ne bloque pas les lignes de vue
            go.transform.SetParent(parent, false);
            go.transform.position = Tower.CellCenter(floor, cell);
            go.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360f), 0);
            var mo = go.AddComponent<Monster>();
            mo.T = t; mo.floor = floor; mo.kind = kind;

            // caractéristiques selon l'espèce
            Color tint = Color.white; bool ghost = false; float scale = 1f;
            switch (kind)
            {
                case MonsterKind.Rampant: mo.hp = 2; mo.wanderSpeed = 1.8f; mo.chaseSpeed = 5.6f; mo.darkRange = 12f; tint = new Color(0.75f, 0.7f, 0.6f); scale = 0.95f; break;
                case MonsterKind.Geant: mo.hp = 7; mo.wanderSpeed = 1.1f; mo.chaseSpeed = 3.7f; mo.darkRange = 20f; mo.killDist = 1.9f; tint = new Color(0.45f, 0.4f, 0.4f); scale = 1.4f; break;
                case MonsterKind.Aveugle: mo.hp = 3; mo.wanderSpeed = 1.2f; mo.chaseSpeed = 6.2f; mo.darkRange = 0f; tint = new Color(0.85f, 0.7f, 0.68f); break;
                case MonsterKind.Araignee: mo.hp = 20; mo.wanderSpeed = 0.6f; mo.chaseSpeed = 4.4f; mo.darkRange = 45f; mo.killDist = 3.4f; tint = new Color(0.32f, 0.27f, 0.27f); break;
                case MonsterKind.Spectre: mo.hp = 2; mo.wanderSpeed = 1.6f; mo.chaseSpeed = 4.3f; mo.darkRange = 22f; tint = new Color(1.3f, 1.35f, 1.4f); ghost = true; scale = 1.05f; break;
            }
            if (variant)
            {
                // seconde apparition de l'espèce : plus coriace, plus rapide, autre teinte
                mo.hp += 1; mo.chaseSpeed *= 1.12f;
                tint *= new Color(0.8f, 0.95f, 0.75f);
            }
            var skin = Skin(m, tint, ghost);
            if (kind == MonsterKind.Araignee) mo.BuildSpider(m, skin); else mo.BuildBody(m, skin, scale);
            if (kind == MonsterKind.Aveugle)
            {
                foreach (var e in mo.eyes) e.enabled = false;     // orbites vides…
                mo.eyeLight.transform.localPosition = new Vector3(0, 0.0f, 0.3f); // …mais la gueule rougeoie
                mo.eyeLight.color = new Color(1f, 0.25f, 0.05f);
            }
            if (kind == MonsterKind.Spectre) mo.eyeLight.color = new Color(0.7f, 0.9f, 1f);

            var col = go.AddComponent<CapsuleCollider>();
            col.height = 2.2f * scale; col.radius = 0.4f * Mathf.Sqrt(scale); col.center = new Vector3(0, 1.1f * scale, 0);
            if (kind == MonsterKind.Rampant) { col.height = 1.3f; col.center = new Vector3(0, 0.65f, 0.3f); }
            if (kind == MonsterKind.Araignee)
            {
                col.direction = 2; col.height = 7f; col.radius = 1.8f; col.center = new Vector3(0, 2.2f, -0.6f);
                mo.eyeLight.range = 9f; mo.eyeLight.intensity = 6f;
            }
            mo.hp *= 25; // PV en points : une balle fait 25 dans le corps, 50 dans la tête
            // monstres agressifs : voient plus loin, courent plus vite, lâchent moins vite
            mo.darkRange *= 1.4f; mo.chaseSpeed *= 1.15f; mo.wanderSpeed *= 1.3f;
            mo.maxHp = mo.hp;
            mo.src = go.AddComponent<AudioSource>();
            mo.src.spatialBlend = 1f; mo.src.rolloffMode = AudioRolloffMode.Linear;
            mo.src.minDistance = 3f; mo.src.maxDistance = 55f; mo.src.dopplerLevel = 0f;
            mo.groanT = Random.Range(3f, 15f);
            return mo;
        }

        // ---------- boss : araignée géante ----------
        public int maxHp = 3;
        public float lastHitT = -99f;
        float attackCd;
        const float AttackCooldown = 1.1f;
        float AttackDamage => kind switch
        {
            MonsterKind.Rampant => 14f,
            MonsterKind.Geant => 45f,
            MonsterKind.Aveugle => 28f,
            MonsterKind.Spectre => 20f,
            MonsterKind.Araignee => 38f,
            _ => 24f
        };
        public void Freeze() { phantom = true; phantomSpeed = 0f; }
        public int Hp => hp;
        readonly List<Transform> legs = new();
        readonly List<Quaternion> legBase = new();

        void BuildSpider(Mats m, Material skin)
        {
            body = Parts.Pivot(transform, Vector3.zero, "Corps");
            curSkin = skin;
            var thorax = Parts.Pivot(body, new Vector3(0, 2.1f, 0), "Thorax");
            Parts.Part(PrimitiveType.Sphere, thorax, new Vector3(0, 0.3f, -2.4f), new Vector3(3.4f, 2.7f, 4f), Vector3.zero, skin);   // abdomen
            Parts.Part(PrimitiveType.Sphere, thorax, Vector3.zero, new Vector3(2.4f, 1.6f, 2.7f), Vector3.zero, skin);               // céphalothorax
            for (int i = 0; i < 14; i++) // épines sur l'abdomen
            {
                float a = i / 14f * Mathf.PI * 2f;
                var pos = new Vector3(Mathf.Cos(a) * 1.2f, 1.2f + Mathf.Sin(i * 1.7f) * 0.3f, -2.4f + Mathf.Sin(a) * 1.5f);
                Parts.Part(PrimitiveType.Cube, thorax, pos, new Vector3(0.08f, 0.6f, 0.08f), new Vector3(Mathf.Sin(a) * 30f, 0, -Mathf.Cos(a) * 30f), m.black);
            }
            spine = thorax;
            neck = Parts.Pivot(thorax, new Vector3(0, 0.35f, 1.25f), "Cou");
            head = BuildHead(neck, m, out eyeLight, eyes);
            head.localScale = Vector3.one * 3.2f;
            foreach (float sx in new[] { -1f, 1f }) // crochets
                Parts.Part(PrimitiveType.Cube, neck, new Vector3(sx * 0.35f, -0.55f, 0.6f), new Vector3(0.12f, 0.9f, 0.12f), new Vector3(-30, 0, sx * 12), m.teeth);
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                {
                    var hip = Parts.Pivot(thorax, new Vector3(side * 0.9f, 0, 0.9f - i * 0.6f), "Patte");
                    hip.localRotation = Quaternion.Euler(0, -side * (38f - i * 25f), 0);
                    Parts.Part(PrimitiveType.Capsule, hip, new Vector3(side * 1.3f, 0.8f, 0), new Vector3(0.28f, 1.5f, 0.28f), new Vector3(0, 0, -side * 58f), skin);
                    var knee = Parts.Pivot(hip, new Vector3(side * 2.6f, 1.6f, 0), "Genou");
                    Parts.Part(PrimitiveType.Capsule, knee, new Vector3(side * 0.45f, -1.85f, 0), new Vector3(0.2f, 1.95f, 0.2f), new Vector3(0, 0, side * 14f), skin);
                    Parts.Part(PrimitiveType.Cube, knee, new Vector3(side * 0.9f, -3.7f, 0), new Vector3(0.1f, 0.4f, 0.1f), Vector3.zero, m.black); // griffe
                    legs.Add(hip); legBase.Add(hip.localRotation);
                }
            // pivots factices pour le code commun aux autres espèces
            lSh = rSh = lEl = rEl = lHip = rHip = lKnee = rKnee = Parts.Pivot(body, Vector3.zero, "Factice");
            GetComponentsInChildren(true, allRenderers);
            curSkin = null;
        }

        void SpiderAnimate(float dt, float k)
        {
            phase += dt * (1f + curSpeed * 0.8f);
            bool moving = curSpeed > 0.1f;
            for (int i = 0; i < legs.Count; i++)
            {
                float side = i < 4 ? -1f : 1f;
                float ph = phase * 1.6f + i * Mathf.PI * 0.5f + (side > 0 ? Mathf.PI : 0f);
                float swing = moving ? Mathf.Sin(ph) * 18f : Mathf.Sin(Time.time * 2f + i) * 2f;
                float lift = moving ? Mathf.Max(0, Mathf.Cos(ph)) * 14f : 0f;
                legs[i].localRotation = legBase[i] * Quaternion.Euler(0, swing, side * lift);
            }
            spine.localPosition = new Vector3(0, 2.1f + Mathf.Sin(phase * 3.2f) * (moving ? 0.12f : 0.04f), 0);
            spine.localRotation = Quaternion.Euler(-flinch * 12f, Mathf.Sin(phase) * 3f * k, 0);
        }

        void BuildBody(Mats baseMats, Material skin, float scale)
        {
            body = Parts.Pivot(transform, Vector3.zero, "Corps");
            body.localScale = Vector3.one * scale;
            var m = baseMats;
            curSkin = skin;
            var root = body;
            spine = Parts.Pivot(root, new Vector3(0, 1.08f, 0), "Colonne");
            Parts.Part(PrimitiveType.Capsule, spine, new Vector3(0, 0.05f, 0), new Vector3(0.36f, 0.22f, 0.26f), Vector3.zero, (curSkin != null ? curSkin : m.skin));     // bassin
            Parts.Part(PrimitiveType.Capsule, spine, new Vector3(0, 0.45f, 0), new Vector3(0.46f, 0.38f, 0.3f), Vector3.zero, (curSkin != null ? curSkin : m.skin));      // torse
            for (int i = 0; i < 4; i++) // côtes saillantes
                Parts.Part(PrimitiveType.Cube, spine, new Vector3(0, 0.38f + i * 0.09f, 0.13f), new Vector3(0.34f - i * 0.02f, 0.025f, 0.05f), Vector3.zero, (curSkin != null ? curSkin : m.skin));
            Parts.Part(PrimitiveType.Sphere, spine, new Vector3(0, 0.6f, -0.12f), new Vector3(0.12f, 0.5f, 0.12f), Vector3.zero, (curSkin != null ? curSkin : m.skin));  // vertèbres

            neck = Parts.Pivot(spine, new Vector3(0, 0.82f, 0.05f), "Cou");
            Parts.Part(PrimitiveType.Capsule, neck, new Vector3(0, 0.06f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero, (curSkin != null ? curSkin : m.skin));
            head = BuildHead(neck, m, out eyeLight, eyes);
            var hb = new GameObject("TeteHitbox") { layer = 2 };
            hb.transform.SetParent(head, false);
            hb.transform.localPosition = new Vector3(0, 0.12f, 0);
            hb.AddComponent<SphereCollider>().radius = 0.2f;

            lSh = Parts.Pivot(spine, new Vector3(-0.3f, 0.72f, 0), "EpauleG");
            rSh = Parts.Pivot(spine, new Vector3(0.3f, 0.72f, 0), "EpauleD");
            foreach (var sh in new[] { lSh, rSh })
            {
                Parts.Part(PrimitiveType.Capsule, sh, new Vector3(0, -0.38f, 0), new Vector3(0.09f, 0.4f, 0.09f), Vector3.zero, (curSkin != null ? curSkin : m.skin));
                var el = Parts.Pivot(sh, new Vector3(0, -0.78f, 0), "Coude");
                Parts.Part(PrimitiveType.Capsule, el, new Vector3(0, -0.4f, 0), new Vector3(0.07f, 0.4f, 0.07f), Vector3.zero, (curSkin != null ? curSkin : m.skin));
                for (int i = -1; i <= 1; i++) // griffes
                    Parts.Part(PrimitiveType.Cube, el, new Vector3(i * 0.025f, -0.9f, 0.03f), new Vector3(0.012f, 0.22f, 0.012f), new Vector3(-20, 0, i * 8), m.teeth);
                if (sh == lSh) lEl = el; else rEl = el;
            }

            lHip = Parts.Pivot(root, new Vector3(-0.14f, 1.05f, 0), "HancheG");
            rHip = Parts.Pivot(root, new Vector3(0.14f, 1.05f, 0), "HancheD");
            foreach (var hip in new[] { lHip, rHip })
            {
                Parts.Part(PrimitiveType.Capsule, hip, new Vector3(0, -0.27f, 0), new Vector3(0.13f, 0.28f, 0.13f), Vector3.zero, (curSkin != null ? curSkin : m.skin));
                var kn = Parts.Pivot(hip, new Vector3(0, -0.54f, 0), "Genou");
                Parts.Part(PrimitiveType.Capsule, kn, new Vector3(0, -0.26f, 0), new Vector3(0.1f, 0.27f, 0.1f), Vector3.zero, (curSkin != null ? curSkin : m.skin));
                Parts.Part(PrimitiveType.Cube, kn, new Vector3(0, -0.5f, 0.07f), new Vector3(0.11f, 0.05f, 0.26f), Vector3.zero, (curSkin != null ? curSkin : m.skin));
                if (hip == lHip) lKnee = kn; else rKnee = kn;
            }
            GetComponentsInChildren(true, allRenderers);
            curSkin = null;
        }

        /// <summary>Tête (réutilisée pour les screamers).</summary>
        public static Transform BuildHead(Transform parent, Mats m, out Light light, List<Renderer> eyeList = null)
        {
            var head = Parts.Pivot(parent, new Vector3(0, 0.12f, 0.04f), "Tete");
            Parts.Part(PrimitiveType.Sphere, head, new Vector3(0, 0.14f, 0), new Vector3(0.28f, 0.38f, 0.31f), Vector3.zero, (curSkin != null ? curSkin : m.skin));
            Parts.Part(PrimitiveType.Sphere, head, new Vector3(0, -0.04f, 0.05f), new Vector3(0.2f, 0.24f, 0.22f), new Vector3(15, 0, 0), (curSkin != null ? curSkin : m.skin)); // mâchoire décrochée
            Parts.Part(PrimitiveType.Cube, head, new Vector3(0, 0.0f, 0.13f), new Vector3(0.15f, 0.2f, 0.06f), new Vector3(10, 0, 0), m.mouth);  // gueule béante
            for (int i = 0; i < 6; i++)
            {
                float x = -0.06f + i * 0.024f;
                Parts.Part(PrimitiveType.Cube, head, new Vector3(x, 0.085f, 0.155f), new Vector3(0.012f, 0.05f, 0.012f), new Vector3(0, 0, Random.Range(-15, 15)), m.teeth);
                Parts.Part(PrimitiveType.Cube, head, new Vector3(x, -0.085f, 0.15f), new Vector3(0.012f, 0.05f, 0.012f), new Vector3(0, 0, Random.Range(-15, 15)), m.teeth);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                Parts.Part(PrimitiveType.Sphere, head, new Vector3(sx * 0.07f, 0.2f, 0.115f), new Vector3(0.09f, 0.07f, 0.06f), Vector3.zero, m.mouth); // orbite
                var e = Parts.Part(PrimitiveType.Sphere, head, new Vector3(sx * 0.07f, 0.2f, 0.135f), new Vector3(0.045f, 0.035f, 0.03f), Vector3.zero, m.eye, false);
                eyeList?.Add(e.GetComponent<Renderer>());
            }
            var lg = Parts.Pivot(head, new Vector3(0, 0.2f, 0.32f), "LueurYeux");
            light = lg.gameObject.AddComponent<Light>();
            light.type = LightType.Point; light.color = new Color(1f, 0.05f, 0.02f);
            light.range = 3.5f; light.intensity = 2.5f; light.shadows = LightShadows.None;
            return head;
        }

        // ---------------------------------------------------------------

        void Update()
        {
            var g = HorrorGame.I;
            if (phantom) { curSpeed = phantomSpeed; Animate(Time.unscaledDeltaTime); return; }
            if (st == St.Dead || g == null || g.player == null) return;
            float dt = Time.deltaTime;
            flinch = Mathf.MoveTowards(flinch, 0, dt * 3f);
            attackCd -= dt;
            if (puppet) { PuppetUpdate(dt); return; }
            curSpeed = 0f;

            if (!g.Online && g.state != GameState.Playing && g.state != GameState.Dead) { Animate(dt); return; }

            // cible : le joueur vivant le plus proche (ou le plus proche visible) de l'étage
            Target tgt = null; float dist = 999f; bool sameFloor = false; bool seenAny = false;
            seeT -= dt;
            bool refresh = seeT <= 0; if (refresh) seeT = 0.15f;
            foreach (var t in g.Targets)
            {
                if (!t.Alive) continue;
                bool sf = Tower.FloorOf(t.Pos.y) == floor && Mathf.Abs(t.Pos.y - floor * Tower.FloorH) < 2.6f;
                if (!sf) continue;
                float d = Vector2.Distance(new Vector2(t.Pos.x, t.Pos.z), new Vector2(transform.position.x, transform.position.z));
                if (d < killDist && attackCd <= 0f)
                {
                    // coup de griffes : blesse au lieu de tuer d'un coup
                    attackCd = AttackCooldown;
                    flinch = 0f;
                    src.pitch = kind == MonsterKind.Araignee ? 0.5f : Random.Range(1.1f, 1.4f);
                    src.PlayOneShot(g.sGroan, 1f);
                    if (st == St.Wander) { st = St.Chase; lostT = 0; }
                    if (t.Local) { if (g.player.Damage(AttackDamage, transform.position)) { g.Kill(this); return; } }
                    else g.DamageRemote(t.Id, id, AttackDamage);
                }
                bool s = refresh ? CanSee(t, d) : (sees && t == curTarget);
                if ((s && (!seenAny || d < dist)) || (!seenAny && !s && d < dist))
                {
                    if (s) seenAny = true;
                    tgt = t; dist = d; sameFloor = true;
                }
            }
            if (refresh) sees = seenAny;
            curTarget = tgt;
            var p = tgt != null ? tgt.Pos : lastKnown;
            if (tgt == null) sees = false;

            if (kind == MonsterKind.Spectre) SpectreUpdate(g, p, sameFloor, dt);

            groanT -= dt;
            if (groanT <= 0)
            {
                groanT = Random.Range(8f, 22f);
                src.pitch = Random.Range(0.6f, 0.9f);
                src.PlayOneShot(g.sGroan, 0.5f);
            }

            switch (st)
            {
                case St.Wander:
                    if (sees) { Alert(p); break; }
                    if (path.Count == 0)
                    {
                        idleT -= dt;
                        if (idleT <= 0)
                        {
                            var me = Tower.CellOf(transform.position);
                            // souvent, il part rôder vers le joueur le plus proche, même sans l'avoir vu
                            var target = (tgt != null && Random.value < 0.45f) ? Tower.CellOf(tgt.Pos) : new Vector2Int(Random.Range(0, Tower.N), Random.Range(0, Tower.N));
                            SetPath(me, target);
                            idleT = Random.Range(0.5f, 3f);
                        }
                    }
                    else FollowPath(wanderSpeed, dt);
                    break;

                case St.Alert:
                    stT -= dt;
                    Face(p, dt, 720f);
                    if (stT <= 0) { st = St.Chase; lostT = 0; repathT = 0; }
                    break;

                case St.Chase:
                    if (sees) { lostT = 0; lastKnown = p; } else lostT += dt * (sameFloor ? 1f : 3f);
                    if (lostT > 16f) { st = St.Wander; path.Clear(); break; }
                    float spd = chaseSpeed;
                    var myCell = Tower.CellOf(transform.position);
                    var tCell = Tower.CellOf(lastKnown);
                    var goal = sameFloor ? p : lastKnown;
                    // on ne fonce en ligne droite que si le passage est vraiment libre (sinon : chemin par les portes)
                    if (((sees && dist < 14f) || (sameFloor && myCell == Tower.CellOf(p))) && ClearPath(goal))
                    {
                        path.Clear();
                        MoveTowards(goal, spd, dt);
                    }
                    else
                    {
                        repathT -= dt;
                        // on ne recalcule que si la cible a changé de pièce (sinon le monstre faisait demi-tour avant les portes)
                        if (path.Count == 0 || (tCell != pathGoal && repathT <= 0)) { repathT = 0.6f; SetPath(myCell, tCell); }
                        if (path.Count > 0) FollowPath(spd, dt);
                        else MoveTowards(lastKnown, spd, dt);
                    }
                    break;
            }
            Animate(dt);
        }

        bool CanSee(Target pl, float dist)
        {
            if (kind == MonsterKind.Aveugle)
            {
                // aveugle : ne voit rien, mais entend tout ce qui bouge
                float ms = pl.Speed;
                float hear = ms > 4.5f ? 22f : ms > 0.5f ? 7f : 2.2f;
                return dist < hear;
            }
            bool lit = pl.Lit;
            float range = lit ? 30f : darkRange;
            if (dist > range) return false;
            if (dist < 3.5f) return true; // trop près : il vous sent
            var eye = transform.position + Vector3.up * 2f;
            var to = pl.Eye - eye;
            if (dist > 9f && Vector3.Angle(transform.forward, new Vector3(to.x, 0, to.z)) > 80f && !lit) return false;
            if (dist > 9f && Vector3.Angle(transform.forward, new Vector3(to.x, 0, to.z)) > 120f) return false;
            if (Physics.Linecast(eye, pl.Eye, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.collider.transform == pl.Tr;
            return true;
        }

        // ---------- multijoueur ----------
        public int id;
        public bool puppet;          // client : le monstre est piloté par l'hôte
        Target curTarget;
        Vector3 netPos; float netYaw, netSpeed; bool hasNet;

        public byte NetState => (byte)st;
        public float NetSpeed => curSpeed;
        public bool Alive => st != St.Dead;

        public void SetNet(Vector3 pos, float yaw, byte state, float speed, bool alive)
        {
            if (st == St.Dead) return;
            if (!alive) { StartCoroutine(Die()); return; }
            if (!hasNet) { transform.position = pos; hasNet = true; }
            netPos = pos; netYaw = yaw; netSpeed = speed;
            var ns = (St)state;
            if (ns == St.Alert && st != St.Alert)
            {
                src.pitch = Random.Range(0.9f, 1.15f);
                src.PlayOneShot(HorrorGame.I.sScream, 1f);
            }
            st = ns;
        }

        void PuppetUpdate(float dt)
        {
            if (hasNet)
            {
                transform.position = Vector3.Lerp(transform.position, netPos, dt * 10f);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, netYaw, 0), dt * 10f);
            }
            curSpeed = netSpeed;
            if (kind == MonsterKind.Spectre)
            {
                flickerT -= dt;
                if (flickerT <= 0)
                {
                    bool vis = Random.value > 0.25f;
                    foreach (var r in allRenderers) if (r != null) r.enabled = vis;
                    eyeLight.enabled = vis;
                    flickerT = vis ? Random.Range(0.2f, 1.5f) : Random.Range(0.05f, 0.25f);
                }
            }
            groanT -= dt;
            if (groanT <= 0) { groanT = Random.Range(8f, 22f); src.pitch = Random.Range(0.6f, 0.9f); src.PlayOneShot(HorrorGame.I.sGroan, 0.5f); }
            Animate(dt);
        }

        public void Buff(float speedMul, int extraHp)
        {
            chaseSpeed *= speedMul; wanderSpeed *= Mathf.Sqrt(speedMul); hp += extraHp * 25;
        }

        // Le spectre clignote (devient par moments invisible) et se téléporte quand on ne le regarde pas.
        void SpectreUpdate(HorrorGame g, Vector3 p, bool sameFloor, float dt)
        {
            flickerT -= dt;
            if (flickerT <= 0)
            {
                bool vis = Random.value > (st == St.Chase ? 0.35f : 0.2f);
                foreach (var r in allRenderers) if (r != null) r.enabled = vis;
                eyeLight.enabled = vis;
                flickerT = vis ? Random.Range(0.2f, 1.5f) : Random.Range(0.05f, 0.25f);
            }
            if (st != St.Chase || !sameFloor) return;
            teleportT -= dt;
            bool looked = false;
            if (curTarget != null && curTarget.Local)
                looked = Vector3.Angle(g.player.cam.transform.forward, transform.position - g.player.EyePos) < 40f;
            if (teleportT <= 0 && !looked && !sees)
            {
                teleportT = Random.Range(4f, 8f);
                var pc = Tower.CellOf(p);
                var me = Tower.CellOf(transform.position);
                var route = T.Path(floor, me, pc);
                if (route.Count >= 3)
                {
                    var c = route[route.Count - 2]; // pièce voisine du joueur
                    transform.position = Tower.CellCenter(floor, c);
                    path.Clear();
                    src.pitch = 1.6f; src.PlayOneShot(g.sGroan, 0.6f);
                }
            }
        }

        /// <summary>Vrai si le corps du monstre peut aller en ligne droite jusqu'à la cible sans toucher un mur ni un meuble.</summary>
        bool ClearPath(Vector3 target)
        {
            var from = transform.position + Vector3.up * 0.9f;
            var to = new Vector3(target.x, from.y, target.z) - from;
            float d = to.magnitude;
            if (d < 0.5f) return true;
            if (!Physics.SphereCast(from, 0.38f, to / d, out var hit, d, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            var pl = HorrorGame.I.player;
            return pl != null && hit.collider.transform == pl.transform;
        }

        void Alert(Vector3 p)
        {
            st = St.Alert;
            stT = 0.75f;
            lastKnown = p;
            path.Clear();
            src.pitch = kind == MonsterKind.Araignee ? 0.45f : Random.Range(0.9f, 1.15f);
            src.PlayOneShot(HorrorGame.I.sScream, 1f);
            headTarget = Quaternion.Euler(-25, 0, Random.Range(-20, 20));
        }

        public void HearNoise(Vector3 pos, float radius)
        {
            if (st == St.Dead) return;
            if (Tower.FloorOf(pos.y) != floor || Vector3.Distance(pos, transform.position) > radius * 1.5f) return;
            lastKnown = pos;
            if (st == St.Wander) Alert(pos);
            else if (st == St.Chase) lostT = 0;
        }

        public void Hit(int dmg)
        {
            if (st == St.Dead) return;
            flinch = 1f;
            lastHitT = Time.time;
            if (puppet) { hp = Mathf.Max(1, hp - dmg); NetSession.I?.SendHit(id, dmg); return; } // estimation locale, l'hôte décide // l'hôte décide des dégâts
            hp -= dmg;
            if (hp <= 0) { StartCoroutine(Die()); return; }
            var p = HorrorGame.I.player.transform.position;
            if (st == St.Wander) Alert(p);
            lastKnown = p; lostT = 0;
        }

        IEnumerator Die()
        {
            st = St.Dead;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            src.pitch = 0.55f;
            src.PlayOneShot(HorrorGame.I.sScream, 1f);
            HorrorGame.I.monsters.Remove(this);
            float t = 0;
            var r0 = transform.rotation;
            var r1 = r0 * Quaternion.Euler(-85f, 0, Random.Range(-20f, 20f));
            while (t < 1f)
            {
                t += Time.deltaTime * 1.6f;
                transform.rotation = Quaternion.Slerp(r0, r1, t * t);
                eyeLight.intensity = Mathf.Lerp(2.5f, 0, t);
                yield return null;
            }
            eyeLight.enabled = false;
            foreach (var e in eyes) e.sharedMaterial = HorrorGame.I.mats.mouth;
        }

        // ---------- déplacement ----------
        Vector2Int pathGoal = new Vector2Int(-1, -1);

        void SetPath(Vector2Int from, Vector2Int to)
        {
            pathGoal = to;
            path.Clear();
            var route = T.Path(floor, from, to);
            // repasser par le centre de la pièce évite de couper à travers un mur…
            // …sauf si le monstre est déjà dans l'axe de la porte vers la pièce suivante
            bool onAxis = false;
            if (route.Count > 0)
            {
                Vector3 a = Tower.CellCenter(floor, from), b = Tower.CellCenter(floor, route[0]), p = transform.position;
                a.y = b.y = p.y = 0;
                var ab = b - a; float k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
                onAxis = Vector3.Distance(p, a + ab * k) < 0.5f;
            }
            if (!onAxis) path.Add(from);
            path.AddRange(route);
        }

        void FollowPath(float spd, float dt)
        {
            if (path.Count == 0) return;
            if (MoveTowards(Tower.CellCenter(floor, path[0]), spd, dt)) path.RemoveAt(0);
        }

        bool MoveTowards(Vector3 tgt, float spd, float dt)
        {
            var pos = transform.position;
            var d = new Vector3(tgt.x - pos.x, 0, tgt.z - pos.z);
            float dist = d.magnitude;
            if (dist < 0.25f) return true;
            Face(tgt, dt, 400f);
            spd *= 1f - flinch * 0.8f;
            pos += d / dist * Mathf.Min(spd * dt, dist);
            pos.y = floor * Tower.FloorH;
            transform.position = pos;
            curSpeed = spd;
            return dist < 0.3f;
        }

        void Face(Vector3 tgt, float dt, float degPerSec)
        {
            var d = tgt - transform.position; d.y = 0;
            if (d.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), degPerSec * dt);
        }

        // ---------- animation procédurale ----------
        void Animate(float dt)
        {
            bool chase = st == St.Chase;
            float k = Mathf.Clamp01(curSpeed / chaseSpeed);
            bool crawl = kind == MonsterKind.Rampant;
            if (kind == MonsterKind.Araignee) { SpiderAnimate(dt, k); goto Head; }
            bool moving = curSpeed > 0.1f;
            phase += dt * (1.5f + curSpeed * 1.7f);
            float amp = moving ? Mathf.Lerp(22f, 50f, k) : 0f;
            float sw = Mathf.Sin(phase) * amp;

            if (crawl)
            {
                // à quatre pattes : corps abaissé, cuisses en avant, genoux pliés, bras jusqu'au sol
                body.localPosition = new Vector3(0, -0.5f, 0.15f);
                lHip.localRotation = Quaternion.Euler(-60f + sw * 0.6f, 0, 0);
                rHip.localRotation = Quaternion.Euler(-60f - sw * 0.6f, 0, 0);
                lKnee.localRotation = Quaternion.Euler(110f, 0, 0);
                rKnee.localRotation = Quaternion.Euler(110f, 0, 0);
                spine.localRotation = Quaternion.Euler(78f + Mathf.Sin(phase * 2f) * 4f - flinch * 20f, Mathf.Sin(phase) * 8f, 0);
                neck.localRotation = Quaternion.Euler(-70f, 0, 0);
                lSh.localRotation = Quaternion.Euler(-78f - sw, 0, -10f);
                rSh.localRotation = Quaternion.Euler(-78f + sw, 0, 10f);
                lEl.localRotation = Quaternion.Euler(-10f, 0, 0);
                rEl.localRotation = Quaternion.Euler(-10f, 0, 0);
                goto Head;
            }
            lHip.localRotation = Quaternion.Euler(sw, 0, 0);
            rHip.localRotation = Quaternion.Euler(-sw, 0, 0);
            lKnee.localRotation = Quaternion.Euler(Mathf.Max(0, -Mathf.Sin(phase)) * amp * 1.2f, 0, 0);
            rKnee.localRotation = Quaternion.Euler(Mathf.Max(0, Mathf.Sin(phase)) * amp * 1.2f, 0, 0);

            float armBase = chase ? -75f : (st == St.Alert ? -40f : -5f);
            lSh.localRotation = Quaternion.Euler(armBase - sw * 0.6f, 0, -8f);
            rSh.localRotation = Quaternion.Euler(armBase + sw * 0.6f, 0, 8f);
            lEl.localRotation = Quaternion.Euler(chase ? -25f : -12f, 0, 0);
            rEl.localRotation = Quaternion.Euler(chase ? -25f : -12f, 0, 0);

            float lean = chase ? 38f : 18f;
            spine.localRotation = Quaternion.Euler(lean + Mathf.Sin(phase * 2f) * 3f - flinch * 25f, Mathf.Sin(phase) * 6f * k, 0);
            neck.localRotation = Quaternion.Euler(-lean * 0.7f, 0, 0);

        Head:
            twitchT -= dt;
            if (twitchT <= 0)
            {
                twitchT = Random.Range(0.25f, 2.5f);
                headTarget = Quaternion.Euler(Random.Range(-20f, 15f), Random.Range(-35f, 35f), Random.Range(-45f, 45f));
            }
            head.localRotation = Quaternion.Slerp(head.localRotation, headTarget, dt * 22f);
            eyeLight.intensity = (kind == MonsterKind.Araignee ? 2.5f : 1f) * (chase ? 3.5f : 2.5f);
        }
    }
}
