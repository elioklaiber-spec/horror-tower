using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace HorrorTower
{
    /// <summary>
    /// Mode en ligne (2 à 4 joueurs) :
    /// 1. par Internet via Unity Lobby + Relay (rejoint une partie en attente ou en crée une) ;
    /// 2. si les services Unity ne sont pas configurés : recherche automatique en réseau local.
    /// L'hôte fait tourner les monstres ; chaque client envoie sa position. Le niveau est recréé à
    /// l'identique chez tout le monde à partir d'une même graine.
    /// </summary>
    public class NetSession : MonoBehaviour
    {
        public static NetSession I;
        public enum Phase { Off, Searching, Lobby, InGame }

        public Phase phase = Phase.Off;
        public string status = "";
        public bool viaInternet;
        public string myName = "Joueur";
        public int mySkin;
        readonly Dictionary<ulong, int> skins = new();
        public readonly List<int> lobbySkins = new();
        public float countdown = -1f;
        public readonly List<(ulong id, string name)> lobby = new();

        public bool InGame => phase == Phase.InGame;
        public bool Active => phase == Phase.Lobby || phase == Phase.InGame;
        public bool IsHost => nm != null && nm.IsServer;
        public ulong LocalId => nm != null ? nm.LocalClientId : 0;

        NetworkManager nm;
        UnityTransport utp;
        Lobby lob;
        bool lobbyHost;
        float heartbeatT;
        UdpClient beacon;
        bool started, handlersRegistered;
        float beaconT, lobbyT, sendT, monsterT;
        readonly Dictionary<ulong, string> names = new();

        const ushort GamePort = 47777, DiscoveryPort = 47778;
        const string Magic = "HTOWER";

        void Awake() { I = this; }

        // ------------------------------------------------------------------
        // Connexion
        // ------------------------------------------------------------------
        void SetupNetworkManager()
        {
            if (nm != null) return;
            var go = new GameObject("NetworkManager");
            go.SetActive(false);
            // (le NetworkManager doit être à la racine de la scène)
            utp = go.AddComponent<UnityTransport>();
            nm = go.AddComponent<NetworkManager>();
            nm.NetworkConfig ??= new NetworkConfig();
            nm.NetworkConfig.NetworkTransport = utp;
            nm.NetworkConfig.ConnectionApproval = true;
            nm.NetworkConfig.EnableSceneManagement = false;
            go.SetActive(true);
            nm.ConnectionApprovalCallback = (req, resp) =>
            {
                resp.Approved = !started && nm.ConnectedClientsIds.Count < 4;
                resp.CreatePlayerObject = false;
                if (!resp.Approved) resp.Reason = "Partie pleine ou déjà commencée";
            };
            nm.OnServerStarted += OnStarted;
            nm.OnClientStarted += OnStarted;
            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientDisconnectCallback += OnClientDisconnected;
        }

        public async void Search(string playerName, int skin = 0)
        {
            mySkin = skin; skins.Clear();
            myName = string.IsNullOrWhiteSpace(playerName) ? "Joueur" : playerName.Trim();
            if (myName.Length > 16) myName = myName.Substring(0, 16);
            phase = Phase.Searching;
            started = false;
            names.Clear(); lobby.Clear(); countdown = -1f;
            SetupNetworkManager();
            try
            {
                status = "Connexion aux serveurs…";
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    // un profil par pseudo : plusieurs joueurs peuvent lancer le jeu sur le même PC
                    var prof = System.Text.RegularExpressions.Regex.Replace(myName, "[^A-Za-z0-9_-]", "");
                    if (prof.Length == 0) prof = "joueur";
                    if (prof.Length > 30) prof = prof.Substring(0, 30);
                    await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(prof));
                }
                Debug.Log("HT services initialisés");
                if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
                Debug.Log("HT connecté anonymement : " + AuthenticationService.Instance.PlayerId);
                if (phase != Phase.Searching) return;
                status = "Recherche d'une partie en ligne…";
                await InternetMatch();
                if (phase == Phase.Off) { Leave(); return; } // annulé pendant la recherche
            }
            catch (Exception e)
            {
                Debug.Log("HT ECHEC internet : " + e);
                if (phase != Phase.Searching) return;
                await LanSearch();
            }
        }

        async Task InternetMatch()
        {
            var ls = LobbyService.Instance;
            // 1) rejoindre une partie ouverte
            Lobby found = null;
            try
            {
                var q = await ls.QueryLobbiesAsync(new QueryLobbiesOptions
                {
                    Count = 25,
                    Filters = new List<QueryFilter> { new QueryFilter(QueryFilter.FieldOptions.AvailableSlots, "0", QueryFilter.OpOptions.GT) }
                });
                Debug.Log("HT parties ouvertes : " + q.Results.Count);
                foreach (var l in q.Results)
                {
                    if (l.IsLocked || l.Data == null || !l.Data.ContainsKey("rc")) continue;
                    try { found = await ls.JoinLobbyByIdAsync(l.Id); break; }
                    catch (Exception e) { Debug.Log("HT impossible de rejoindre : " + e.Message); }
                }
            }
            catch (Exception e) { Debug.Log("HT recherche : " + e.Message); }
            if (phase == Phase.Off) return;

            if (found != null)
            {
                lob = found; lobbyHost = false;
                status = "Connexion à la partie…";
                var ja = await RelayService.Instance.JoinAllocationAsync(found.Data["rc"].Value);
                utp.SetRelayServerData(ja.ToRelayServerData("dtls"));
                viaInternet = true;
                if (!nm.StartClient()) throw new Exception("connexion Relay impossible");
                Debug.Log("HT client Relay, partie " + found.Id);
                return;
            }

            // 2) aucune partie : on en crée une
            status = "Création d'une partie en ligne…";
            var alloc = await RelayService.Instance.CreateAllocationAsync(3);
            var joinCode = await RelayService.Instance.GetJoinCodeAsync(alloc.AllocationId);
            utp.SetRelayServerData(alloc.ToRelayServerData("dtls"));
            lob = await ls.CreateLobbyAsync("Horror Tower", 4, new CreateLobbyOptions
            {
                IsPrivate = false,
                Data = new Dictionary<string, DataObject> { ["rc"] = new DataObject(DataObject.VisibilityOptions.Public, joinCode) }
            });
            lobbyHost = true; viaInternet = true;
            if (!nm.StartHost()) throw new Exception("création de la partie impossible");
            Debug.Log("HT hôte Relay, partie " + lob.Id);
        }

        async Task LanSearch()
        {
            viaInternet = false;
            status = "Recherche d'une partie en réseau local…";
            IPAddress found = null;
            try
            {
                using var u = new UdpClient();
                u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                u.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 2.5f && found == null && phase == Phase.Searching)
                {
                    while (u.Available > 0)
                    {
                        IPEndPoint ep = null;
                        var parts = Encoding.UTF8.GetString(u.Receive(ref ep)).Split('|');
                        if (parts.Length >= 3 && parts[0] == Magic && parts[2] == "1") { found = ep.Address; break; }
                    }
                    await Task.Yield();
                }
            }
            catch (Exception e) { Debug.Log("Découverte LAN : " + e.Message); }
            if (phase == Phase.Off) return;

            if (found != null)
            {
                status = "Connexion à " + found + "…";
                utp.SetConnectionData(found.ToString(), GamePort);
                if (!nm.StartClient()) Fail("Impossible de rejoindre la partie.");
            }
            else
            {
                utp.SetConnectionData("127.0.0.1", GamePort, "0.0.0.0");
                if (!nm.StartHost()) { Fail("Impossible de créer la partie (port " + GamePort + " occupé ?)"); return; }
                beacon = new UdpClient { EnableBroadcast = true };
            }
        }

        void OnStarted()
        {
            RegisterHandlers();
            if (nm.IsServer)
            {
                names[nm.LocalClientId] = myName;
                skins[nm.LocalClientId] = mySkin;
                phase = Phase.Lobby;
                status = viaInternet ? "Partie en ligne créée" : "Partie en réseau local créée";
            }
        }

        void OnClientConnected(ulong id)
        {
            if (!nm.IsServer && id == nm.LocalClientId)
            {
                phase = Phase.Lobby;
                status = "Connecté !";
                using var w = new FastBufferWriter(64, Allocator.Temp, 256);
                w.WriteValueSafe(myName);
                w.WriteValueSafe(mySkin);
                ToServer("ht_hello", w, NetworkDelivery.ReliableSequenced);
            }
        }

        void OnClientDisconnected(ulong id)
        {
            if (nm == null) return;
            if (nm.IsServer)
            {
                names.Remove(id);
                HorrorGame.I.RemoteLeft(id);
            }
            else
            {
                Fail(phase == Phase.InGame ? "L'hôte a quitté la partie." : "Connexion perdue.");
            }
        }

        void Fail(string why)
        {
            Leave();
            HorrorGame.I.OnlineFailed(why);
        }

        public async void Leave()
        {
            var l = lob; bool wasHost = lobbyHost; lob = null; lobbyHost = false;
            phase = Phase.Off;
            started = false;
            countdown = -1f;
            beacon?.Close(); beacon = null;
            if (nm != null)
            {
                nm.OnServerStarted -= OnStarted;
                nm.OnClientStarted -= OnStarted;
                nm.OnClientConnectedCallback -= OnClientConnected;
                nm.OnClientDisconnectCallback -= OnClientDisconnected;
                if (nm.IsListening) nm.Shutdown();
                Destroy(nm.gameObject);
                nm = null; utp = null;
                handlersRegistered = false;
            }
            if (l != null)
            {
                try
                {
                    if (wasHost) await LobbyService.Instance.DeleteLobbyAsync(l.Id);
                    else await LobbyService.Instance.RemovePlayerAsync(l.Id, AuthenticationService.Instance.PlayerId);
                }
                catch { }
            }
        }

        void OnApplicationQuit() => Leave();

        // ------------------------------------------------------------------
        // Messages
        // ------------------------------------------------------------------
        void RegisterHandlers()
        {
            if (handlersRegistered) return;
            handlersRegistered = true;
            var cm = nm.CustomMessagingManager;
            cm.RegisterNamedMessageHandler("ht_hello", (s, r) => { r.ReadValueSafe(out string n); r.ReadValueSafe(out int sk); names[s] = n; skins[s] = sk; });
            cm.RegisterNamedMessageHandler("ht_lobby", OnLobby);
            cm.RegisterNamedMessageHandler("ht_start", OnStart);
            cm.RegisterNamedMessageHandler("ht_p", OnPlayerState);
            cm.RegisterNamedMessageHandler("ht_ps", OnPlayerStates);
            cm.RegisterNamedMessageHandler("ht_m", OnMonsters);
            cm.RegisterNamedMessageHandler("ht_hit", (s, r) =>
            {
                r.ReadValueSafe(out int id); r.ReadValueSafe(out int dmg);
                HorrorGame.I.MonsterById(id)?.Hit(dmg);
            });
            cm.RegisterNamedMessageHandler("ht_noise", (s, r) =>
            {
                r.ReadValueSafe(out Vector3 p); r.ReadValueSafe(out float rad);
                HorrorGame.I.NoiseLocal(p, rad);
            });
            cm.RegisterNamedMessageHandler("ht_dmg", (s, r) =>
            {
                r.ReadValueSafe(out ulong victim); r.ReadValueSafe(out int mid); r.ReadValueSafe(out float dmg);
                if (victim != nm.LocalClientId) return;
                var g = HorrorGame.I; var mo = g.MonsterById(mid);
                if (g.player != null && g.player.Damage(dmg, mo != null ? mo.transform.position : g.player.transform.position)) g.Kill(mo);
            });
            cm.RegisterNamedMessageHandler("ht_esc", (s, r) =>
            {
                r.ReadValueSafe(out ulong who);
                if (nm.IsServer) BroadcastEscape(who);
                HorrorGame.I.TeamEscape(who == nm.LocalClientId);
            });
        }

        static FastBufferWriter W(int size) => new FastBufferWriter(size, Allocator.Temp, 8000);

        void ToServer(string msg, FastBufferWriter w, NetworkDelivery d) =>
            nm.CustomMessagingManager.SendNamedMessage(msg, NetworkManager.ServerClientId, w, d);

        void ToClients(string msg, FastBufferWriter w, NetworkDelivery d)
        {
            foreach (var id in nm.ConnectedClientsIds)
                if (id != nm.LocalClientId) nm.CustomMessagingManager.SendNamedMessage(msg, id, w, d);
        }

        void OnLobby(ulong s, FastBufferReader r)
        {
            r.ReadValueSafe(out float cd);
            r.ReadValueSafe(out int n);
            lobby.Clear(); lobbySkins.Clear();
            for (int i = 0; i < n; i++) { r.ReadValueSafe(out ulong id); r.ReadValueSafe(out string nameS); r.ReadValueSafe(out int sk); lobby.Add((id, nameS)); lobbySkins.Add(sk); }
            countdown = cd;
        }

        void OnStart(ulong s, FastBufferReader r)
        {
            r.ReadValueSafe(out int seed);
            r.ReadValueSafe(out int n);
            var ids = new List<ulong>(); var nms = new List<string>(); var sks = new List<int>();
            for (int i = 0; i < n; i++) { r.ReadValueSafe(out ulong id); r.ReadValueSafe(out string nameS); r.ReadValueSafe(out int sk); ids.Add(id); nms.Add(nameS); sks.Add(sk); }
            Begin(seed, ids, nms, sks);
        }

        void Begin(int seed, List<ulong> ids, List<string> nms, List<int> sks)
        {
            phase = Phase.InGame;
            started = true;
            Debug.Log($"HT START seed={seed} joueurs={ids.Count} hote={nm.IsServer} internet={viaInternet} noms={string.Join(",", nms)}");
            HorrorGame.I.StartOnline(seed, ids, nms, sks, nm.LocalClientId, nm.IsServer);
        }

        // client -> hôte : mon état
        void OnPlayerState(ulong s, FastBufferReader r)
        {
            ReadPlayer(r, out var pos, out float yaw, out float pitch, out byte item, out bool lit, out bool alive, out byte hp);
            HorrorGame.I.ApplyRemote(s, pos, yaw, pitch, item, lit, alive, hp);
        }

        // hôte -> clients : état de tous les joueurs
        void OnPlayerStates(ulong s, FastBufferReader r)
        {
            r.ReadValueSafe(out int n);
            for (int i = 0; i < n; i++)
            {
                r.ReadValueSafe(out ulong id);
                ReadPlayer(r, out var pos, out float yaw, out float pitch, out byte item, out bool lit, out bool alive, out byte hp);
                if (id != nm.LocalClientId) HorrorGame.I.ApplyRemote(id, pos, yaw, pitch, item, lit, alive, hp);
            }
        }

        static void WritePlayer(FastBufferWriter w, Vector3 pos, float yaw, float pitch, byte item, bool lit, bool alive, byte hp)
        {
            w.WriteValueSafe(pos); w.WriteValueSafe(yaw); w.WriteValueSafe(pitch);
            w.WriteValueSafe(item); w.WriteValueSafe(lit); w.WriteValueSafe(alive); w.WriteValueSafe(hp);
        }

        static void ReadPlayer(FastBufferReader r, out Vector3 pos, out float yaw, out float pitch, out byte item, out bool lit, out bool alive, out byte hp)
        {
            r.ReadValueSafe(out pos); r.ReadValueSafe(out yaw); r.ReadValueSafe(out pitch);
            r.ReadValueSafe(out item); r.ReadValueSafe(out lit); r.ReadValueSafe(out alive); r.ReadValueSafe(out hp);
        }

        void OnMonsters(ulong s, FastBufferReader r)
        {
            r.ReadValueSafe(out int n);
            var g = HorrorGame.I;
            for (int i = 0; i < n; i++)
            {
                r.ReadValueSafe(out ushort id);
                r.ReadValueSafe(out ushort qx); r.ReadValueSafe(out ushort qz);
                r.ReadValueSafe(out byte yaw); r.ReadValueSafe(out byte speed); r.ReadValueSafe(out byte flags);
                var m = g.MonsterById(id);
                if (m == null) continue;
                var pos = new Vector3(qx / 600f, m.floor * Tower.FloorH, qz / 600f);
                m.SetNet(pos, yaw * (360f / 256f), (byte)(flags & 0x7f), speed / 30f, (flags & 0x80) == 0);
            }
        }

        public void SendHit(int monsterId, int dmg)
        {
            if (!InGame) return;
            using var w = W(16); w.WriteValueSafe(monsterId); w.WriteValueSafe(dmg);
            ToServer("ht_hit", w, NetworkDelivery.ReliableSequenced);
        }

        public void SendNoise(Vector3 pos, float radius)
        {
            if (!InGame) return;
            using var w = W(32); w.WriteValueSafe(pos); w.WriteValueSafe(radius);
            ToServer("ht_noise", w, NetworkDelivery.Reliable);
        }

        public void SendDamage(ulong victim, int monsterId, float dmg)
        {
            if (!InGame || !nm.IsServer) return;
            using var w = W(24); w.WriteValueSafe(victim); w.WriteValueSafe(monsterId); w.WriteValueSafe(dmg);
            ToClients("ht_dmg", w, NetworkDelivery.ReliableSequenced);
        }

        public void SendEscape()
        {
            if (!InGame) return;
            if (nm.IsServer) { BroadcastEscape(nm.LocalClientId); HorrorGame.I.TeamEscape(true); }
            else { using var w = W(16); w.WriteValueSafe(nm.LocalClientId); ToServer("ht_esc", w, NetworkDelivery.ReliableSequenced); }
        }

        void BroadcastEscape(ulong who)
        {
            using var w = W(16); w.WriteValueSafe(who);
            ToClients("ht_esc", w, NetworkDelivery.ReliableSequenced);
        }

        // ------------------------------------------------------------------
        // Boucle
        // ------------------------------------------------------------------
        void Update()
        {
            if (nm == null || !nm.IsListening) return;
            float dt = Time.unscaledDeltaTime;
            if (lobbyHost && lob != null)
            {
                heartbeatT -= dt;
                if (heartbeatT <= 0) { heartbeatT = 15f; _ = LobbyService.Instance.SendHeartbeatPingAsync(lob.Id); }
            }
            var g = HorrorGame.I;

            if (phase == Phase.Lobby && nm.IsServer)
            {
                // nettoie la liste des joueurs partis
                var connected = new HashSet<ulong>(nm.ConnectedClientsIds);
                var stale = new List<ulong>();
                foreach (var k in names.Keys) if (!connected.Contains(k)) stale.Add(k);
                foreach (var k in stale) names.Remove(k);

                int count = names.Count;
                if (count >= 2) { if (countdown < 0) countdown = 10f; countdown -= dt; }
                else countdown = -1f;

                lobby.Clear(); lobbySkins.Clear();
                foreach (var kv in names) { lobby.Add((kv.Key, kv.Value)); lobbySkins.Add(skins.TryGetValue(kv.Key, out var sk0) ? sk0 : 0); }
                lobbyT -= dt;
                if (lobbyT <= 0)
                {
                    lobbyT = 0.25f;
                    using var w = W(256);
                    w.WriteValueSafe(countdown);
                    w.WriteValueSafe(lobby.Count);
                    for (int li = 0; li < lobby.Count; li++) { w.WriteValueSafe(lobby[li].id); w.WriteValueSafe(lobby[li].name); w.WriteValueSafe(lobbySkins[li]); }
                    ToClients("ht_lobby", w, NetworkDelivery.ReliableSequenced);
                }
                if (count >= 2 && countdown <= 0f) StartMatch();

                // balise de découverte en réseau local
                if (beacon != null)
                {
                    beaconT -= dt;
                    if (beaconT <= 0)
                    {
                        beaconT = 0.5f;
                        var data = Encoding.UTF8.GetBytes($"{Magic}|{GamePort}|1|{count}");
                        try
                        {
                            beacon.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
                            beacon.Send(data, data.Length, new IPEndPoint(IPAddress.Loopback, DiscoveryPort));
                        }
                        catch { }
                    }
                }
            }

            if (phase == Phase.InGame && g.player != null)
            {
                sendT -= dt;
                if (sendT <= 0)
                {
                    sendT = 1f / 15f;
                    var pl = g.player;
                    byte item = (byte)pl.item;
                    if (nm.IsServer)
                    {
                        var all = g.RemoteStates();
                        using var w = W(512);
                        w.WriteValueSafe(all.Count + 1);
                        w.WriteValueSafe(nm.LocalClientId);
                        WritePlayer(w, pl.transform.position, pl.transform.eulerAngles.y, pl.Pitch, item, pl.AnyLightOn, g.LocalAlive, (byte)Mathf.CeilToInt(pl.hp));
                        foreach (var rp in all)
                        {
                            w.WriteValueSafe(rp.clientId);
                            WritePlayer(w, rp.transform.position, rp.transform.eulerAngles.y, 0f, 0, rp.target.Lit, rp.alive, rp.hp);
                        }
                        ToClients("ht_ps", w, NetworkDelivery.UnreliableSequenced);
                    }
                    else
                    {
                        using var w = W(64);
                        WritePlayer(w, pl.transform.position, pl.transform.eulerAngles.y, pl.Pitch, item, pl.AnyLightOn, g.LocalAlive, (byte)Mathf.CeilToInt(pl.hp));
                        ToServer("ht_p", w, NetworkDelivery.UnreliableSequenced);
                    }
                }

                if (nm.IsServer)
                {
                    monsterT -= dt;
                    if (monsterT <= 0)
                    {
                        monsterT = 0.1f;
                        var ms = g.allMonsters;
                        using var w = W(16 + ms.Count * 9);
                        w.WriteValueSafe(ms.Count);
                        for (int i = 0; i < ms.Count; i++)
                        {
                            var m = ms[i];
                            var p = m.transform.position;
                            w.WriteValueSafe((ushort)i);
                            w.WriteValueSafe((ushort)Mathf.Clamp(p.x * 600f, 0, 65535));
                            w.WriteValueSafe((ushort)Mathf.Clamp(p.z * 600f, 0, 65535));
                            w.WriteValueSafe((byte)(m.transform.eulerAngles.y / 360f * 256f));
                            w.WriteValueSafe((byte)Mathf.Clamp(m.NetSpeed * 30f, 0, 255));
                            w.WriteValueSafe((byte)(m.NetState | (m.Alive ? 0 : 0x80)));
                        }
                        ToClients("ht_m", w, NetworkDelivery.UnreliableSequenced);
                    }
                }
            }
        }

        void StartMatch()
        {
            started = true;
            countdown = -1f;
            if (lobbyHost && lob != null)
            {
                try { _ = LobbyService.Instance.UpdateLobbyAsync(lob.Id, new UpdateLobbyOptions { IsLocked = true }); } catch (Exception e) { Debug.Log(e.Message); }
            }
            beacon?.Close(); beacon = null;
            int seed = UnityEngine.Random.Range(1, int.MaxValue);
            var ids = new List<ulong>(); var nms = new List<string>(); var sks = new List<int>();
            foreach (var kv in names) { ids.Add(kv.Key); nms.Add(kv.Value); sks.Add(skins.TryGetValue(kv.Key, out var sk) ? sk : 0); }
            using (var w = W(512))
            {
                w.WriteValueSafe(seed);
                w.WriteValueSafe(ids.Count);
                for (int i = 0; i < ids.Count; i++) { w.WriteValueSafe(ids[i]); w.WriteValueSafe(nms[i]); w.WriteValueSafe(sks[i]); }
                ToClients("ht_start", w, NetworkDelivery.ReliableSequenced);
            }
            Begin(seed, ids, nms, sks);
        }
    }
}
