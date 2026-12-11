// Decksplash Revived 1.9.17 - split-screen: 2 to 4 players on one PC (Play > Play Offline > Split-Screen). Offline only.
//
// Joining: on the Split-Screen screen each player presses A / Cross on their controller (Enter on the keyboard) to take the
// next seat. Left / Right on that controller (arrow keys on the keyboard) switches their team, Y / Triangle (Backspace)
// leaves. Selecting a player's row and pressing A / Enter types a new name. Names and teams are saved per player number
// (DeckSplashRevival.ini [SplitScreen]) and stay until changed.
//
// In the match, Player 1 is the game's own local player. Players 2-4 are set up the way the mod sets up bots (an entry in
// the bot roster, a skater spawned for them, their team and name) but instead of the AI each one gets:
//   * controls tied to their own controller (a player's controls only hear their device; the keyboard and mouse belong
//     to whoever joined with them, or to Player 1 if nobody did),
//   * a camera rig and a HUD of their own, made the same way the game makes Player 1's (PlayerCameraController.Create,
//     the game's HUD prefab), each drawn into that player's part of the screen: 2 players top / bottom, 3 or 4 in
//     quarters (with 3, the fourth quarter shows the whole arena from above).
// The cameras keep the horizontal field of view of a full screen, and every camera is a sound listener (the game picks
// the nearest one for each sound).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using InControl;
using Bossa.Skateyboard;
using Bossa.Skateyboard.Controllers;
using Controllers;
using Game.Multiplayer.Camera;
using Game.Multiplayer.Camera.Trackers;
using Game.Multiplayer.Player;
using Game.Multiplayer.Spawn;
using UI.Player;

namespace DeckSplashRevival
{
    public class Seat
    {
        /// <summary>The player's controller; null = the keyboard and mouse.</summary>
        public InputDevice Device;
        public float JoinedAt;
        public bool Keyboard { get { return Device == null; } }
    }

    public static class SplitScreen
    {
        public const int MaxPlayers = 4;
        public const int Yellow = 1, Blue = 2;
        public static readonly List<Seat> Seats = new List<Seat>();
        /// <summary>A split-screen match is being started or played.</summary>
        public static bool Active;
        /// <summary>The join screen changed (someone joined, left or switched team).</summary>
        public static bool Changed;
        static bool _nameApplied;

        public static int Players { get { return Active ? Seats.Count : 0; } }

        // ---------------- names and teams (per player number, saved) ----------------
        public static string CleanName(string s)
        {
            if (s == null) return "";
            string t = new string(s.Where(c => !char.IsControl(c) && c != '|' && c != ';' && c != '=').ToArray()).Trim();
            return t.Length > 16 ? t.Substring(0, 16).Trim() : t;
        }

        public static string DefaultName(int seat) { return seat == 0 ? Identity.Name : "Player " + (seat + 1); }
        public static string NameOf(int seat) { string n = Config.SplitNames[seat]; return Util.Blank(n) ? DefaultName(seat) : n; }
        public static int TeamOf(int seat) { return Config.SplitTeams[seat] == Blue ? Blue : Yellow; }
        public static string TeamName(int team) { return team == Blue ? "Blue" : "Yellow"; }

        public static void SetName(int seat, string name)
        {
            string n = CleanName(name);
            Config.SplitNames[seat] = n == DefaultName(seat) ? "" : n;
            Config.Save();
            Changed = true;
            Log.Info("Split-screen: Player " + (seat + 1) + " is now called " + NameOf(seat));
        }

        public static void SwitchTeam(int seat)
        {
            Config.SplitTeams[seat] = TeamOf(seat) == Yellow ? Blue : Yellow;
            Config.Save();
            Changed = true;
        }

        /// <summary>"Keyboard", or the controller's kind and its number among the plugged-in controllers ("Xbox 2").</summary>
        public static string DeviceLabel(Seat s)
        {
            if (s == null) return "";
            if (s.Keyboard) return "Keyboard";
            List<InputDevice> pads = Pads().ToList();
            int n = pads.IndexOf(s.Device) + 1;
            return KindOf(s.Device) + (n > 0 ? " " + n : "");
        }

        public static string KindOf(InputDevice d)
        {
            string style = d.DeviceStyle.ToString(), name = d.Name ?? "";
            if (style.StartsWith("Xbox") || name.IndexOf("xbox", StringComparison.OrdinalIgnoreCase) >= 0) return "Xbox";
            if (style.StartsWith("PlayStation") || name.IndexOf("dualsense", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("dualshock", StringComparison.OrdinalIgnoreCase) >= 0) return "PlayStation";
            if (style.StartsWith("Nintendo") || name.IndexOf("switch", StringComparison.OrdinalIgnoreCase) >= 0) return "Switch";
            return "Controller";
        }

        /// <summary>A row of the join screen (kept short: the menu's buttons are narrow).</summary>
        public static string SeatLabel(int i)
        {
            if (i >= Seats.Count) return i == Seats.Count ? "P" + (i + 1) + ": press A / Cross (Enter) to join" : "P" + (i + 1) + ": -";
            return "P" + (i + 1) + ": " + NameOf(i) + " - " + TeamName(TeamOf(i)) + " - " + DeviceLabel(Seats[i]);
        }

        // ---------------- the join screen ----------------
        /// <summary>Someone joined in the last moments (their button press mustn't also press a menu row).</summary>
        public static bool JustJoined { get { return Seats.Any(s => Time.unscaledTime - s.JoinedAt < 0.4f); } }

        public static Seat SeatOf(InputDevice d) { return Seats.FirstOrDefault(s => d == null ? s.Keyboard : s.Device == d); }

        /// <summary>Each frame while the join screen is open: joining, switching team, leaving (typing: keyboard ignored).</summary>
        public static void LobbyTick(bool typing)
        {
            float now = Time.unscaledTime;
            for (int i = Seats.Count - 1; i >= 0; i--)
                if (!Seats[i].Keyboard && !Seats[i].Device.IsAttached) { Log.Info("Split-screen: Player " + (i + 1) + "'s controller was unplugged"); Seats.RemoveAt(i); Changed = true; }
            foreach (InputDevice d in Pads())
            {
                Seat s = SeatOf(d);
                if (s == null) { if (d.Action1.WasPressed && Seats.Count < MaxPlayers) Join(d); continue; }
                if (now - s.JoinedAt < 0.3f) continue;
                if (d.Action4.WasPressed) { Leave(s); continue; }
                if (d.DPadLeft.WasPressed || d.DPadRight.WasPressed || d.LeftStickLeft.WasPressed || d.LeftStickRight.WasPressed) SwitchTeam(Seats.IndexOf(s));
            }
            if (typing) return;
            Seat kb = SeatOf(null);
            if (kb == null)
            {
                if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && Seats.Count < MaxPlayers) Join(null);
            }
            else if (now - kb.JoinedAt >= 0.3f)
            {
                if (Input.GetKeyDown(KeyCode.Backspace)) Leave(kb);
                else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow)) SwitchTeam(Seats.IndexOf(kb));
            }
        }

        static IEnumerable<InputDevice> Pads()
        {
            List<InputDevice> l = new List<InputDevice>();
            try { foreach (InputDevice d in InputManager.Devices) if (d != null && d.IsAttached) l.Add(d); } catch { }
            return l;
        }

        /// <summary>The controller whose A / Cross is down right now (for a menu click), or null.</summary>
        public static InputDevice PressingPad()
        {
            foreach (InputDevice d in Pads()) if (d.Action1.WasPressed || d.Action1.IsPressed || d.Action1.WasReleased) return d;
            return null;
        }

        public static Seat Join(InputDevice d)
        {
            if (Seats.Count >= MaxPlayers || SeatOf(d) != null) return null;
            Seat s = new Seat { Device = d, JoinedAt = Time.unscaledTime };
            Seats.Add(s);
            Changed = true;
            Log.Info("Split-screen: Player " + Seats.Count + " (" + NameOf(Seats.Count - 1) + ") joined with " + DeviceLabel(s));
            return s;
        }

        public static void Leave(Seat s)
        {
            int i = Seats.IndexOf(s);
            if (i < 0) return;
            Seats.RemoveAt(i);
            Changed = true;
            Log.Info("Split-screen: Player " + (i + 1) + " (" + DeviceLabel(s) + ") left");
        }

        public static void ClearSeats() { Seats.Clear(); Changed = true; }

        /// <summary>Start Match on the join screen: the next offline match is split-screen.</summary>
        public static bool Begin()
        {
            if (Seats.Count < 2) return false;
            Active = true;
            Log.Info("Split-screen match: " + string.Join(", ", Seats.Select((s, i) => "P" + (i + 1) + " " + NameOf(i) + " (" + TeamName(TeamOf(i)) + ", " + DeviceLabel(s) + ")").ToArray()));
            return true;
        }

        /// <summary>The offline match is being created: Player 1 plays under their split-screen name.</summary>
        public static void ApplyPlayerOneName()
        {
            if (!Active) return;
            PhotonNetwork.playerName = NameOf(0);
            _nameApplied = true;
        }

        /// <summary>Back at the main menu: split-screen is over (until Start Match again), Player 1's own name back.</summary>
        public static void OnMainMenu()
        {
            Active = false;
            if (_nameApplied) { _nameApplied = false; try { Identity.ApplyToPhotonPlayer(); } catch (Exception e) { Log.Exception("restore name", e); } }
        }

        // ---------------- the match roster ----------------
        /// <summary>The room's size: big enough for the players on the fuller team (and their opponents).</summary>
        public static int MatchSize(int normal)
        {
            if (!Active) return normal;
            int yellow = 0, blue = 0;
            for (int i = 0; i < Seats.Count; i++) { if (TeamOf(i) == Blue) blue++; else yellow++; }
            int need = 2 * Mathf.Max(yellow, blue);
            int size = Mathf.Max(normal, need);
            return Mathf.Min(12, size + (size % 2));
        }

        /// <summary>Player 1's team (the game asks for the local player's team).</summary>
        public static int PlayerOneTeam { get { return TeamOf(0); } }

        /// <summary>Players 2-4 as roster entries (the bots come after them).</summary>
        public static List<BotInfo> Guests(int[] counts)
        {
            List<BotInfo> list = new List<BotInfo>();
            if (!Active) return list;
            for (int i = 1; i < Seats.Count; i++)
            {
                int team = TeamOf(i);
                list.Add(new BotInfo
                {
                    ActorId = BotRegistry.FirstActor + list.Count,
                    UserId = BotRegistry.UserPrefix + (list.Count + 1),
                    Name = NameOf(i),
                    Team = team,
                    Slot = counts[team - 1]++,
                    Deck = LocalBackend.RandomItem("deck"),
                    Truck = LocalBackend.RandomItem("truck"),
                    Wheel = LocalBackend.RandomItem("wheel"),
                    Skill = Config.BotSkill,
                    Level = Progress.Level,
                    Guest = i
                });
            }
            return list;
        }

        // ---------------- screen layout ----------------
        /// <summary>Player i's part of the screen (Unity viewport: 0..1 from the bottom left), with a thin gap between parts.</summary>
        public static Rect Layout(int players, int i, float gapX, float gapY)
        {
            Rect r;
            if (players <= 1) return new Rect(0, 0, 1, 1);
            if (players == 2) r = i == 0 ? new Rect(0f, 0.5f, 1f, 0.5f) : new Rect(0f, 0f, 1f, 0.5f);
            else r = new Rect((i % 2) * 0.5f, i < 2 ? 0.5f : 0f, 0.5f, 0.5f);
            // inner edges move apart by half the gap each
            float xMin = r.xMin > 0f ? r.xMin + gapX / 2f : r.xMin, xMax = r.xMax < 1f ? r.xMax - gapX / 2f : r.xMax;
            float yMin = r.yMin > 0f ? r.yMin + gapY / 2f : r.yMin, yMax = r.yMax < 1f ? r.yMax - gapY / 2f : r.yMax;
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        public static Rect LayoutNow(int i)
        {
            float gx = 4f / Mathf.Max(1, Screen.width), gy = 4f / Mathf.Max(1, Screen.height);
            return Layout(Players, i, gx, gy);
        }

        /// <summary>A vertical field of view that keeps a full screen's horizontal one in a part of the screen.</summary>
        public static float KeepHorizontal(float verticalFov, float screenAspect, float viewAspect)
        {
            if (viewAspect <= 0f || screenAspect <= 0f || Mathf.Abs(viewAspect - screenAspect) < 0.01f) return verticalFov;
            float h = Mathf.Tan(verticalFov * 0.5f * Mathf.Deg2Rad) * screenAspect;     // half-width at distance 1
            return Mathf.Clamp(2f * Mathf.Atan(h / viewAspect) * Mathf.Rad2Deg, 10f, 170f);
        }

        /// <summary>GameCamera.SetFov during split-screen.</summary>
        public static float AdjustFov(object gameCamera, float fov)
        {
            if (!Active) return fov;
            Component c = gameCamera as Component;
            Camera cam = c != null ? c.GetComponent<Camera>() : null;
            if (cam == null || cam.orthographic || cam.pixelHeight <= 0) return fov;
            return KeepHorizontal(fov, Screen.width / (float)Mathf.Max(1, Screen.height), cam.pixelWidth / (float)cam.pixelHeight);
        }

        // ---------------- one controller per player ----------------
        /// <summary>A player's controls hear only their own controller: a pad player's set has no keyboard or mouse keys,
        /// the keyboard player's set has no controller buttons. Player 1 keeps the keyboard too when nobody joined with it.</summary>
        public static int Bind(PlayerActionSet controls, Seat seat, bool keepKeyboard)
        {
            if (controls == null || seat == null) return 0;
            int removed = 0;
            foreach (PlayerAction a in controls.Actions.ToList())
            {
                foreach (BindingSource b in a.Bindings.ToList())
                {
                    bool keys = b is KeyBindingSource || b is MouseBindingSource;
                    bool pad = b is DeviceBindingSource || b is UnknownDeviceBindingSource;
                    if ((seat.Keyboard && pad) || (!seat.Keyboard && keys && !keepKeyboard)) { a.RemoveBinding(b); removed++; }
                }
            }
            controls.Device = seat.Keyboard ? null : seat.Device;
            if (seat.Keyboard)
            {
                // no device bindings are left, but make sure no controller is picked as the set's active one either
                foreach (InputDevice d in Pads()) if (!controls.ExcludeDevices.Contains(d)) controls.ExcludeDevices.Add(d);
            }
            return removed;
        }

        public static bool KeyboardFree { get { return SeatOf(null) == null; } }

        /// <summary>New controls for a player, like the game makes them (the saved bindings), tied to their controller.</summary>
        public static PlayerControls ControlsFor(Seat seat)
        {
            UnityControllerConfig cfg = new UnityControllerConfigLoader().Load(UnityControllerConfigLoader.PlayerType.MainPlayer);
            PlayerControls c = new PlayerControls(cfg);
            c.Load(new Data.Settings.Controls.ControlsSettingsLoader().CachedSettings.PlayerControls);
            Bind(c, seat, false);
            return c;
        }

        // ---------------- the match: cameras, HUDs, skaters ----------------
        public class Rig
        {
            public int Seat;
            public PlayerCameraController Cam;
            public HUD Hud;
            public Player Player;
            public PlayerDefinition Definition;
            public PlayerControls Controls;
            public Action OutOfBounds;
            public bool Live;
        }

        static readonly List<Rig> _rigs = new List<Rig>();
        static PlayerCameraController _p1Cam;
        static HUD _p1Hud;
        static Camera _backdrop, _overview;
        public static IList<Rig> Rigs { get { return _rigs; } }
        public static Camera Overview { get { return _overview; } }
        public static PlayerCameraController PlayerOneCamera { get { return _p1Cam; } }
        /// <summary>While a guest's HUD is readied, the HUD's "my player" is theirs.</summary>
        public static string HudOwner;

        public static Rig RigFor(BotInfo b) { return b == null || b.Guest <= 0 ? null : _rigs.FirstOrDefault(r => r.Seat == b.Guest); }
        public static Rig RigFor(Player p) { return p == null ? null : _rigs.FirstOrDefault(r => r.Player == p); }

        static Camera CameraOf(object gameOrUiCamera) { Component c = gameOrUiCamera as Component; return c != null ? c.GetComponent<Camera>() : null; }

        /// <summary>After the game made Player 1's camera rig and HUD (PrepareForGameState): the same for players 2-4.</summary>
        public static void AfterPrepare(object prepareState)
        {
            DestroyRigs();
            if (!Active) return;
            try
            {
                object next = R.Get<object>(prepareState, "_nextState");
                _p1Cam = (next != null ? R.Get<object>(next, "_playerCameraController") : null) as PlayerCameraController;
                _p1Hud = (next != null ? R.Get<object>(next, "_inGameHud") : null) as HUD;
                GameObject hudPrefab = R.Get<GameObject>(prepareState, "_loadedInGameHud");
                Camera p1 = _p1Cam != null ? CameraOf(_p1Cam.GameCamera) : null;
                UnityEngine.PostProcessing.PostProcessingBehaviour pp = p1 != null ? p1.GetComponent<UnityEngine.PostProcessing.PostProcessingBehaviour>() : null;
                if (_p1Cam == null || hudPrefab == null || pp == null || pp.Profile == null) { Log.Error("Split-screen: the game's camera rig or HUD wasn't found - playing without split-screen"); Active = false; return; }
                for (int i = 1; i < Seats.Count; i++)
                {
                    PlayerCameraController cam = (PlayerCameraController)PlayerCameraController.Create(pp.Profile);   // the same effect profile as Player 1's
                    cam.gameObject.name = "PlayerCamera P" + (i + 1);
                    GameObject hudGo = UnityEngine.Object.Instantiate(hudPrefab);
                    hudGo.name = "HudCanvas P" + (i + 1);
                    HUD hud = hudGo.GetComponent<HUD>();
                    hud.Inject(cam.GameCamera, cam.UICamera);
                    _rigs.Add(new Rig { Seat = i, Cam = cam, Hud = hud });
                }
                // behind everything: black, so the gaps between the parts are clean
                GameObject bd = new GameObject("DSR_SplitBackdrop");
                _backdrop = bd.AddComponent<Camera>();
                _backdrop.clearFlags = CameraClearFlags.SolidColor;
                _backdrop.backgroundColor = Color.black;
                _backdrop.cullingMask = 0;
                _backdrop.depth = -50f;
                ApplyLayout();
                Log.Info("Split-screen: " + Seats.Count + " players - camera rigs and HUDs ready for players 2-" + Seats.Count);
            }
            catch (Exception e) { Log.Exception("split-screen rigs", e); }
        }

        /// <summary>Every player's game camera and UI camera (their HUD) to their part of the screen.</summary>
        public static void ApplyLayout()
        {
            if (!Active) return;
            SetRect(_p1Cam, LayoutNow(0));
            foreach (Rig r in _rigs) SetRect(r.Cam, LayoutNow(r.Seat));
            if (_overview != null) _overview.rect = LayoutNow(3);
        }

        static void SetRect(PlayerCameraController cam, Rect rect)
        {
            if (cam == null) return;
            Camera g = CameraOf(cam.GameCamera), u = CameraOf(cam.UICamera);
            if (g != null) g.rect = rect;
            if (u != null) u.rect = rect;
        }

        static int _layoutW, _layoutH;

        /// <summary>Each frame of a split-screen match: the layout follows a change of window size.</summary>
        public static void Tick()
        {
            if (!Active || (_p1Cam == null && _rigs.Count == 0)) return;
            if (Screen.width != _layoutW || Screen.height != _layoutH) { _layoutW = Screen.width; _layoutH = Screen.height; ApplyLayout(); }
        }

        /// <summary>A guest's skater, before the game sets it up: their own camera rig (not a bot's stand-in).</summary>
        public static bool BeforeSetup(Player player, BotInfo b)
        {
            Rig rig = RigFor(b);
            if (rig == null) return false;
            player.CameraController = rig.Cam;
            rig.Player = player;
            return true;
        }

        /// <summary>A guest's skater after setup: their controls, camera target, spawn point.</summary>
        public static bool AfterSetup(PlayerDefinition pd, Player player, BotInfo b)
        {
            Rig rig = RigFor(b);
            if (rig == null) return false;
            Seat seat = b.Guest < Seats.Count ? Seats[b.Guest] : null;
            rig.Player = player;
            rig.Definition = pd;
            rig.Controls = ControlsFor(seat ?? new Seat());
            rig.Controls.Enabled = false;
            player.Input.Controls = rig.Controls;
            rig.Cam.Controls = rig.Controls;
            rig.Cam.OnTargetSet(pd.gameObject);
            SpawnLocator locator = UnityEngine.Object.FindObjectOfType<SpawnLocator>();
            if (locator != null)
            {
                List<Transform> spawns = b.Team == 1 ? locator.Team1SpawnPoints : locator.Team2SpawnPoints;
                player.MovementController.PlayerSpawner = PlayerRespawner.Create(spawns, b.Slot);
            }
            player.MovementController.PlayerCameraController = rig.Cam;
            player.MovementController.InitialSpawn();
            Log.Info("Split-screen: Player " + (b.Guest + 1) + " (" + b.Name + ") skates with " + DeviceLabel(seat));
            return true;
        }

        /// <summary>Player 1's controls (made by the game) to Player 1's controller.</summary>
        public static void BindPlayerOne(PlayerControls controls)
        {
            if (!Active || controls == null || Seats.Count == 0) return;
            int n = Bind(controls, Seats[0], KeyboardFree);
            Log.Info("Split-screen: Player 1 plays with " + DeviceLabel(Seats[0]) + (KeyboardFree && !Seats[0].Keyboard ? " and the keyboard" : "") + " (" + n + " other binding(s) removed)");
        }

        /// <summary>InGameState starts (every skater set up): the cameras come on, like Player 1's.</summary>
        public static void OnInGameEnter()
        {
            if (!Active) return;
            try
            {
                foreach (Rig r in _rigs)
                {
                    try { r.Cam.Inject(PlayerTrackerContainer.Create()); } catch (Exception e) { Log.Exception("split camera trackers", e); }
                    r.Cam.GameCamera.TurnOn();
                }
                if (Seats.Count == 3) MakeOverview();
                ApplyLayout();
            }
            catch (Exception e) { Log.Exception("split-screen cameras on", e); }
        }

        /// <summary>The countdown: cameras behind each player, HUD cameras on.</summary>
        public static void OnCountdown()
        {
            if (!Active) return;
            foreach (Rig r in _rigs)
            {
                try { r.Cam.Reset(); r.Cam.UICamera.TurnOn(); }
                catch (Exception e) { Log.Exception("split-screen countdown", e); }
            }
        }

        /// <summary>PlayingState starts: each guest's HUD (readied for them) and skater come on.</summary>
        public static void OnPlayingStarted(object playingState)
        {
            if (!Active) return;
            object lzLogic = null, lzData = null;
            try { lzLogic = R.Get<object>(playingState, "_landingZoneLogic"); lzData = R.Get<object>(playingState, "_landingZoneData"); } catch { }
            foreach (Rig r in _rigs)
            {
                if (r.Player == null || r.Definition == null) continue;
                try
                {
                    r.Hud.TurnOn();
                    HudOwner = r.Definition.Owner;
                    try { r.Hud.Ready(lzLogic as Bossa.Decksplash.Game.Objectives.ILandingZoneLogic, lzData as Bossa.Decksplash.Game.Objectives.ILandingZoneData, (Bossa.Decksplash.Game.Logic.Team)TeamOf(r.Seat)); }
                    finally { HudOwner = null; }
                }
                catch (Exception e) { Log.Exception("split-screen HUD " + (r.Seat + 1), e); }
                try
                {
                    Player p = r.Player;
                    p.MovementController.SkateboardRigidbody.isKinematic = false;
                    p.Input.enabled = true;
                    p.MovementController.enabled = true;
                    p.GrindController.enabled = true;
                    p.ShockwaveController.enabled = true;
                    p.ScoreTracker.enabled = true;
                    p.VFX.enabled = true;
                    p.ScoreTracker.PaintingEnabled = true;
                    Rig rig = r;
                    r.OutOfBounds = () => OutOfBounds(rig);
                    p.MovementController.OnOutOfBounds = (Action)Delegate.Combine(p.MovementController.OnOutOfBounds, r.OutOfBounds);
                    r.Controls.Enabled = true;
                    r.Live = true;
                }
                catch (Exception e) { Log.Exception("split-screen player " + (r.Seat + 1), e); }
            }
            if (_rigs.Count > 0) Log.Info("Split-screen: players 2-" + (_rigs.Count + 1) + " are skating");
        }

        static void OutOfBounds(Rig r)
        {
            try
            {
                r.Hud.FadeOut(0.3f).Then(() =>
                {
                    try { r.Player.MovementController.OutOfBoundsTeleport(); } catch (Exception e) { Log.Exception("split-screen out of bounds", e); }
                    r.Hud.FadeIn(0.3f);
                });
            }
            catch (Exception e) { Log.Exception("split-screen out of bounds", e); try { r.Player.MovementController.OutOfBoundsTeleport(); } catch { } }
        }

        /// <summary>The pause menu (any player can open it): nobody skates while it shows.</summary>
        public static void OnPaused()
        {
            if (!Active) return;
            foreach (Rig r in _rigs) if (r.Controls != null) r.Controls.Enabled = false;
        }

        /// <summary>The pause menu closed: the game gave Player 1 new controls - tied to their controller again; the others go on.</summary>
        public static void OnResumed(object playingState)
        {
            if (!Active) return;
            try
            {
                Player me = R.Get<object>(playingState, "_myPlayer") as Player;
                if (me != null) BindPlayerOne(me.Input.Controls);
            }
            catch (Exception e) { Log.Exception("split-screen resume", e); }
            foreach (Rig r in _rigs) if (r.Controls != null && r.Live) r.Controls.Enabled = true;
        }

        /// <summary>The arena from above, in the spare quarter (3 players).</summary>
        static void MakeOverview()
        {
            if (_overview != null) return;
            Camera p1 = _p1Cam != null ? CameraOf(_p1Cam.GameCamera) : null;
            Vector3 center = Vector3.zero;
            float extent = 30f;
            SpawnLocator locator = UnityEngine.Object.FindObjectOfType<SpawnLocator>();
            if (locator != null)
            {
                List<Vector3> pts = locator.Team1SpawnPoints.Concat(locator.Team2SpawnPoints).Where(t => t != null).Select(t => t.position).ToList();
                if (pts.Count > 0)
                {
                    center = new Vector3(pts.Average(p => p.x), pts.Average(p => p.y), pts.Average(p => p.z));
                    extent = Mathf.Max(20f, pts.Max(p => Vector3.Distance(new Vector3(p.x, center.y, p.z), center)));
                }
            }
            GameObject go = new GameObject("DSR_SplitOverview");
            _overview = go.AddComponent<Camera>();
            _overview.fieldOfView = 55f;
            _overview.nearClipPlane = 0.5f;
            _overview.farClipPlane = 2000f;
            if (p1 != null) { _overview.cullingMask = p1.cullingMask; _overview.clearFlags = p1.clearFlags; _overview.backgroundColor = p1.backgroundColor; }
            go.transform.position = center + new Vector3(0f, extent * 1.5f + 10f, -extent * 0.9f);
            go.transform.LookAt(center);
            _overview.rect = LayoutNow(3);
        }

        /// <summary>The match is over (InGameState exit): guests stop, their cameras and HUDs go, Player 1's view is full screen again.</summary>
        public static void OnMatchEnded()
        {
            foreach (Rig r in _rigs)
            {
                r.Live = false;
                try { if (r.Controls != null) r.Controls.Enabled = false; } catch { }
                try { if (r.Player != null && r.OutOfBounds != null) r.Player.MovementController.OnOutOfBounds = (Action)Delegate.Remove(r.Player.MovementController.OnOutOfBounds, r.OutOfBounds); } catch { }
            }
            DestroyRigs();
        }

        static void DestroyRigs()
        {
            foreach (Rig r in _rigs)
            {
                try { if (r.Hud) r.Hud.Dispose(); } catch { }
                try { if (r.Cam) { r.Cam.GameCamera.Dispose(); r.Cam.UICamera.Dispose(); UnityEngine.Object.Destroy(r.Cam.gameObject); } } catch { }
                try { if (r.Controls != null) r.Controls.Destroy(); } catch { }
            }
            _rigs.Clear();
            try { if (_p1Cam) SetRect(_p1Cam, new Rect(0, 0, 1, 1)); } catch { }
            _p1Cam = null; _p1Hud = null;
            if (_backdrop) UnityEngine.Object.Destroy(_backdrop.gameObject);
            if (_overview) UnityEngine.Object.Destroy(_overview.gameObject);
            _backdrop = null; _overview = null;
            _layoutW = _layoutH = 0;
        }
    }
}
