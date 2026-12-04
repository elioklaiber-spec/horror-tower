using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HorrorTower
{
    public enum GameState { Menu, Playing, Paused, Escaping, Dead, Won }

    /// <summary>
    /// Point d'entrée : mettez ce composant sur un GameObject vide d'une scène vide (ou utilisez le
    /// menu « Horror Tower > Créer la scène de jeu »). Tout le reste est généré au lancement.
    /// </summary>
    public class HorrorGame : MonoBehaviour
    {
        public static HorrorGame I;

        // Réglages (sauvegardés)
        public static float Sensitivity = 1f, Volume = 1f, Brightness = 0.5f;

        [Tooltip("0 = immeuble différent à chaque partie")]
        public int seed = 0;

        [HideInInspector] public Tower tower;
        [HideInInspector] public PlayerController player;
        [HideInInspector] public Mats mats;
        [HideInInspector] public GameState state;
        [HideInInspector] public string prompt;
        public readonly List<Monster> monsters = new();

        [HideInInspector] public AudioClip sScream, sScream2, sGroan, sGun, sStep, sDrone, sBuzz, sClick, sRotor, sHeart;

        public Transform LevelRoot { get; private set; }
        [HideInInspector] public MonsterKind[] floorKinds;
        [HideInInspector] public bool[] floorVariant;
        [HideInInspector] public Vector2Int heliCell;
        Texture2D[] minimaps;
        public bool AnyChasing { get; private set; }
        public bool InMenu => state == GameState.Menu || state == GameState.Paused;

        string msg; float msgT, flash, endT;
        int lastScreamer = -1;
        bool optionsPage;
        Vignette vignette; ChromaticAberration chroma; ColorAdjustments colorAdj;
        GUIStyle big, title, small, center, button;

        void Awake()
        {
            I = this;
            gameObject.AddComponent<NetSession>();
            skinChoice = PlayerPrefs.GetInt("ht_skin", 0);
            pseudo = PlayerPrefs.GetString("ht_name", "Joueur" + Random.Range(100, 999));
            Sensitivity = PlayerPrefs.GetFloat("ht_sens", 1f);
            Volume = PlayerPrefs.GetFloat("ht_vol", 1f);
            Brightness = PlayerPrefs.GetFloat("ht_bright", 0.5f);
            SetupRendering();
            mats = new Mats();
            sScream = ProcAudio.Scream("Cri", 420f, 1.7f, 1);
            sScream2 = ProcAudio.Scream("Cri2", 300f, 1.3f, 5);
            sGroan = ProcAudio.Scream("Grognement", 110f, 2.2f, 2);
            sGun = ProcAudio.Gunshot();
            sStep = ProcAudio.Step();
            sDrone = ProcAudio.Drone();
            sBuzz = ProcAudio.Buzz();
            sClick = ProcAudio.Click();
            sRotor = ProcAudio.Rotor();
            sHeart = ProcAudio.Heartbeat();
            NewGame(true);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-htplay") >= 0) { StartPlaying(); if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-htroof") >= 0) player.Warp(new Vector3(50f, Tower.Floors * Tower.FloorH + 0.1f, 36f), 0f); boss.Freeze(); if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-htcorner") >= 0) player.Warp(player.transform.position, 45f); } // test direct (boss figé)
            var args = System.Environment.GetCommandLineArgs();
            int oi = System.Array.IndexOf(args, "-htonline");
            if (oi >= 0 && oi + 1 < args.Length) { pseudo = args[oi + 1]; onlinePage = "lobby"; GetComponent<NetSession>().Search(pseudo, skinChoice); }
        }

        // ---------- multijoueur ----------
        public readonly List<Monster> allMonsters = new();          // indexés par id (stable)
        public readonly List<Target> Targets = new();
        readonly Dictionary<ulong, RemotePlayer> remotes = new();
        readonly Target localTarget = new Target { Local = true };
        public bool Online => NetSession.I != null && NetSession.I.InGame;
        public bool LocalAlive => state != GameState.Dead;
        int onlineCount = 1;
        bool loggedRemote;
        string onlinePage; // null, "pseudo", "lobby"
        string pseudo;
        int skinChoice;
        SkinPreview preview;

        // sélecteur de tenue avec aperçu 3D tournant
        void SkinSelector(float cx, float y, float w)
        {
            if (preview == null) preview = SkinPreview.Create(mats);
            preview.Show(skinChoice);
            float pw = 240, ph = 300;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(cx - pw / 2, y, pw, ph), preview.rt);
            var bs = new GUIStyle(button) { fontSize = 28 };
            if (GUI.Button(new Rect(cx - pw / 2 - 60, y + ph / 2 - 26, 52, 52), "<", bs)) { skinChoice = (skinChoice + Skins.Count - 1) % Skins.Count; SaveSkin(); }
            if (GUI.Button(new Rect(cx + pw / 2 + 8, y + ph / 2 - 26, 52, 52), ">", bs)) { skinChoice = (skinChoice + 1) % Skins.Count; SaveSkin(); }
            GUI.Label(new Rect(cx - 200, y + ph + 6, 400, 30), "Tenue : " + Skins.Names[skinChoice], center);
        }

        void SaveSkin()
        {
            PlayerPrefs.SetInt("ht_skin", skinChoice);
            if (player != null) player.SetSkin(skinChoice);
            if (this.player != null && player != null) player.PlayClick();
        }

        void HidePreview() { if (preview != null) { Destroy(preview.gameObject); preview = null; } }

        public Monster MonsterById(int id) => id >= 0 && id < allMonsters.Count ? allMonsters[id] : null;
        public List<RemotePlayer> RemoteStates() => new List<RemotePlayer>(remotes.Values);

        public void ApplyRemote(ulong id, Vector3 pos, float yaw, float pitch, byte item, bool lit, bool alive, byte hp)
        {
            if (remotes.TryGetValue(id, out var rp) && rp != null)
            {
                if (!loggedRemote) { loggedRemote = true; Debug.Log($"HT REMOTE {rp.playerName} pos={pos}"); }
                rp.SetNet(pos, yaw, pitch, item, lit, alive);
                rp.hp = hp;
            }
        }

        public void RemoteLeft(ulong id)
        {
            if (remotes.TryGetValue(id, out var rp) && rp != null)
            {
                Show(rp.playerName + " a quitté la partie", 3f);
                Destroy(rp.gameObject);
            }
            remotes.Remove(id);
        }

        public void DamageRemote(ulong victim, int monsterId, float dmg)
        {
            // l'hôte prévient le coéquipier touché ; c'est lui qui gère ses PV et sa mort
            if (remotes.TryGetValue(victim, out var rp) && rp != null && rp.alive)
                NetSession.I?.SendDamage(victim, monsterId, dmg);
        }

        public void StartOnline(int s, List<ulong> ids, List<string> nms, List<int> sks, ulong localId, bool isHost)
        {
            onlinePage = null;
            onlineCount = ids.Count;
            int myIndex = Mathf.Max(0, ids.IndexOf(localId));
            NewGame(false, s, ids.Count, myIndex);
            for (int i = 0; i < ids.Count; i++)
            {
                if (ids[i] == localId) continue;
                var pos = SpawnPos(i);
                remotes[ids[i]] = RemotePlayer.Create(LevelRoot, ids[i], nms[i], sks[i], mats, pos);
            }
            foreach (var m in allMonsters) m.puppet = !isHost;
            Show($"Partie à {ids.Count} joueurs. Restez groupés… ou pas.", 6f);
        }

        Vector3 SpawnPos(int index)
        {
            var off = new Vector3((index % 2) * 1.6f - 0.8f, 0, (index / 2) * 1.6f - 0.8f);
            return Tower.CellCenter(0, tower.spawn) + off + Vector3.up * 0.1f;
        }

        public void OnlineFailed(string why)
        {
            onlinePage = null;
            if (state != GameState.Menu) NewGame(true);
            Show(why, 5f);
        }

        void LeaveOnline()
        {
            NetSession.I?.Leave();
            onlinePage = null;
            NewGame(true);
        }

        public void TeamEscape(bool iBoarded)
        {
            var heli = LevelRoot != null ? LevelRoot.GetComponentInChildren<Helicopter>() : null;
            if (heli != null) heli.NetEscape(iBoarded);
        }

        void NewGame(bool toMenu) => NewGame(toMenu, 0, 1, 0);

        void NewGame(bool toMenu, int forcedSeed, int players, int myIndex)
        {
            StopAllCoroutines();
            Time.timeScale = 1f; Time.fixedDeltaTime = 0.02f;
            AudioListener.pause = false;
            if (LevelRoot != null) Destroy(LevelRoot.gameObject);
            monsters.Clear();
            allMonsters.Clear();
            remotes.Clear();
            flash = 0; msgT = 0; optionsPage = false;
            onlineCount = players;
            Random.InitState(forcedSeed != 0 ? forcedSeed : seed != 0 ? seed : System.Environment.TickCount);

            tower = new Tower();
            LevelRoot = new GameObject("Immeuble").transform;
            TowerBuilder.Build(tower, mats, LevelRoot);
            LevelRoot.gameObject.AddComponent<PowerSurge>();

            var pgo = new GameObject("Joueur");
            pgo.transform.SetParent(LevelRoot, false);
            pgo.transform.position = players > 1 ? SpawnPos(myIndex) : Tower.CellCenter(0, tower.spawn) + Vector3.up * 0.1f;
            pgo.transform.rotation = Quaternion.Euler(0, Random.Range(0, 4) * 90f, 0);
            player = pgo.AddComponent<PlayerController>();
            player.Init(mats);
            player.SetSkin(skinChoice);

            // une espèce de monstre différente par étage (chaque espèce revient une fois, en variante plus coriace)
            var kinds = new List<MonsterKind>();
            var pool = new[] { MonsterKind.Rodeur, MonsterKind.Rampant, MonsterKind.Geant, MonsterKind.Aveugle, MonsterKind.Spectre };
            for (int pass = 0; pass < 2; pass++)
            {
                var shuffled = new List<MonsterKind>(pool);
                for (int i = shuffled.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]); }
                if (kinds.Count > 0 && shuffled[0] == kinds[kinds.Count - 1]) (shuffled[0], shuffled[1]) = (shuffled[1], shuffled[0]);
                kinds.AddRange(shuffled);
            }
            floorKinds = kinds.ToArray();
            floorVariant = new bool[Tower.Floors];
            for (int f = 5; f < Tower.Floors; f++) floorVariant[f] = true;
            minimaps = new Texture2D[Tower.Floors + 1];

            for (int f = 0; f < Tower.Floors; f++)
            {
                int count = 3 + f / 2; // plus de monstres par étage
                if (floorKinds[f] == MonsterKind.Geant) count = Mathf.Max(2, count - 1);
                // plus on est nombreux, plus c'est dur : davantage de monstres, plus rapides, plus résistants
                count = Mathf.RoundToInt(count * (1f + 0.35f * (players - 1)));
                for (int i = 0; i < count; i++)
                {
                    Vector2Int c; int guard = 0;
                    do c = new Vector2Int(Random.Range(0, Tower.N), Random.Range(0, Tower.N));
                    while ((tower.IsStairCell(f, c) || (f == 0 && Tower.Manhattan(c, tower.spawn) < 4)) && ++guard < 200);
                    var mo = Monster.Create(tower, f, c, LevelRoot, mats, floorKinds[f], floorVariant[f]);
                    if (players > 1) mo.Buff(1f + 0.06f * (players - 1), players >= 4 ? 1 : 0);
                    mo.id = allMonsters.Count;
                    allMonsters.Add(mo);
                    monsters.Add(mo);
                }
                for (int i = 0; i < 2; i++)
                {
                    var c = new Vector2Int(Random.Range(0, Tower.N), Random.Range(0, Tower.N));
                    if (tower.IsStairCell(f, c)) continue;
                    var pos = Tower.CellCenter(f, c) + new Vector3(Random.value < 0.5f ? -3.5f : 3.5f, 0, Random.value < 0.5f ? -1.5f : 1.5f);
                    AmmoPickup.Create(LevelRoot, pos, mats);
                }
                // médicaments cachés dans quelques pièces de l'étage
                for (int i = 0; i < 2 + (f % 3 == 0 ? 1 : 0); i++)
                {
                    var c = new Vector2Int(Random.Range(0, Tower.N), Random.Range(0, Tower.N));
                    if (tower.IsStairCell(f, c)) continue;
                    var pos = Tower.CellCenter(f, c) + new Vector3(Random.value < 0.5f ? -1.1f : 1.1f, 0, Random.value < 0.5f ? -1.1f : 1.1f);
                    MedkitPickup.Create(LevelRoot, pos, mats);
                }
            }
            Helicopter.Create(tower, mats, LevelRoot);
            // le toit (étage 11) : vide, gardé par l'araignée géante au centre
            boss = Monster.Create(tower, Tower.Floors, new Vector2Int(4, 4), LevelRoot, mats, MonsterKind.Araignee);
            boss.transform.position = new Vector3(50f, Tower.Floors * Tower.FloorH, 50f);
            if (players > 1) boss.Buff(1f, 12 * (players - 1));
            boss.maxHp = boss.Hp;
            boss.id = allMonsters.Count; allMonsters.Add(boss); monsters.Add(boss);
            // à partir d'ici chaque joueur a son propre hasard : lampes, screamers, coupures… à des moments différents
            Random.InitState(System.Environment.TickCount ^ (myIndex * 7919 + 13));

            if (toMenu) { state = GameState.Menu; SetCursor(false); }
            else StartPlaying();
        }

        void StartPlaying()
        {
            HidePreview();
            state = GameState.Playing;
            SetCursor(true);
            Show("Rez-de-chaussée. Trouvez les escaliers (panneaux verts) et montez jusqu'à l'hélicoptère sur le toit.", 7f);
        }

        static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Pause()
        {
            state = GameState.Paused;
            optionsPage = false;
            player.StopFocus();
            if (!Online) { Time.timeScale = 0f; AudioListener.pause = true; } // en ligne, le monde continue
            SetCursor(false);
        }

        void Resume()
        {
            state = GameState.Playing;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SetCursor(true);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void SetupRendering()
        {
            // Quasi aucune lumière ambiante : on voit surtout ce que la lampe (ou les yeux des monstres) éclaire.
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.black;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.enabled = false;
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);

            var vgo = new GameObject("PostProcess");
            vgo.transform.SetParent(transform, false);
            var vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 100;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = p.Add<Bloom>(true); bloom.intensity.Override(1.1f); bloom.threshold.Override(0.9f); bloom.scatter.Override(0.7f);
            vignette = p.Add<Vignette>(true); vignette.intensity.Override(0.42f); vignette.smoothness.Override(0.55f); vignette.color.Override(Color.black);
            var grain = p.Add<FilmGrain>(true); grain.type.Override(FilmGrainLookup.Medium4); grain.intensity.Override(0.5f); grain.response.Override(0.8f);
            chroma = p.Add<ChromaticAberration>(true); chroma.intensity.Override(0.15f);
            var tm = p.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            colorAdj = p.Add<ColorAdjustments>(true); colorAdj.saturation.Override(-25f); colorAdj.contrast.Override(12f); colorAdj.postExposure.Override(0.6f);
            vol.sharedProfile = p;
            ApplySettings();
        }

        void ApplySettings()
        {
            AudioListener.volume = Volume;
            // Très faible lumière ambiante bleutée : on devine les formes proches, sans plus.
            float amb = Mathf.Lerp(0.12f, 0.45f, Brightness); // plus clair : on distingue les pièces même sans lampe
            RenderSettings.ambientLight = new Color(0.6f, 0.65f, 0.8f) * amb;
            RenderSettings.ambientIntensity = 1f;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(RenderSettings.ambientLight);
            RenderSettings.ambientProbe = sh;
            RenderSettings.fogDensity = Mathf.Lerp(0.03f, 0.014f, Brightness);
            if (colorAdj != null) colorAdj.postExposure.value = Mathf.Lerp(0.7f, 1.4f, Brightness);
            PlayerPrefs.SetFloat("ht_sens", Sensitivity);
            PlayerPrefs.SetFloat("ht_vol", Volume);
            PlayerPrefs.SetFloat("ht_bright", Brightness);
        }

        float focusFx;
        public void SetFocusFX(float k) => focusFx = k;

        public void Show(string text, float dur = 3f) { msg = text; msgT = dur; }

        public void Noise(Vector3 pos, float radius)
        {
            if (Online && !NetSession.I.IsHost) { NetSession.I.SendNoise(pos, radius); return; }
            NoiseLocal(pos, radius);
        }

        public void NoiseLocal(Vector3 pos, float radius)
        {
            foreach (var m in monsters) m.HearNoise(pos, radius);
        }

        // ------------------------------------------------------------------
        // Screamers : un différent à chaque coupure de la lampe
        // ------------------------------------------------------------------
        public void Screamer()
        {
            int v;
            do v = Random.Range(0, 4); while (v == lastScreamer);
            lastScreamer = v;
            switch (v)
            {
                case 0: StartCoroutine(ScreamerFace()); break;
                case 1: StartCoroutine(ScreamerRush()); break;
                case 2: StartCoroutine(ScreamerCeiling()); break;
                default: StartCoroutine(ScreamerSilhouette()); break;
            }
        }

        void Jolt(float pitch, AudioClip clip = null)
        {
            player.PlayOneShot(clip != null ? clip : sScream, 1f, pitch);
            player.Shake(1f);
            flash = 1f;
        }

        Transform ScreamHead(Vector3 localPos, Vector3 euler, float scale)
        {
            var face = new GameObject("Screamer").transform;
            face.SetParent(player.cam.transform, false);
            face.localPosition = localPos;
            face.localRotation = Quaternion.Euler(euler);
            face.localScale = Vector3.one * scale;
            var head = Monster.BuildHead(face, mats, out var l);
            l.range = 2f; l.intensity = 4f;
            head.gameObject.AddComponent<Jitter>();
            return face;
        }

        // 1. Le visage collé à l'écran
        IEnumerator ScreamerFace()
        {
            var face = ScreamHead(new Vector3(0, -0.2f, 0.42f), new Vector3(-10, 180, 0), 1.3f);
            Jolt(Random.Range(0.85f, 1.1f));
            yield return new WaitForSecondsRealtime(0.85f);
            Destroy(face.gameObject);
        }

        // 2. Un monstre surgit au bout du faisceau et fonce sur le joueur
        IEnumerator ScreamerRush()
        {
            var cam = player.cam.transform;
            var fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            float d = 8f;
            if (Physics.Raycast(cam.position, fwd, out var hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                d = Mathf.Max(2.5f, hit.distance - 0.6f);
            int floor = Tower.FloorOf(player.transform.position.y);
            var ph = Monster.CreatePhantom(tower, floor, LevelRoot, mats);
            var feet = player.transform.position;
            ph.transform.position = new Vector3(feet.x, feet.y, feet.z) + fwd * d;
            ph.transform.rotation = Quaternion.LookRotation(-fwd);
            player.PlayOneShot(sScream2, 1f, 1.2f);
            float speed = 16f;
            while (ph != null)
            {
                var to = player.transform.position - ph.transform.position; to.y = 0;
                if (to.magnitude < 0.9f) break;
                ph.transform.position += to.normalized * speed * Time.unscaledDeltaTime;
                ph.transform.rotation = Quaternion.LookRotation(to);
                yield return null;
            }
            Jolt(0.9f);
            if (ph != null) Destroy(ph.gameObject);
            var face = ScreamHead(new Vector3(0, -0.15f, 0.35f), new Vector3(-5, 180, 0), 1.5f);
            yield return new WaitForSecondsRealtime(0.35f);
            Destroy(face.gameObject);
        }

        // 3. Une tête à l'envers tombe du plafond devant les yeux
        IEnumerator ScreamerCeiling()
        {
            var face = ScreamHead(new Vector3(0, 0.9f, 0.5f), new Vector3(0, 180, 180), 1.4f);
            player.PlayOneShot(sClick, 1f, 0.4f);
            float t = 0;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.12f;
                face.localPosition = Vector3.Lerp(new Vector3(0, 0.9f, 0.5f), new Vector3(0, 0.12f, 0.4f), t);
                yield return null;
            }
            Jolt(Random.Range(0.7f, 0.85f), sScream2);
            float swing = 0;
            while (swing < 1f)
            {
                swing += Time.unscaledDeltaTime;
                face.localPosition = new Vector3(Mathf.Sin(swing * 14f) * 0.04f * (1 - swing), 0.12f, 0.4f);
                yield return null;
            }
            Destroy(face.gameObject);
        }

        // 4. Une silhouette immobile dans la lumière… la lampe coupe, elle a disparu… puis elle hurle derrière vous
        IEnumerator ScreamerSilhouette()
        {
            var cam = player.cam.transform;
            var fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            float d = 4.5f;
            if (Physics.Raycast(cam.position, fwd, out var hit, 4.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                d = Mathf.Max(1.8f, hit.distance - 0.5f);
            int floor = Tower.FloorOf(player.transform.position.y);
            var ph = Monster.CreatePhantom(tower, floor, LevelRoot, mats, 0f);
            ph.transform.position = player.transform.position + fwd * d;
            ph.transform.rotation = Quaternion.LookRotation(-fwd);
            player.PlayOneShot(sGroan, 0.7f, 0.5f);
            yield return new WaitForSecondsRealtime(1.1f);
            player.Blackout(0.35f);
            yield return new WaitForSecondsRealtime(0.15f);
            Destroy(ph.gameObject);
            yield return new WaitForSecondsRealtime(0.9f);
            var face = ScreamHead(new Vector3(0.28f, -0.1f, 0.3f), new Vector3(0, 230, 0), 1.3f);
            Jolt(1.15f);
            yield return new WaitForSecondsRealtime(0.6f);
            Destroy(face.gameObject);
        }

        // ------------------------------------------------------------------

        public void Kill(Monster m)
        {
            if (state != GameState.Playing && state != GameState.Paused) return;
            optionsPage = false;
            state = GameState.Dead;
            endT = Time.unscaledTime;
            player.Freeze();
            if (m != null) player.LookAtPoint(m.HeadPos);
            player.PlayOneShot(sScream, 1f, 0.8f);
            player.Shake(1.2f);
            flash = 1f;
            SetCursor(false);
        }

        public void Win()
        {
            state = GameState.Won;
            endT = Time.unscaledTime;
            SetCursor(false);
        }

        void Update()
        {
            float udt = Time.unscaledDeltaTime;
            if (state != GameState.Paused) msgT -= udt;
            flash = Mathf.MoveTowards(flash, 0, udt * 1.5f);

            AnyChasing = false;
            foreach (var m in monsters) if (m.Chasing) { AnyChasing = true; break; }

            // cibles des monstres : moi + mes coéquipiers
            Targets.Clear();
            if (player != null)
            {
                localTarget.Id = NetSession.I != null ? NetSession.I.LocalId : 0;
                localTarget.Tr = player.transform;
                localTarget.Pos = player.transform.position;
                localTarget.Eye = player.EyePos;
                localTarget.Lit = player.AnyLightOn;
                localTarget.Speed = player.MoveSpeed;
                localTarget.Alive = state == GameState.Playing || state == GameState.Paused || state == GameState.Escaping;
                Targets.Add(localTarget);
            }
            foreach (var rp in remotes.Values) if (rp != null) Targets.Add(rp.target);

            if (vignette != null)
            {
                vignette.color.value = Color.Lerp(Color.black, new Color(0.6f, 0f, 0f), Mathf.Max(flash, state == GameState.Dead ? 1f : 0f));
                vignette.intensity.value = 0.42f + flash * 0.25f + focusFx * 0.15f;
                chroma.intensity.value = 0.15f + flash * 0.85f + focusFx * 0.6f;
                colorAdj.saturation.value = Mathf.Lerp(-25f, -85f, focusFx);
                colorAdj.colorFilter.value = Color.Lerp(Color.white, new Color(0.8f, 0.9f, 1f), focusFx);
            }

            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (state == GameState.Playing) Pause();
                else if (state == GameState.Paused) { if (optionsPage) optionsPage = false; else Resume(); }
                else if (state == GameState.Menu && optionsPage) optionsPage = false;
                else if (state == GameState.Menu && onlinePage != null) { if (onlinePage == "lobby") NetSession.I.Leave(); onlinePage = null; }
            }
            if (!Online && (state == GameState.Dead || state == GameState.Won) && Time.unscaledTime - endT > 1.5f && kb.rKey.wasPressedThisFrame)
                NewGame(false);
        }

        void LateUpdate() { if (shownPrompt) { prompt = null; shownPrompt = false; } }
        bool shownPrompt;

        // ------------------------------------------------------------------
        // Interface
        // ------------------------------------------------------------------
        void Styles()
        {
            if (big != null) return;
            big = new GUIStyle(GUI.skin.label) { fontSize = 46, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            title = new GUIStyle(GUI.skin.label) { fontSize = 72, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            center = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
            small = new GUIStyle(GUI.skin.label) { fontSize = 18 };
            var bg = new Texture2D(1, 1); bg.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.08f, 0.85f)); bg.Apply();
            var bgHover = new Texture2D(1, 1); bgHover.SetPixel(0, 0, new Color(0.35f, 0.03f, 0.03f, 0.95f)); bgHover.Apply();
            button = new GUIStyle(GUI.skin.button) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            button.normal.background = bg; button.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
            button.hover.background = bgHover; button.hover.textColor = Color.white;
            button.active.background = bgHover; button.active.textColor = Color.white;
        }

        void Dim(float a)
        {
            GUI.color = new Color(0, 0, 0, a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        float btnX = -1f;
        Texture2D menuArt;
        float lightningT = 4f, lightning;

        void DrawMenuArt(float w, float h)
        {
            if (menuArt == null) menuArt = MenuArt.Paint();
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0, 0, w, h), menuArt, ScaleMode.ScaleAndCrop);
            // éclairs de temps en temps
            if (Event.current.type == EventType.Repaint)
            {
                lightningT -= Time.unscaledDeltaTime;
                if (lightningT <= 0) { lightning = 1f; lightningT = Random.Range(6f, 14f); }
                lightning = Mathf.MoveTowards(lightning, 0, Time.unscaledDeltaTime * 3f);
            }
            float fl = lightning * (Mathf.PerlinNoise(Time.unscaledTime * 30f, 1f) > 0.4f ? 1f : 0.3f);
            if (fl > 0.01f) { GUI.color = new Color(0.75f, 0.8f, 1f, fl * 0.3f); GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture); }
            // assombrit le côté gauche pour lire le menu
            for (int i = 0; i < 16; i++)
            {
                GUI.color = new Color(0, 0, 0, 0.06f);
                GUI.DrawTexture(new Rect(0, 0, w * 0.45f * (1f - i / 16f), h), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
        }

        bool Btn(ref float y, string label)
        {
            float w = 340f;
            bool r = GUI.Button(new Rect(btnX >= 0 ? btnX : (Screen.width - w) / 2, y, w, 52), label, button);
            if (r && player != null) player.PlayClick();
            y += 64f;
            return r;
        }

        float Slider(ref float y, string label, float v, float min, float max)
        {
            float w = 340f, x = (Screen.width - w) / 2;
            GUI.color = new Color(0.8f, 0.8f, 0.8f);
            GUI.Label(new Rect(x, y, w, 28), $"{label} : {Mathf.RoundToInt((v - min) / (max - min) * 100)} %", small);
            v = GUI.HorizontalSlider(new Rect(x, y + 32, w, 20), v, min, max);
            y += 70f;
            return v;
        }

        void OptionsGUI(float y)
        {
            GUI.color = Color.white;
            GUI.Label(new Rect(0, y - 80, Screen.width, 60), "OPTIONS", big);
            float s = Slider(ref y, "Sensibilité de la souris", Sensitivity, 0.2f, 3f);
            float vol = Slider(ref y, "Volume", Volume, 0f, 1f);
            float b = Slider(ref y, "Luminosité", Brightness, 0f, 1f);
            if (s != Sensitivity || vol != Volume || b != Brightness)
            {
                Sensitivity = s; Volume = vol; Brightness = b;
                ApplySettings();
            }
            y += 10;
            if (Btn(ref y, "Retour")) optionsPage = false;
        }

        void OnGUI()
        {
            Styles();
            float w = Screen.width, h = Screen.height;

            if (flash > 0)
            {
                GUI.color = new Color(0.5f, 0, 0, flash * 0.35f);
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            }

            if (state == GameState.Menu)
            {
                DrawMenuArt(w, h);
                float y = h * 0.45f;
                if (optionsPage) { btnX = -1f; Dim(0.55f); OptionsGUI(y); return; }
                if (onlinePage == "skin")
                {
                    btnX = -1f; Dim(0.6f);
                    GUI.color = Color.white;
                    GUI.Label(new Rect(0, h * 0.08f, w, 60), "TENUE", big);
                    SkinSelector(w / 2, h * 0.2f, w);
                    float yy = h * 0.2f + 360;
                    if (Btn(ref yy, "Retour")) { onlinePage = null; HidePreview(); }
                    return;
                }
                if (onlinePage != null) { btnX = -1f; Dim(0.6f); OnlineGUI(w, h); return; }
                btnX = w * 0.07f;
                var tl = new GUIStyle(title) { alignment = TextAnchor.MiddleLeft };
                var cl = new GUIStyle(center) { alignment = TextAnchor.MiddleLeft };
                GUI.color = new Color(0.8f, 0.05f, 0.05f, 0.75f + 0.25f * Mathf.PerlinNoise(Time.unscaledTime * 6f, 0f));
                GUI.Label(new Rect(btnX, h * 0.16f, w, 100), "HORROR TOWER", tl);
                GUI.color = new Color(0.75f, 0.75f, 0.75f);
                GUI.Label(new Rect(btnX + 4, h * 0.16f + 88, w, 30), "10 étages. Un seul hélicoptère. Ne restez pas dans le noir.", cl);
                GUI.color = Color.white;
                if (Btn(ref y, "Jouer seul")) StartPlaying();
                if (Btn(ref y, "Jouer en ligne (2-4)")) onlinePage = "pseudo";
                if (Btn(ref y, "Tenue")) onlinePage = "skin";
                if (Btn(ref y, "Options")) optionsPage = true;
                if (Btn(ref y, "Quitter")) Quit();
                btnX = -1f;
                GUI.color = new Color(0.55f, 0.55f, 0.55f);
                GUI.Label(new Rect(0, h - 60, w, 30), "ZQSD/WASD : se déplacer   Maj : courir   Molette : lampe/pistolet   Clic droit : ralenti   Échap : pause", center);
                return;
            }

            if (state == GameState.Paused)
            {
                Dim(0.7f);
                float y = h * 0.35f;
                if (optionsPage) { OptionsGUI(y + 40); return; }
                GUI.color = Color.white;
                GUI.Label(new Rect(0, y - 90, w, 60), "PAUSE", big);
                if (Btn(ref y, "Reprendre")) Resume();
                if (Btn(ref y, "Options")) optionsPage = true;
                if (Online)
                {
                    if (Btn(ref y, "Quitter la partie")) LeaveOnline();
                }
                else
                {
                    if (Btn(ref y, "Recommencer")) NewGame(false);
                    if (Btn(ref y, "Menu principal")) NewGame(true);
                }
                if (Btn(ref y, "Quitter")) Quit();
                return;
            }

            if (state == GameState.Dead && Time.unscaledTime - endT > 1f)
            {
                float a = Mathf.Clamp01(Time.unscaledTime - endT - 1f);
                Dim(a * 0.92f);
                GUI.color = new Color(0.8f, 0.05f, 0.05f, a);
                GUI.Label(new Rect(0, h * 0.3f, w, 80), "VOUS ÊTES MORT", big);
                if (Online)
                {
                    int alive = 0; foreach (var t in Targets) if (t.Alive) alive++;
                    GUI.color = new Color(0.8f, 0.8f, 0.8f, a);
                    GUI.Label(new Rect(0, h * 0.4f, w, 30), alive > 0 ? $"Encore {alive} survivant(s) dans l'immeuble…" : "Toute l'équipe a péri.", center);
                }
                EndButtons(a);
                return;
            }
            if (state == GameState.Won)
            {
                float a = Mathf.Clamp01(Time.unscaledTime - endT);
                Dim(a * 0.85f);
                GUI.color = new Color(0.9f, 0.9f, 0.9f, a);
                GUI.Label(new Rect(0, h * 0.3f, w, 80), "VOUS AVEZ ÉCHAPPÉ", big);
                EndButtons(a);
                return;
            }
            if (player == null) return;

            // coupure de la lampe : on ne voit plus rien du tout, ni décor, ni carte, ni texte
            if (state == GameState.Playing && player.InBlackout)
            {
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
                GUI.color = Color.white;
                return;
            }

            GUI.color = new Color(0.85f, 0.85f, 0.8f, 0.85f);
            int fl = Tower.FloorOf(player.transform.position.y);
            string floorName = $"Étage {fl + 1}/{Tower.Floors + 1}" + (fl == 0 ? " (rez-de-chaussée)" : fl == Tower.Floors ? " (toit)" : "");
            if (fl == Tower.Floors) floorName += "  —  Araignée géante";
            if (fl < Tower.Floors && floorKinds != null) floorName += "  —  " + Monster.KindName(floorKinds[fl]) + (floorVariant[fl] ? " (mutés)" : "");
            GUI.Label(new Rect(20, 16, 600, 30), floorName, small);

            // mini-carte en bas à droite
            if (minimaps[fl] == null) minimaps[fl] = Minimap.Build(tower, fl, heliCell);
            // carrée, limitée aux 3 × 3 pièces autour de celle où l'on se trouve (9 pièces au maximum)
            float ms = 100f;
            var mr = new Rect(w - ms - 16, h - ms - 16, ms, ms);
            var ppos = player.transform.position;
            var pc = Tower.CellOf(ppos);
            int cx0 = Mathf.Clamp(pc.x - 1, 0, Tower.N - 3), cz0 = Mathf.Clamp(pc.y - 1, 0, Tower.N - 3);
            float wx0 = cx0 * Tower.Cell, wz0 = cz0 * Tower.Cell, span = 3 * Tower.Cell;
            GUI.color = new Color(0, 0, 0, 0.7f);
            GUI.DrawTexture(new Rect(mr.x - 3, mr.y - 3, ms + 6, ms + 6), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(mr, minimaps[fl], new Rect(cx0 / (float)Tower.N, cz0 / (float)Tower.N, 3f / Tower.N, 3f / Tower.N));
            Vector2? ToMap(Vector3 p)
            {
                float u = (p.x - wx0) / span, v = (p.z - wz0) / span;
                if (u < 0 || v < 0 || u > 1 || v > 1) return null;
                return new Vector2(mr.x + u * ms, mr.y + (1f - v) * ms);
            }
            // coéquipiers dans ces 9 pièces : un point de couleur chacun
            int ci = 0;
            foreach (var rp in remotes.Values)
            {
                if (rp == null) continue;
                var col = TeamColors[++ci % TeamColors.Length];
                if (Tower.FloorOf(rp.transform.position.y) != fl) continue;
                if (!rp.alive) col = Color.gray;
                var pt = ToMap(rp.transform.position);
                if (pt == null) continue;
                GUI.color = col;
                GUI.DrawTexture(new Rect(pt.Value.x - 4, pt.Value.y - 4, 8, 8), Texture2D.whiteTexture);
            }
            // moi, avec la direction du regard
            var me = ToMap(ppos) ?? mr.center;
            float yawR = player.transform.eulerAngles.y * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Sin(yawR), -Mathf.Cos(yawR));
            GUI.color = new Color(1f, 0.85f, 0.4f, 0.9f);
            for (int i = 4; i < 13; i++) GUI.DrawTexture(new Rect(me.x + dir.x * i - 1, me.y + dir.y * i - 1, 2, 2), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 0.3f, 0.2f);
            GUI.DrawTexture(new Rect(me.x - 4, me.y - 4, 8, 8), Texture2D.whiteTexture);
            DrawNameTags(w, h);
            DrawDamageNumbers(h);

            // barre de vie au-dessus des monstres qu'on vient de toucher
            foreach (var mo in monsters)
            {
                if (mo == null || !mo.Alive || mo == boss || Time.time - mo.lastHitT > 5f) continue;
                var sp = player.cam.WorldToScreenPoint(mo.HeadPos + Vector3.up * 0.55f);
                if (sp.z <= 0 || sp.z > 40f) continue;
                float a = Mathf.Clamp01(5f - (Time.time - mo.lastHitT));
                float bw = 70f, bx = sp.x - bw / 2f, by = h - sp.y;
                GUI.color = new Color(0, 0, 0, 0.7f * a);
                GUI.DrawTexture(new Rect(bx - 1, by - 1, bw + 2, 9), Texture2D.whiteTexture);
                GUI.color = new Color(0.85f, 0.1f, 0.05f, a);
                GUI.DrawTexture(new Rect(bx, by, bw * Mathf.Clamp01(mo.Hp / (float)Mathf.Max(1, mo.maxHp)), 7), Texture2D.whiteTexture);
            }

            // blessure : bords rouges, plus forts quand on a peu de PV
            float low = 1f - player.hp / PlayerController.MaxHp;
            float red = Mathf.Max(player.hurtT * 0.45f, low > 0.6f ? (low - 0.6f) * (0.5f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f)) : 0f);
            if (red > 0.01f)
            {
                for (int i = 0; i < 6; i++)
                {
                    float m = i * 0.035f;
                    GUI.color = new Color(0.6f, 0f, 0f, red * 0.22f);
                    GUI.DrawTexture(new Rect(0, 0, w * m, h), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(w - w * m, 0, w * m, h), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(0, 0, w, h * m), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(0, h - h * m, w, h * m), Texture2D.whiteTexture);
                }
            }

            // mes PV
            // petites barres sans texte, juste au-dessus de la mini-carte : PV (vert) puis concentration (bleu)
            float hw = 100f, hx = w - 116f, hy = h - 116f - 16f;
            GUI.color = new Color(0, 0, 0, 0.55f);
            GUI.DrawTexture(new Rect(hx, hy, hw, 5), Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(0.8f, 0.08f, 0.05f), new Color(0.3f, 0.8f, 0.3f), player.hp / PlayerController.MaxHp);
            GUI.DrawTexture(new Rect(hx, hy, hw * player.hp / PlayerController.MaxHp, 5), Texture2D.whiteTexture);
            GUI.color = new Color(0, 0, 0, 0.5f);
            GUI.DrawTexture(new Rect(hx, hy + 8, hw, 5), Texture2D.whiteTexture);
            GUI.color = player.focusLocked ? new Color(0.5f, 0.15f, 0.15f, 0.8f) : new Color(0.4f, 0.7f, 1f, 0.85f);
            GUI.DrawTexture(new Rect(hx, hy + 8, hw * player.focus / PlayerController.FocusMax, 5), Texture2D.whiteTexture);

            // PV des coéquipiers (en haut à droite)
            float ty = 16f; int tci = 0;
            foreach (var rp in remotes.Values)
            {
                if (rp == null) continue;
                var col = TeamColors[++tci % TeamColors.Length];
                GUI.color = rp.alive ? col : Color.gray;
                GUI.Label(new Rect(w - 230, ty, 210, 24), rp.alive ? $"{rp.playerName}   {rp.hp} PV" : rp.playerName + "   mort", small);
                GUI.color = new Color(0, 0, 0, 0.55f);
                GUI.DrawTexture(new Rect(w - 230, ty + 24, 160, 6), Texture2D.whiteTexture);
                GUI.color = rp.alive ? Color.Lerp(new Color(0.8f, 0.08f, 0.05f), new Color(0.3f, 0.8f, 0.3f), rp.hp / 100f) : Color.gray;
                GUI.DrawTexture(new Rect(w - 230, ty + 24, 160 * (rp.alive ? rp.hp / 100f : 0f), 6), Texture2D.whiteTexture);
                ty += 38;
            }
            // barre de vie du boss quand on est sur le toit
            if (fl == Tower.Floors && boss != null && boss.Alive)
            {
                float bw = w * 0.4f, bx = (w - bw) / 2f;
                GUI.color = new Color(0.9f, 0.85f, 0.8f, 0.9f);
                GUI.Label(new Rect(0, 46, w, 26), "ARAIGNÉE GÉANTE", center);
                GUI.color = new Color(0, 0, 0, 0.6f);
                GUI.DrawTexture(new Rect(bx, 76, bw, 10), Texture2D.whiteTexture);
                GUI.color = new Color(0.75f, 0.05f, 0.05f, 0.95f);
                GUI.DrawTexture(new Rect(bx, 76, bw * Mathf.Clamp01(boss.Hp / (float)Mathf.Max(1, boss.maxHp)), 10), Texture2D.whiteTexture);
            }
            GUI.color = new Color(0.85f, 0.85f, 0.8f, 0.85f);

            string itemTxt = player.item == 0 ? "Lampe de poche" : $"Pistolet   {player.mag} / {player.spare}" + (player.reloading ? "  (rechargement…)" : "");
            GUI.Label(new Rect(20, h - 70, 500, 30), itemTxt, small);
            GUI.color = new Color(0.6f, 0.6f, 0.6f, 0.6f);
            GUI.Label(new Rect(20, h - 44, 800, 30), "Molette : changer d'objet   Clic droit : ralenti (pistolet)   R : recharger   Maj : courir   Échap : pause", small);


            if (player.stamina < 0.99f)
            {
                GUI.color = new Color(0, 0, 0, 0.5f);
                GUI.DrawTexture(new Rect(w / 2 - 80, h - 30, 160, 5), Texture2D.whiteTexture);
                GUI.color = new Color(0.8f, 0.8f, 0.7f, 0.6f);
                GUI.DrawTexture(new Rect(w / 2 - 80, h - 30, 160 * player.stamina, 5), Texture2D.whiteTexture);
            }

            if (player.item == 1 && !player.focusing)
            {
                GUI.color = new Color(1, 1, 1, 0.6f);
                GUI.DrawTexture(new Rect(w / 2 - 2, h / 2 - 2, 4, 4), Texture2D.whiteTexture);
            }

            if (msgT > 0 && !string.IsNullOrEmpty(msg))
            {
                GUI.color = new Color(0.9f, 0.9f, 0.85f, Mathf.Clamp01(msgT));
                GUI.Label(new Rect(0, h * 0.72f, w, 40), msg, center);
            }
            if (!string.IsNullOrEmpty(prompt))
            {
                GUI.color = Color.white;
                GUI.Label(new Rect(0, h * 0.6f, w, 40), prompt, center);
                if (Event.current.type == EventType.Repaint) shownPrompt = true;
            }
        }

        Texture2D roundMap;

        // chiffres de dégâts qui s'envolent au-dessus du monstre touché
        struct DmgNum { public Vector3 pos; public int amount; public bool head; public float t; public float dx; }
        readonly List<DmgNum> dmgNums = new();
        public void ShowDamage(Vector3 at, int amount, bool head) => dmgNums.Add(new DmgNum { pos = at, amount = amount, head = head, t = 0f, dx = Random.Range(-0.3f, 0.3f) });

        void DrawDamageNumbers(float h)
        {
            if (player == null || dmgNums.Count == 0) return;
            var cam = player.cam;
            var st = new GUIStyle(big) { fontSize = 30 };
            for (int i = dmgNums.Count - 1; i >= 0; i--)
            {
                var d = dmgNums[i];
                if (Event.current.type == EventType.Repaint) { d.t += Time.unscaledDeltaTime; dmgNums[i] = d; }
                if (d.t > 1.1f) { dmgNums.RemoveAt(i); continue; }
                var wp = d.pos + new Vector3(d.dx, 0.4f + d.t * 1.2f, 0);
                var sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0) continue;
                float a = Mathf.Clamp01(1.4f - d.t * 1.3f);
                st.fontSize = d.head ? 38 : 28;
                var r = new Rect(sp.x - 80, h - sp.y - 25, 160, 50);
                GUI.color = new Color(0, 0, 0, 0.8f * a);
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), d.head ? d.amount + " !" : d.amount.ToString(), st);
                GUI.color = d.head ? new Color(1f, 0.85f, 0.15f, a) : new Color(1f, 1f, 1f, a);
                GUI.Label(r, d.head ? d.amount + " !" : d.amount.ToString(), st);
            }
        }
        Monster boss;

        static readonly Color[] TeamColors = { new Color(1f, 0.3f, 0.2f), new Color(0.3f, 0.7f, 1f), new Color(0.4f, 1f, 0.4f), new Color(1f, 0.85f, 0.2f) };

        // pseudos au-dessus des têtes des coéquipiers
        void DrawNameTags(float w, float h)
        {
            if (remotes.Count == 0 || player == null) return;
            var cam = player.cam;
            var tag = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            int ci = 0;
            foreach (var rp in remotes.Values)
            {
                if (rp == null) continue;
                var col = TeamColors[++ci % TeamColors.Length];
                var sp = cam.WorldToScreenPoint(rp.LabelPos);
                float d = Vector3.Distance(cam.transform.position, rp.LabelPos);
                // visible à travers les murs, à toute distance (et même à un autre étage), avec la distance
                if (sp.z <= 0) continue;
                float a = Mathf.Lerp(1f, 0.65f, Mathf.Clamp01(d / 80f));
                int df = Tower.FloorOf(rp.transform.position.y) - Tower.FloorOf(player.transform.position.y);
                string label = (rp.alive ? rp.playerName : rp.playerName + " ✝") + $"  {Mathf.RoundToInt(d)} m" +
                               (df > 0 ? $"  ▲{df}" : df < 0 ? $"  ▼{-df}" : "");
                var r = new Rect(sp.x - 120, h - sp.y - 14, 240, 28);
                GUI.color = new Color(0, 0, 0, 0.8f * a);
                GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), label, tag);
                GUI.color = new Color(col.r, col.g, col.b, a);
                GUI.Label(r, label, tag);
                if (rp.alive)
                {
                    GUI.color = new Color(0, 0, 0, 0.6f * a);
                    GUI.DrawTexture(new Rect(sp.x - 30, r.yMax, 60, 5), Texture2D.whiteTexture);
                    GUI.color = new Color(0.8f, 0.1f, 0.05f, a);
                    GUI.DrawTexture(new Rect(sp.x - 30, r.yMax, 60 * rp.hp / 100f, 5), Texture2D.whiteTexture);
                }
            }
        }

        // menu en ligne : pseudo puis salle d'attente
        void OnlineGUI(float w, float h)
        {
            var ns = NetSession.I;
            float y = h * 0.3f;
            GUI.color = Color.white;
            GUI.Label(new Rect(0, y - 90, w, 60), "PARTIE EN LIGNE", big);
            if (onlinePage == "pseudo")
            {
                GUI.Label(new Rect(0, y - 20, w, 30), "Votre pseudo :", center);
                var field = new GUIStyle(GUI.skin.textField) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
                pseudo = GUI.TextField(new Rect((w - 340) / 2, y + 14, 340, 44), pseudo ?? "", 16, field);
                SkinSelector(w * 0.8f, h * 0.25f, w);
                y += 80;
                if (Btn(ref y, "Rechercher une partie") && !string.IsNullOrWhiteSpace(pseudo))
                {
                    PlayerPrefs.SetString("ht_name", pseudo.Trim());
                    onlinePage = "lobby";
                    HidePreview();
                    ns.Search(pseudo, skinChoice);
                }
                if (Btn(ref y, "Retour")) { onlinePage = null; HidePreview(); }
                GUI.color = new Color(0.6f, 0.6f, 0.6f);
                GUI.Label(new Rect(0, y + 10, w, 60), "De 2 à 4 joueurs. Dès que 2 joueurs sont réunis, la partie démarre 10 secondes plus tard.\nÀ 4, les monstres sont plus nombreux, plus rapides et plus résistants.", center);
                return;
            }
            // salle d'attente
            GUI.Label(new Rect(0, y - 20, w, 30), ns.status + (ns.Active ? (ns.viaInternet ? "   (Internet)" : "   (réseau local)") : ""), center);
            y += 30;
            int i = 0;
            foreach (var (id, n) in ns.lobby)
            {
                GUI.color = TeamColors[i % TeamColors.Length];
                GUI.Label(new Rect(0, y, w, 32), $"● {n}", center);
                y += 34; i++;
            }
            for (; i < 4; i++) { GUI.color = new Color(0.4f, 0.4f, 0.4f); GUI.Label(new Rect(0, y, w, 32), "○ en attente d'un joueur…", center); y += 34; }
            GUI.color = Color.white;
            string cd = ns.countdown >= 0 ? $"La partie commence dans {Mathf.CeilToInt(ns.countdown)} s" :
                        ns.Active ? "En attente d'au moins un autre joueur…" : "…";
            GUI.Label(new Rect(0, y + 10, w, 40), cd, big.fontSize > 0 ? center : center);
            y += 70;
            if (Btn(ref y, "Annuler")) { ns.Leave(); onlinePage = null; }
        }

        void EndButtons(float a)
        {
            if (Time.unscaledTime - endT < 1.5f) return;
            GUI.color = new Color(1, 1, 1, a);
            float y = Screen.height * 0.48f;
            if (Online)
            {
                if (Btn(ref y, "Quitter la partie")) LeaveOnline();
                if (Btn(ref y, "Quitter le jeu")) Quit();
                return;
            }
            if (Btn(ref y, "Rejouer (R)")) NewGame(false);
            if (Btn(ref y, "Menu principal")) NewGame(true);
            if (Btn(ref y, "Quitter")) Quit();
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            AudioListener.pause = false;
        }
    }
}
