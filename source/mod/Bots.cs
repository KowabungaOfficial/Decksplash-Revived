// Decksplash Revived - bots: roster, spawning, input injection, camera stand-in and AI
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Newtonsoft.Json;
using Bossa.Skateyboard;
using Bossa.Skateyboard.Controllers;
using Controllers;
using Game.Data;
using Game.Extensions;
using Game.Multiplayer.Camera;
using Game.Multiplayer.Player;
using Game.Multiplayer.Spawn;

namespace DeckSplashRevival
{
    public class BotInfo
    {
        public int ActorId, Team, Slot, Skill, Level;
        public string UserId, Name, Deck, Truck, Wheel;
        /// <summary>1.9.17: a split-screen player on this PC (their player number - 1: 1 to 3), not a bot; 0 = a bot.</summary>
        public int Guest;

        public string Serialize()
        {
            return string.Join("|", new[] { ActorId.ToString(), UserId, Name, Team.ToString(), Slot.ToString(), Deck ?? "", Truck ?? "", Wheel ?? "", Skill.ToString(), Level.ToString(), Guest.ToString() });
        }

        public static BotInfo Parse(string s)
        {
            string[] p = s.Split('|');
            if (p.Length < 10) return null;
            return new BotInfo
            {
                ActorId = int.Parse(p[0]), UserId = p[1], Name = p[2], Team = int.Parse(p[3]), Slot = int.Parse(p[4]),
                Deck = p[5], Truck = p[6], Wheel = p[7], Skill = int.Parse(p[8]), Level = int.Parse(p[9]),
                Guest = p.Length > 10 ? int.Parse(p[10]) : 0
            };
        }
    }

    /// <summary>The bot roster lives in a room property so every client knows the bots' names, teams and IDs.</summary>
    public static class BotRegistry
    {
        public const string RoomKey = "dsr_bots";
        public const string UserPrefix = "dsr-bot-";
        public const int FirstActor = 1001;
        static string _lastRaw;
        static List<BotInfo> _cache = new List<BotInfo>();
        static readonly Dictionary<int, PhotonPlayer> _fake = new Dictionary<int, PhotonPlayer>();

        public static List<BotInfo> Current
        {
            get
            {
                string raw = null;
                if (PhotonNetwork.inRoom && PhotonNetwork.room != null)
                {
                    var props = PhotonNetwork.room.customProperties;
                    if (props != null && props.ContainsKey(RoomKey)) raw = props[RoomKey] as string;
                }
                if (raw == _lastRaw) return _cache;
                _lastRaw = raw;
                List<BotInfo> list = new List<BotInfo>();
                if (!Util.Blank(raw))
                    foreach (string part in raw.Split(';'))
                    {
                        if (part.Length == 0) continue;
                        try { BotInfo b = BotInfo.Parse(part); if (b != null) list.Add(b); } catch (Exception e) { Log.Exception("parse bot", e); }
                    }
                _cache = list;
                return _cache;
            }
        }

        public static BotInfo ByUserId(string userId)
        {
            if (userId == null || !userId.StartsWith(UserPrefix)) return null;
            foreach (BotInfo b in Current) if (b.UserId == userId) return b;
            return null;
        }

        public static BotInfo ByActor(int actor)
        {
            if (actor < FirstActor) return null;
            foreach (BotInfo b in Current) if (b.ActorId == actor) return b;
            return null;
        }

        public static bool IsBotActor(int actor) { return ByActor(actor) != null; }

        public static PhotonPlayer FakePlayer(int actor)
        {
            BotInfo b = ByActor(actor);
            if (b == null) return null;
            PhotonPlayer p;
            if (_fake.TryGetValue(actor, out p) && p != null && p.name == b.Name) return p;
            p = new PhotonPlayer(false, actor, b.Name);
            try { R.Set(p, "userId", b.UserId); } catch { }
            _fake[actor] = p;
            return p;
        }

        public static List<ExpectedPlayer> ExpectedPlayers()
        {
            List<ExpectedPlayer> list = new List<ExpectedPlayer>();
            foreach (BotInfo b in Current)
                list.Add(new ExpectedPlayer
                {
                    PlayerId = b.ActorId, IsMe = false, TeamId = b.Team, UserId = b.UserId, Name = b.Name,
                    Level = b.Level, Xp = 0, DeckName = b.Deck, TruckName = b.Truck, WheelName = b.Wheel
                });
            return list;
        }

        public static void Write(List<BotInfo> bots)
        {
            string raw = string.Join(";", bots.Select(b => b.Serialize()).ToArray());
            var props = new ExitGames.Client.Photon.Hashtable();
            props[RoomKey] = raw;
            PhotonNetwork.room.SetCustomProperties(props);
        }
    }

    public static class Bots
    {
        public static readonly List<BotBrain> Active = new List<BotBrain>();
        public static readonly List<Vector3> Points = new List<Vector3>();
        static int _pointsKey = -1;
        static readonly string[] Names =
        {
            "Ace", "Blaze", "Cruz", "Dash", "Echo", "Flip", "Gnar", "Haze", "Ivy", "Jett", "Kai", "Lux",
            "Moxie", "Nova", "Ollie", "Pixel", "Rio", "Sky", "Tash", "Vex"
        };

        /// <summary>Host only, right before the match starts: decide how many bots and which team each joins.</summary>
        public static void PrepareForMatch()
        {
            if (!PhotonNetwork.inRoom || !PhotonNetwork.isMasterClient) return;
            Config.EnsureLoaded();
            int max = PhotonNetwork.room.maxPlayers;
            int perTeam = Mathf.Max(1, max / 2);
            Dictionary<string, int> dist = new Dictionary<string, int>();
            var props = PhotonNetwork.room.customProperties;
            if (props.ContainsKey("teamDistribution"))
            {
                try { dist = JsonConvert.DeserializeObject<Dictionary<string, int>>(props["teamDistribution"] as string) ?? dist; }
                catch (Exception e) { Log.Exception("read teams", e); }
            }
            int[] counts = new int[2];
            foreach (PhotonPlayer p in PhotonNetwork.playerList)
            {
                int t;
                if (SplitScreen.Active && p.isLocal) counts[SplitScreen.PlayerOneTeam - 1]++;   // 1.9.17: Player 1's chosen team
                else if (p.userId != null && dist.TryGetValue(p.userId, out t)) counts[Mathf.Clamp(t, 0, 1)]++;
                else counts[counts[0] <= counts[1] ? 0 : 1]++;
            }
            // 1.9.17: split-screen players 2-4 first (their own teams), then bots fill the rest
            List<BotInfo> bots = SplitScreen.Guests(counts);
            int guests = bots.Count;
            bool fill = PhotonNetwork.offlineMode || Config.FillWithBots;
            int humans = PhotonNetwork.room.playerCount + guests;
            int wanted = fill ? Mathf.Max(0, max - humans) : 0;
            List<string> names = Names.OrderBy(n => UnityEngine.Random.value).ToList();
            for (int i = 0; i < wanted; i++)
            {
                int team = counts[0] <= counts[1] ? 0 : 1;
                if (counts[team] >= perTeam) team = 1 - team;
                if (counts[team] >= perTeam) break;
                BotInfo b = new BotInfo
                {
                    ActorId = BotRegistry.FirstActor + bots.Count,
                    UserId = BotRegistry.UserPrefix + (bots.Count + 1),
                    Name = "BOT " + names[i % names.Count],
                    Team = team + 1,
                    Slot = counts[team],
                    Deck = LocalBackend.RandomItem("deck"),
                    Truck = LocalBackend.RandomItem("truck"),
                    Wheel = LocalBackend.RandomItem("wheel"),
                    Skill = Config.BotSkill,
                    Level = UnityEngine.Random.Range(3, 25)
                };
                counts[team]++;
                bots.Add(b);
            }
            BotRegistry.Write(bots);
            Log.Info("Bots for this match: " + (bots.Count - guests) + " (" + Config.SkillName + ")" + (guests > 0 ? ", plus " + guests + " split-screen player(s)" : "") + ". Teams: " + counts[0] + " vs " + counts[1]);
        }

        /// <summary>Host only: create the bots' skaters the same way the game creates players' skaters.</summary>
        public static void SpawnAvatars()
        {
            if (!PhotonNetwork.isMasterClient) return;
            Active.Clear();
            foreach (BotInfo b in BotRegistry.Current)
            {
                try
                {
                    object[] data = { b.Deck, b.Truck, b.Wheel, b.UserId, b.Slot, b.Name };
                    GameObject go = PhotonNetwork.InstantiateSceneObject("Player/player_skateboard_networked", Vector3.zero, Quaternion.identity, 0, data);
                    if (go == null) { Log.Error("Could not create skater for " + b.Name); continue; }
                    go.GetComponent<PhotonView>().TransferOwnership(b.ActorId);
                }
                catch (Exception e) { Log.Exception("spawn " + b.Name, e); }
            }
        }

        static BotInfo HostBot(PlayerDefinition pd)
        {
            if (pd == null || !PhotonNetwork.isMasterClient) return null;
            return BotRegistry.ByUserId(pd.Owner);
        }

        public static void BeforeSetup(PlayerDefinition pd)
        {
            try
            {
                BotInfo b = HostBot(pd);
                if (b == null) return;
                Player player = pd.GetComponent<Player>();
                if (player != null && SplitScreen.BeforeSetup(player, b)) return;   // 1.9.17: a split-screen player's own camera
                if (player != null) player.CameraController = BotCams.Create(player);
            }
            catch (Exception e) { Log.Exception("BeforeSetup", e); }
        }

        public static void AfterSetup(PlayerDefinition pd)
        {
            try
            {
                BotInfo b = HostBot(pd);
                if (b == null)
                {
                    // 1.9.17: in split-screen, Player 1's controls (made by the game) hear only Player 1's controller
                    PlayerState ps = pd != null ? pd.GetComponent<PlayerState>() : null;
                    Player me = pd != null ? pd.GetComponent<Player>() : null;
                    if (SplitScreen.Active && ps != null && ps.IsLocal && me != null) SplitScreen.BindPlayerOne(me.Input.Controls);
                    return;
                }
                Player player = pd.GetComponent<Player>();
                if (player == null) return;
                if (SplitScreen.AfterSetup(pd, player, b)) return;   // 1.9.17: a split-screen player, not a bot
                BotInputState input = new BotInputState();
                player.Input.Controls = BotControls.Create(input);
                SpawnLocator locator = UnityEngine.Object.FindObjectOfType<SpawnLocator>();
                if (locator != null)
                {
                    List<Transform> spawns = b.Team == 1 ? locator.Team1SpawnPoints : locator.Team2SpawnPoints;
                    player.MovementController.PlayerSpawner = PlayerRespawner.Create(spawns, b.Slot);
                }
                player.MovementController.PlayerCameraController = player.CameraController;
                player.MovementController.InitialSpawn();
                Active.RemoveAll(x => x.Player == player);
                Active.Add(new BotBrain(b, player, input));
            }
            catch (Exception e) { Log.Exception("AfterSetup", e); }
        }

        /// <summary>Host migration made this PC the host: drive the bots that the old host drove (their skaters stay where
        /// they are; this game had them as remote skaters until now).</summary>
        public static int TakeOver()
        {
            if (!PhotonNetwork.isMasterClient) return 0;
            int n = 0, wired = 0, grinds = 0;
            SpawnLocator locator = UnityEngine.Object.FindObjectOfType<SpawnLocator>();
            foreach (PlayerDefinition pd in UnityEngine.Object.FindObjectsOfType<PlayerDefinition>())
            {
                try
                {
                    BotInfo b = BotRegistry.ByUserId(pd.Owner);
                    Player player = b != null ? pd.GetComponent<Player>() : null;
                    if (player == null || Active.Any(x => x.Player == player)) continue;
                    if (player.CameraController == null) player.CameraController = BotCams.Create(player);
                    BotInputState input = new BotInputState();
                    player.Input.Controls = BotControls.Create(input);
                    if (locator != null)
                    {
                        List<Transform> spawns = b.Team == 1 ? locator.Team1SpawnPoints : locator.Team2SpawnPoints;
                        player.MovementController.PlayerSpawner = PlayerRespawner.Create(spawns, b.Slot);
                    }
                    player.MovementController.PlayerCameraController = player.CameraController;
                    wired += BotCams.Wire(player);
                    if (EndShownGrind(player.GrindController)) grinds++;
                    BotBrain brain = new BotBrain(b, player, input);
                    Active.Add(brain);
                    brain.Activate();
                    n++;
                }
                catch (Exception e) { Log.Exception("take over bot", e); }
            }
            if (wired > 0) Log.Info("Gave " + wired + " skater part(s) of the taken-over bots their stand-in camera");
            if (grinds > 0) Log.Info("Ended " + grinds + " grind(s) the taken-over bots were in on the old host (this copy had no rail for them)");
            return n;
        }

        static readonly FieldInfo _fCurrentSpline = typeof(GrindController).GetField("_currentSpline", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// A bot taken over in the middle of a grind: on this copy it was someone else's skater, shown grinding but with no
        /// rail (the old host had it), so its physics and trick names failed every frame (NullReferenceException in
        /// GrindController.TraverseSpline, ArgumentNullException in TrickNamer). True if the grind has to be ended.
        /// </summary>
        public static bool ShownGrindOnly(GrindController g)
        {
            if (g == null || !(g.IsGrinding || g.IsSnapping)) return false;
            return _fCurrentSpline == null || (_fCurrentSpline.GetValue(g) as UnityEngine.Object) == null;
        }

        static bool EndShownGrind(GrindController g)
        {
            try
            {
                if (!ShownGrindOnly(g)) return false;
                g.OnTeleport();   // drops the grind where the bot is (no move; the teleport flag only skips the exit speed)
                return true;
            }
            catch (Exception e) { Log.Exception("end a taken-over bot's grind", e); return false; }
        }

        public static void OnPlayingStarted()
        {
            if (!PhotonNetwork.isMasterClient) return;
            foreach (BotBrain brain in Active) brain.Activate();
            if (Active.Count > 0) Log.Info(Active.Count + " bot(s) skating");
        }

        public static void OnMatchEnded()
        {
            foreach (BotBrain brain in Active) brain.Shutdown();
            Active.Clear();
            BotCams.Clear();
            try { SplitScreen.OnMatchEnded(); } catch (Exception e) { Log.Exception("split-screen end", e); }
        }

        public static void Tick(float dt)
        {
            for (int i = 0; i < Active.Count; i++)
            {
                BotBrain b = Active[i];
                try { b.Tick(dt); } catch (Exception e) { Log.Exception("bot " + b.Info.Name, e); }
            }
        }

        public static void EnsurePoints()
        {
            SpawnLocator locator = UnityEngine.Object.FindObjectOfType<SpawnLocator>();
            int key = locator != null ? locator.GetInstanceID() : 0;
            if (CustomMaps.Active != null)
            {
                // extra maps: targets sampled on the new geometry only (the old arena is switched off)
                int ckey = -1000 - CustomMaps.BuildCount;
                if (ckey == _pointsKey && Points.Count > 0) return;
                CustomMaps.EnsureBotPoints();
                if (CustomMaps.BotPoints.Count > 0)
                {
                    _pointsKey = ckey;
                    Points.Clear();
                    if (locator != null)
                    {
                        foreach (Transform t in locator.Team1SpawnPoints) if (t != null) Points.Add(t.position);
                        foreach (Transform t in locator.Team2SpawnPoints) if (t != null) Points.Add(t.position);
                    }
                    Points.AddRange(CustomMaps.BotPoints);
                    Log.Info("Bot navigation: " + Points.Count + " target points on " + CustomMaps.Active.Name);
                    return;
                }
            }
            if (key == _pointsKey && Points.Count > 0) return;
            _pointsKey = key;
            Points.Clear();
            if (locator == null) return;
            List<Vector3> anchors = new List<Vector3>();
            foreach (Transform t in locator.Team1SpawnPoints) if (t != null) anchors.Add(t.position);
            foreach (Transform t in locator.Team2SpawnPoints) if (t != null) anchors.Add(t.position);
            if (anchors.Count == 0) return;
            Points.AddRange(anchors);
            Bounds b = new Bounds(anchors[0], Vector3.zero);
            foreach (Vector3 a in anchors) b.Encapsulate(a);
            float minY = b.min.y - 8f, maxY = b.max.y + 10f;
            b.Expand(new Vector3(60f, 0f, 60f));
            int mask = LayerMaskExtensions.GroundedMask;
            System.Random rng = new System.Random(key);
            for (int i = 0; i < 700 && Points.Count < 160; i++)
            {
                float x = b.min.x + (float)rng.NextDouble() * b.size.x;
                float z = b.min.z + (float)rng.NextDouble() * b.size.z;
                RaycastHit hit;
                if (Physics.Raycast(new Vector3(x, maxY + 60f, z), Vector3.down, out hit, 250f, mask, QueryTriggerInteraction.Ignore)
                    && hit.normal.y > 0.85f && hit.point.y >= minY && hit.point.y <= maxY)
                    Points.Add(hit.point);
            }
            Log.Info("Bot navigation: " + Points.Count + " target points on this map");
        }
    }

    // ---------------- input injection ----------------
    public class BotInputState
    {
        readonly Dictionary<string, float> _desired = new Dictionary<string, float>();
        readonly Dictionary<string, float> _cur = new Dictionary<string, float>();
        readonly Dictionary<string, float> _prev = new Dictionary<string, float>();
        public bool Enabled;

        public void Set(string action, float value) { _desired[action] = value; }
        public void ClearDesired() { _desired.Clear(); }

        public void Commit()
        {
            _prev.Clear();
            foreach (var kv in _cur) _prev[kv.Key] = kv.Value;
            _cur.Clear();
            if (Enabled) foreach (var kv in _desired) _cur[kv.Key] = kv.Value;
        }

        public float Value(string a) { float v; return Enabled && _cur.TryGetValue(a, out v) ? v : 0f; }
        float Prev(string a) { float v; return _prev.TryGetValue(a, out v) ? v : 0f; }
        public bool IsPressed(string a) { return Mathf.Abs(Value(a)) > 0.5f; }
        public bool WasPressed(string a) { return IsPressed(a) && !(Mathf.Abs(Prev(a)) > 0.5f); }
        public bool WasReleased(string a) { return !IsPressed(a) && Mathf.Abs(Prev(a)) > 0.5f; }
        public bool HasChanged(string a) { return !Mathf.Approximately(Value(a), Prev(a)); }
    }

    public class BotControlTrigger : UnityControlTrigger
    {
        readonly BotInputState _s;
        readonly string _name;
        public BotControlTrigger(BotInputState s, string name) { _s = s; _name = name; }
        public override bool WasPressed() { return _s.WasPressed(_name); }
        public override bool WasReleased() { return _s.WasReleased(_name); }
        public override bool IsPressed() { return _s.IsPressed(_name); }
        public override bool HasChanged() { return _s.HasChanged(_name); }
        public override float ControlValue() { return _s.Value(_name); }
    }

    public static class BotControls
    {
        static FieldInfo _triggerField;

        /// <summary>A normal PlayerControls set whose every action reads from the bot instead of a keyboard/controller.</summary>
        public static PlayerControls Create(BotInputState input)
        {
            UnityControllerConfig cfg = new UnityControllerConfigLoader().Load(UnityControllerConfigLoader.PlayerType.MainPlayer);
            PlayerControls controls = new PlayerControls(cfg);
            try { controls.Enabled = false; } catch { }
            if (_triggerField == null) _triggerField = typeof(UnityPlayerControllerAction).GetField("_controlTrigger", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var kv in controls.Controller.Actions.ToList())
            {
                UnityPlayerControllerAction action = kv.Value as UnityPlayerControllerAction;
                if (action == null) continue;
                UnityControlTrigger old = _triggerField.GetValue(action) as UnityControlTrigger;
                BotControlTrigger t = new BotControlTrigger(input, kv.Key);
                t.Condition = old != null && old.Condition != null ? old.Condition : new Condition { Held = true };
                _triggerField.SetValue(action, t);
            }
            return controls;
        }

        public static void Destroy(PlayerControls controls)
        {
            if (controls == null) return;
            try
            {
                foreach (string key in controls.Controller.Actions.Keys.ToList()) controls.Controller.RemoveAction(key);
            }
            catch (Exception e) { Log.Exception("release bot actions", e); }
            try
            {
                MethodInfo m = controls.GetType().GetMethod("Destroy", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                if (m != null) m.Invoke(controls, null);
            }
            catch (Exception e) { Log.Exception("destroy bot controls", e); }
        }
    }

    // ---------------- camera stand-in (so bots never move or shake your camera) ----------------
    public class BotGameCamera : IGameCamera
    {
        readonly Player _player;
        public BotGameCamera(Player player) { _player = player; }
        public CameraShake CameraShake { get { return null; } }
        public Vector3 Forward
        {
            get
            {
                if (_player == null) return Vector3.forward;
                Vector3 f = _player.transform.forward;
                if (_player.MovementController != null && _player.MovementController.ThrustInverted) f = -f;
                f.y = 0f;
                return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            }
        }
        public void Dispose() { }
        public void TurnOff() { }
        public void TurnOn() { }
        public Vector3 WorldToViewportPoint(Vector3 targetPosition) { return Vector3.zero; }
        public void SetFov(float fov) { }
    }

    public static class BotCams
    {
        static readonly Dictionary<int, BotGameCamera> _cams = new Dictionary<int, BotGameCamera>();
        static readonly List<GameObject> _objects = new List<GameObject>();

        public static PlayerCameraController Create(Player player)
        {
            GameObject go = new GameObject("DSR_BotCamera");
            go.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(go);
            PlayerCameraController pcc = go.AddComponent<PlayerCameraController>();
            _cams[pcc.GetInstanceID()] = new BotGameCamera(player);
            _objects.Add(go);
            return pcc;
        }

        // Called from generated guard methods in Assembly-CSharp for every camera call made by skater code.
        public static bool IsDummy(object o)
        {
            UnityEngine.Object u = o as UnityEngine.Object;
            if (ReferenceEquals(u, null) || _cams.Count == 0) return false;
            return _cams.ContainsKey(u.GetInstanceID());
        }

        /// <summary>
        /// The guards' test: a bot's stand-in camera, or no camera at all (a skater with no camera can't shake or
        /// cushion one: doing nothing beats a NullReferenceException in the middle of the skater's physics).
        /// </summary>
        public static bool Skip(object o)
        {
            return ReferenceEquals(o, null) || IsDummy(o);
        }

        /// <summary>
        /// A bot taken over after a host change was set up as someone else's skater, with no camera: its parts
        /// (score tracker, grind controller, ...) kept that empty camera. Give them the stand-in one.
        /// </summary>
        public static int Wire(Player player)
        {
            PlayerCameraController cam = player.CameraController;
            if (cam == null) return 0;
            HashSet<MonoBehaviour> parts = new HashSet<MonoBehaviour>(player.GetComponentsInChildren<MonoBehaviour>(true));
            foreach (MonoBehaviour mb in new MonoBehaviour[] { player.ScoreTracker, player.GrindController, player.MovementController })
                if (mb != null) parts.Add(mb);
            int n = 0;
            foreach (MonoBehaviour mb in parts)
            {
                if (mb == null) continue;
                for (Type t = mb.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                    foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (f.FieldType != typeof(PlayerCameraController)) continue;
                        if ((f.GetValue(mb) as UnityEngine.Object) != null) continue;
                        f.SetValue(mb, cam);
                        n++;
                    }
            }
            return n;
        }

        public static object GameCameraFor(object o)
        {
            UnityEngine.Object u = o as UnityEngine.Object;
            BotGameCamera c;
            if (!ReferenceEquals(u, null) && _cams.TryGetValue(u.GetInstanceID(), out c)) return c;
            return null;
        }

        public static void Clear()
        {
            foreach (GameObject go in _objects) if (go) UnityEngine.Object.Destroy(go);
            _objects.Clear();
            _cams.Clear();
        }
    }

    // ---------------- the AI ----------------
    public class BotBrain
    {
        public readonly BotInfo Info;
        public readonly Player Player;
        readonly BotInputState _in;
        readonly SkateboardPhysicsControl _phys;
        readonly GrindController _grind;
        readonly ShockwaveController _shock;
        readonly Transform _tf;
        readonly Rigidbody _rb;
        bool _active;
        Action _oob;

        readonly float _trickMin, _trickMax, _spinChance, _flipChance, _grindChance, _shockChance, _noise;

        Vector3 _target;
        bool _hasTarget;
        float _targetTimer, _trickTimer, _groundTime, _airTime, _jumpHold, _brakeHold, _brakeCooldown;
        float _stuckTime, _recoverTime, _recoverTurn, _resetCooldown, _selfRightCooldown;
        float _grindTime, _grindDuration = 1.2f, _grindTryCooldown, _shockCooldown, _scan;
        float _noiseValue, _noiseTimer;
        bool _wasGrounded, _spinning, _kickPending, _enemyNear;
        float _spinTarget, _spinAccum, _kickDelay;
        int _spinDir;
        string _rotAxis = "Yaw";
        float _signFwd = 1f, _signSwitch = 1f, _lastHeading;
        int _votesFwd, _votesSwitch;
        bool _haveHeading;
        static int _mask = -1;
        static float _rosterTime = -10f;
        static PlayerState[] _roster = new PlayerState[0];

        public BotBrain(BotInfo info, Player player, BotInputState input)
        {
            Info = info;
            Player = player;
            _in = input;
            _phys = player.MovementController;
            _grind = player.GrindController;
            _shock = player.ShockwaveController;
            _tf = player.transform;
            _rb = _phys != null ? _phys.SkateboardRigidbody : player.GetComponent<Rigidbody>();
            switch (info.Skill)
            {
                case 0: _trickMin = 3.5f; _trickMax = 6.5f; _spinChance = 0.15f; _flipChance = 0f; _grindChance = 0.1f; _shockChance = 0.2f; _noise = 0.25f; break;
                case 2: _trickMin = 1.2f; _trickMax = 2.6f; _spinChance = 0.5f; _flipChance = 0.25f; _grindChance = 0.6f; _shockChance = 0.9f; _noise = 0.05f; break;
                default: _trickMin = 2.0f; _trickMax = 4.0f; _spinChance = 0.4f; _flipChance = 0.08f; _grindChance = 0.35f; _shockChance = 0.5f; _noise = 0.12f; break;
            }
            if (_mask == -1) _mask = LayerMaskExtensions.GroundedMask;
        }

        public void Activate()
        {
            try
            {
                _phys.SkateboardRigidbody.isKinematic = false;
                Player.Input.enabled = true;
                _phys.enabled = true;
                _grind.enabled = true;
                _shock.enabled = true;
                Player.ScoreTracker.enabled = true;
                Player.VFX.enabled = true;
                Player.ScoreTracker.PaintingEnabled = true;
                _oob = OnOutOfBounds;
                _phys.OnOutOfBounds = (Action)Delegate.Combine(_phys.OnOutOfBounds, _oob);
                _trickTimer = UnityEngine.Random.Range(1f, 3f);
                _active = true;
            }
            catch (Exception e) { Log.Exception("activate " + Info.Name, e); }
        }

        public void Shutdown()
        {
            _active = false;
            _in.Enabled = false;
            _in.ClearDesired();
            _in.Commit();
            try { if (_phys != null && _oob != null) _phys.OnOutOfBounds = (Action)Delegate.Remove(_phys.OnOutOfBounds, _oob); } catch { }
            try { if (Player != null && Player.Input != null) BotControls.Destroy(Player.Input.Controls); } catch { }
        }

        void OnOutOfBounds()
        {
            try { _phys.OutOfBoundsTeleport(); _hasTarget = false; } catch (Exception e) { Log.Exception("bot out of bounds", e); }
        }

        public void Tick(float dt)
        {
            _in.ClearDesired();
            try
            {
                if (!_active || Player == null || _phys == null || !_phys.enabled) { _in.Enabled = false; return; }
                _in.Enabled = true;
                Think(dt);
            }
            finally { _in.Commit(); }
        }

        void Think(float dt)
        {
            _jumpHold -= dt; _brakeHold -= dt; _brakeCooldown -= dt; _recoverTime -= dt; _resetCooldown -= dt;
            _selfRightCooldown -= dt; _grindTryCooldown -= dt; _shockCooldown -= dt; _targetTimer -= dt; _scan -= dt;

            Vector3 pos = _tf.position;
            Vector3 hv = Util.Flat(_phys.Velocity);
            float speed = hv.magnitude;
            bool grinding = _grind != null && (_grind.IsGrinding || _grind.IsSnapping);
            bool grounded = _phys.IsGrounded;

            if (_phys.IsStunned) return;

            if (_phys.OnRoofOrSide && !_phys.IsSelfRighting)
            {
                if (_selfRightCooldown <= 0f) { _jumpHold = 0.15f; _selfRightCooldown = 1f; }
                if (_jumpHold > 0f) _in.Set("Jump", 1f);
                return;
            }

            if (grinding)
            {
                _grindTime += dt;
                _in.Set("Grind Hold", 1f);
                _in.Set("Accelerate", 1f);
                if (_grindTime > _grindDuration && _jumpHold <= 0f) { _jumpHold = 0.12f; _grindTime = 0f; }
                if (_jumpHold > 0f) _in.Set("Jump", 1f);
                _wasGrounded = false;
                return;
            }
            _grindTime = 0f;

            if (grounded) { if (!_wasGrounded) OnLanded(); _groundTime += dt; _airTime = 0f; }
            else { if (_wasGrounded) OnTakeoff(); _airTime += dt; _groundTime = 0f; }
            _wasGrounded = grounded;

            if (_scan <= 0f) { _scan = 0.5f; ScanEnemies(pos); }

            // ---- where to go ----
            if (!_hasTarget || _targetTimer <= 0f || Util.Flat(_target - pos).magnitude < 5f) PickTarget(pos);

            Vector3 fwd = Util.Flat(_tf.forward);
            if (_phys.ThrustInverted) fwd = -fwd;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 dir = speed > 2.5f ? hv / speed : fwd;
            Vector3 to = Util.Flat(_target - pos);
            float dist = to.magnitude;
            Vector3 toN = dist > 0.01f ? to / dist : dir;
            float ang = Util.SignedAngleRight(dir, toN);

            float avoid = grounded ? Avoidance(pos, dir, speed) : 0f;
            _noiseTimer -= dt;
            if (_noiseTimer <= 0f) { _noiseValue = UnityEngine.Random.Range(-_noise, _noise); _noiseTimer = UnityEngine.Random.Range(0.4f, 1.2f); }
            float steer = Mathf.Clamp(ang / 35f, -1f, 1f) + avoid + _noiseValue;
            if (_recoverTime > 0f) steer = _recoverTurn;
            steer = Mathf.Clamp(steer, -1f, 1f);
            Calibrate(dir, steer, grounded, speed);
            float sign = _phys.ThrustInverted ? _signSwitch : _signFwd;
            _in.Set("Turn", steer * sign);

            float accel = Mathf.Abs(ang) < 110f ? 1f : 0.4f;
            if (_recoverTime > 0f) accel = 0.6f;

            if (grounded && Mathf.Abs(ang) > 140f && speed < 7f && _brakeCooldown <= 0f) { _brakeHold = 0.1f; _brakeCooldown = 2.5f; }
            if (_brakeHold > 0f) { _in.Set("Brake", 1f); accel = 0f; }
            _in.Set("Accelerate", accel);

            // ---- stuck handling ----
            if (grounded && accel > 0.5f && speed < 1.2f && _recoverTime <= 0f) _stuckTime += dt;
            else if (speed > 3f) _stuckTime = 0f;
            if (_stuckTime > 2.5f && _recoverTime <= 0f)
            {
                _recoverTime = 1.2f;
                _recoverTurn = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                _brakeHold = 0.1f;
                _hasTarget = false;
            }
            if (_stuckTime > 9f && _resetCooldown <= 0f)
            {
                _in.Set("Reset Position", 1f);
                _resetCooldown = 10f;
                _stuckTime = 0f;
                _hasTarget = false;
            }

            // ---- tricks (landing tricks is what paints the map) ----
            if (grounded)
            {
                _trickTimer -= dt;
                if (_trickTimer <= 0f && speed > 5f && _groundTime > 0.4f && _recoverTime <= 0f && Mathf.Abs(avoid) < 0.3f)
                {
                    _jumpHold = 0.12f;
                    _trickTimer = UnityEngine.Random.Range(_trickMin, _trickMax);
                }
            }
            if (_jumpHold > 0f) _in.Set("Jump", 1f);

            if (!grounded)
            {
                if (_grindTryCooldown <= 0f && _airTime > 0.1f && UnityEngine.Random.value < _grindChance * dt * 3f)
                {
                    _in.Set("Grind Start", 1f);
                    _grindTryCooldown = 0.5f;
                    _grindDuration = UnityEngine.Random.Range(0.8f, 2.2f);
                }
                if (_spinning && _rb != null)
                {
                    Vector3 axis = _rotAxis == "Roll" ? _tf.forward : _tf.up;
                    _spinAccum += Mathf.Abs(Vector3.Dot(_rb.angularVelocity, axis)) * Mathf.Rad2Deg * dt;
                    if (_spinAccum < _spinTarget - 35f && _airTime < 1.6f)
                    {
                        _in.Set(_rotAxis, _spinDir);
                        if (_kickPending && _airTime > _kickDelay) { _in.Set("Kick", 1f); _kickPending = false; }
                    }
                    else _spinning = false;
                }
            }

            // ---- shockwave enemies that are close ----
            if (_shock != null && _shock.IsCharged && _enemyNear && _shockCooldown <= 0f)
            {
                if (UnityEngine.Random.value < _shockChance) _in.Set("Fire Shockwave", 1f);
                _shockCooldown = 1.5f;
            }
        }

        void OnTakeoff()
        {
            _spinning = false; _kickPending = false; _spinAccum = 0f;
            float r = UnityEngine.Random.value;
            _spinDir = UnityEngine.Random.value < 0.5f ? -1 : 1;
            if (r < _flipChance)
            {
                _spinning = true; _rotAxis = "Roll"; _spinTarget = 360f; _kickPending = true; _kickDelay = 0.08f;
            }
            else if (r < _flipChance + _spinChance)
            {
                _spinning = true; _rotAxis = "Yaw";
                _spinTarget = (Info.Skill >= 2 && UnityEngine.Random.value < 0.4f) ? 360f : 180f;
                _kickPending = UnityEngine.Random.value < 0.7f; _kickDelay = 0.1f;
            }
        }

        void OnLanded() { _spinning = false; _kickPending = false; }

        void PickTarget(Vector3 pos)
        {
            Bots.EnsurePoints();
            List<Vector3> pts = Bots.Points;
            _targetTimer = UnityEngine.Random.Range(10f, 18f);
            _hasTarget = true;
            if (pts.Count == 0)
            {
                _target = pos + Util.RotateY(Util.Flat(_tf.forward).normalized, UnityEngine.Random.Range(-90f, 90f)) * 30f;
                return;
            }
            for (int i = 0; i < 10; i++)
            {
                Vector3 p = pts[UnityEngine.Random.Range(0, pts.Count)];
                if (Util.Flat(p - pos).magnitude > 15f) { _target = p; return; }
            }
            _target = pts[UnityEngine.Random.Range(0, pts.Count)];
        }

        float Avoidance(Vector3 pos, Vector3 dir, float speed)
        {
            Vector3 o = pos + Vector3.up * 0.7f;
            float range = Mathf.Clamp(5f + speed * 0.5f, 5f, 14f);
            float c = Clear(o, dir, range);
            if (c >= range) return 0f;
            float l = Clear(o, Util.RotateY(dir, -40f), range);
            float r = Clear(o, Util.RotateY(dir, 40f), range);
            float side = r >= l ? 1f : -1f;
            return side * Mathf.Clamp01((1f - c / range) * 1.6f);
        }

        static float Clear(Vector3 o, Vector3 d, float range)
        {
            RaycastHit h;
            if (Physics.Raycast(o, d, out h, range, _mask, QueryTriggerInteraction.Ignore) && h.normal.y < 0.55f) return h.distance;
            return range;
        }

        // Learns which way "Turn" steers (it may differ when riding switch) from how the heading actually changes.
        void Calibrate(Vector3 dir, float steer, bool grounded, float speed)
        {
            float heading = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            if (!_haveHeading) { _lastHeading = heading; _haveHeading = true; return; }
            float delta = Mathf.DeltaAngle(_lastHeading, heading);
            _lastHeading = heading;
            if (!grounded || speed < 4f || Mathf.Abs(steer) < 0.6f || Mathf.Abs(delta) < 0.4f || _recoverTime > 0f) return;
            int vote = Mathf.Sign(delta) == Mathf.Sign(steer) ? 1 : -1;
            if (_phys.ThrustInverted)
            {
                _votesSwitch = Mathf.Clamp(_votesSwitch + vote, -40, 40);
                if (_votesSwitch <= -25) { _signSwitch = -_signSwitch; _votesSwitch = 0; }
            }
            else
            {
                _votesFwd = Mathf.Clamp(_votesFwd + vote, -40, 40);
                if (_votesFwd <= -25) { _signFwd = -_signFwd; _votesFwd = 0; }
            }
        }

        void ScanEnemies(Vector3 pos)
        {
            if (Time.time - _rosterTime > 3f) { _roster = UnityEngine.Object.FindObjectsOfType<PlayerState>(); _rosterTime = Time.time; }
            _enemyNear = false;
            int myTeam = Info.Team;
            foreach (PlayerState ps in _roster)
            {
                if (ps == null || ps.TeamId == myTeam || ps.TeamId == 0) continue;
                if ((ps.transform.position - pos).sqrMagnitude < 81f) { _enemyNear = true; break; }
            }
        }
    }
}
