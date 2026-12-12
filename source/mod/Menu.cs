// Decksplash Revived - main menu additions: Play (Quick Match / Play Online / Play Offline), the online lists,
// Match Settings, and the offline start state.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Framework.Core.FSM;
using Networking;
using Networking.Setup;
using MatchMakingStateMachine;
using UI.Screens;
using Bossa.Skateyboard.UI;
using DeckSplashRevival.Net;

namespace DeckSplashRevival
{
    public static class Menu
    {
        enum PanelKind { None, Play, Online, Join, Browse, Quick, Lobby, Settings, Maps, Offline, Quit, Split }

        static UI.Screens.MainMenuScreenData _data;
        static UIButton _play, _settingsBtn, _panelOrigin, _freeSkate, _help, _exitBtn;
        static List<UIButton> _panelButtons;
        static GameObject _panel;
        static PanelHeader _header;
        static PanelKind _kind, _mapsReturn = PanelKind.Settings, _quickReturn = PanelKind.Play;
        static int _mapsReturnRow = 5;
        static bool _quitConfirmed;
        static CanvasGroup _mainGroup;
        static Action _savedCancel;
        static float _ignoreClicksUntil;
        static float _cellHeight = 47f;
        // typing into a button (name, invite code)
        static bool _editing, _savedNav = true;
        static string _editBuffer = "", _editPrefix = "";
        static int _editMax;
        static float _editStarted;
        static Func<char, bool> _editAllow;
        static Action<string> _editCommit;
        static Action _editSubmit;
        static int _editRow;
        // map picker
        static List<string> _mapValues;
        // online lists
        static string _joinText = "", _joinProblem, _browseProblem;
        static List<MatchTarget> _browse = new List<MatchTarget>();
        static PublicSearch _browseQuery, _quickQuery;
        static int _browseShown = -1;
        static bool _quickNone, _lobbyAutoShown;
        static bool _browseSearching { get { return _browseQuery != null; } }
        static bool _quickSearching { get { return _quickQuery != null; } }
        static float _copiedUntil;

        static void ResetState()
        {
            if (_editing) EndEdit(false);
            try
            {
                // leaving the menu with a panel open: put the main buttons back
                if (_mainGroup != null) { _mainGroup.alpha = 1f; _mainGroup.interactable = true; _mainGroup.blocksRaycasts = true; }
                if (_panel != null) UnityEngine.Object.Destroy(_panel);
            }
            catch (Exception e) { Log.Exception("reset menu panel", e); }
            _data = null; _play = null; _settingsBtn = null; _panelOrigin = null; _freeSkate = null; _help = null; _exitBtn = null; _quitConfirmed = false; _panelButtons = null; _panel = null; _header = null; _kind = PanelKind.None;
            _mainGroup = null; _savedCancel = null;
            if (_browseQuery != null) _browseQuery.Stop();
            if (_quickQuery != null) _quickQuery.Stop();
            _browseQuery = _quickQuery = null;
        }

        public static void OnMainMenuExit() { ResetState(); }

        /// <summary>Main menu buttons: Play (Quick Match / Online / Offline / Free Skate), Match Settings, Customise Deck,
        /// Open Loot Boxes, Options, Exit. The game wires its actions by position in the list it gets back, so the list
        /// returned is in the game's own order; Free Skate's button is kept (hidden) and pressed from the Play list, and
        /// Help's is kept hidden (1.9.13: Help is a tab in Options).</summary>
        public static object SetMainButtons(object dataObj, string[] texts)
        {
            UI.Screens.MainMenuScreenData data = (UI.Screens.MainMenuScreenData)dataObj;
            ResetState();
            _data = data;
            try
            {
                Transform news = data.transform.Find("News Panel") ?? data.transform.Find(GitHubLink.CornerName + "/News Panel");
                if (news != null) GitHubLink.FromNewsPanel(news);   // the game's "Wishlist on Steam" panel becomes the GitHub link
            }
            catch (Exception e) { Log.Exception("GitHub link", e); }
            try
            {
                List<string> order;
                int[] gameIndex;
                if (!MainOrder(texts, out order, out gameIndex)) throw new Exception("unexpected main menu: " + string.Join(", ", texts));
                List<UIButton> created = data.SetButtonTexts(order.ToArray());
                UIButton[] result = new UIButton[texts.Length];
                for (int i = 0; i < order.Count; i++)
                {
                    if (gameIndex[i] >= 0) result[gameIndex[i]] = created[i];
                    else if (order[i] == "Match Settings") _settingsBtn = created[i];
                }
                _play = result[Array.IndexOf(texts, "Play Online")];
                _freeSkate = result[Array.IndexOf(texts, "Free Skate")];
                _freeSkate.gameObject.SetActive(false);          // reached from Play > Free Skate
                _help = result[Array.IndexOf(texts, "Help")];
                _help.gameObject.SetActive(false);               // 1.9.13: Options > Help (the game still gets its button, hidden)
                _exitBtn = result[Array.IndexOf(texts, "Exit")];
                _settingsBtn.GetComponent<Button>().onClick.AddListener(delegate { OpenPanel(PanelKind.Settings, _settingsBtn); });
                data.Buttons = created.Where(b => b != _freeSkate && b != _help).Select(b => b.GetComponent<Selectable>()).ToArray();
                return result.ToList();
            }
            catch (Exception e)
            {
                Log.Exception("main menu buttons", e);
                // the game's own order, with Match Settings after Play
                List<string> all = new List<string>(texts);
                int playIdx = all.IndexOf("Play Online");
                if (playIdx >= 0) all[playIdx] = PlayLabel();
                all.Insert(1, "Match Settings");
                List<UIButton> created = data.SetButtonTexts(all.ToArray());
                _settingsBtn = created[1];
                _play = created[0];
                _settingsBtn.GetComponent<Button>().onClick.AddListener(delegate { OpenPanel(PanelKind.Settings, _settingsBtn); });
                List<UIButton> originals = new List<UIButton>(created);
                originals.Remove(_settingsBtn);
                return originals;
            }
        }

        /// <summary>The order the main buttons are shown in, and for each shown button its position in the game's list
        /// (-1: added by this mod). Pure, so it can be tested.</summary>
        public static bool MainOrder(string[] texts, out List<string> order, out int[] gameIndex)
        {
            order = new List<string>();
            List<int> idx = new List<int>();
            string[] wanted = { "Play Online", "Match Settings", "Free Skate", "Customise Deck", "Open Loot Boxes", "Options", "Help", "Exit" };
            if (texts == null) { gameIndex = new int[0]; return false; }
            foreach (string w in wanted)
            {
                if (w == "Match Settings") { order.Add(w); idx.Add(-1); continue; }
                int at = Array.IndexOf(texts, w);
                if (at < 0) { gameIndex = new int[0]; return false; }
                order.Add(w == "Play Online" ? PlayLabel() : w);
                idx.Add(at);
            }
            // anything the game added that this list doesn't know goes before Exit
            for (int i = 0; i < texts.Length; i++)
                if (Array.IndexOf(wanted, texts[i]) < 0) { order.Insert(order.Count - 1, texts[i]); idx.Insert(idx.Count - 1, i); }
            gameIndex = idx.ToArray();
            return true;
        }

        static IMatchmaker Matchmaker()
        {
            object s = Session.CurrentMainMenu;
            return s == null ? null : R.Get<IMatchmaker>(s, "_matchmaker");
        }

        static IMenuInputController MenuInput()
        {
            object s = Session.CurrentMainMenu;
            return s == null ? null : R.Get<IMenuInputController>(s, "_menuInputController");
        }

        // ---------------- Play button ----------------
        public static string PlayLabel() { return "Play"; }

        /// <summary>The Play button's text while matchmaking (the game shows "Cancel MatchMaking").</summary>
        public static string BusyLabel()
        {
            if (Session.Active == PlayMode.Offline) return "Starting...";
            if (Lobby.HostWaiting && Session.Active == PlayMode.Online) return LobbyLabel(false);
            if (Session.Active == PlayMode.Online && PhotonNetwork.inRoom && !PhotonNetwork.offlineMode)
                return "Leave Lobby (" + PhotonNetwork.room.playerCount + "/" + PhotonNetwork.room.maxPlayers + ")";
            return "Cancel";
        }

        static string LobbyLabel(bool startNow)
        {
            int n = PhotonNetwork.room != null ? PhotonNetwork.room.playerCount : 1;
            int max = PhotonNetwork.room != null ? PhotonNetwork.room.maxPlayers : Config.MatchSize;
            string text = (startNow ? "Start Now (" : "Lobby (") + n + "/" + max + ")";
            if (Config.LobbyWaitSeconds > 0 && n >= 2) text += " " + Mathf.Max(0, Mathf.CeilToInt(Config.LobbyWaitSeconds - Lobby.Elapsed)) + "s";
            return text;
        }

        /// <summary>Replaces MainMenuState.OnPlayOnline: Play opens the Play list; while matchmaking it cancels (or, hosting a lobby, shows the lobby).</summary>
        public static void OnPlayPressed(object mainMenuState)
        {
            try
            {
                if (Time.unscaledTime < _ignoreClicksUntil || _panel != null) return;
                IMatchmaker mm = R.Get<IMatchmaker>(mainMenuState, "_matchmaker");
                UI.Screens.MainMenuScreenData data = R.Get<UI.Screens.MainMenuScreenData>(mainMenuState, "_mainMenuScreenData");
                if (mm == null) return;
                if (mm.FindingAMatch)
                {
                    if (Lobby.HostWaiting && Session.Active == PlayMode.Online) { OpenPanel(PanelKind.Lobby, _play); return; }
                    if (Session.Active == PlayMode.Offline) return;   // an offline match is starting
                    mm.StopMatchMaking();
                    if (data != null) data.DisablePlayOnlineFor(1.4f);
                    return;
                }
                OpenPanel(PanelKind.Play, _play);
                WorldLink.Prewarm();   // the world match list answers faster when the P2P node is already running
            }
            catch (Exception e) { Log.Exception("Play", e); }
        }

        static void StartMatch(PlayMode mode)
        {
            IMatchmaker mm = Matchmaker();
            if (mm == null || mm.FindingAMatch) return;
            Session.Requested = mode;
            mm.StartMatchMaking();
            Log.Info(mode == PlayMode.Offline ? "Play > Offline" : "Play > Online (" + NetLink.Intent + ")");
            try { if (_data != null) _data.DisablePlayOnlineFor(1.4f); } catch { }
        }

        static void StartHost(bool inviteOnly)
        {
            NetLink.Intent = inviteOnly ? OnlineIntent.HostInvite : OnlineIntent.HostPublic;
            _lobbyAutoShown = false;
            ClosePanel();
            StartMatch(PlayMode.Online);
        }

        static void StartJoin(string host, int port, string code)
        {
            NetLink.Intent = OnlineIntent.Join;
            NetLink.JoinHost = host; NetLink.JoinPort = port; NetLink.JoinCode = code; NetLink.JoinWorld = null;
            ClosePanel();
            StartMatch(PlayMode.Online);
        }

        static void StartJoin(MatchTarget t)
        {
            if (t.Lan != null) { StartJoin(t.Lan.Address, t.Lan.Port, null); return; }
            NetLink.Intent = OnlineIntent.Join;
            NetLink.JoinHost = null; NetLink.JoinPort = 0; NetLink.JoinCode = null; NetLink.JoinWorld = t.World;
            ClosePanel();
            StartMatch(PlayMode.Online);
        }

        // ---------------- what each list shows ----------------
        static string[] TextsFor(PanelKind kind)
        {
            switch (kind)
            {
                case PanelKind.Play: return new[] { "Quick Match", "Play Online", "Play Offline", "Free Skate", "Back" };
                case PanelKind.Online:
                    return new[]
                    {
                        "Join Public Match", "Host Public Match", "Host Invite-Only Match", "Join with Invite Code", WorldLink.Wanted ? "Browse Matches" : "Find Matches on Your Network",
                        "Network: " + NetworkLabel(Config.Network), "Maps: " + MapChoice.Label, "Back"
                    };
                case PanelKind.Offline: return new[] { "Join Offline Match", "Split-Screen (2-4 Players)", "Maps: " + MapChoice.Label, "Back" };
                case PanelKind.Split:
                    {
                        List<string> l = new List<string>();
                        for (int i = 0; i < SplitScreen.MaxPlayers; i++)
                            l.Add(_editing && _editRow == i ? _editPrefix + _editBuffer : SplitScreen.SeatLabel(i));
                        int n = SplitScreen.Seats.Count;
                        l.Add(n >= 2 ? "Start Match (" + n + " Players)" : "Start Match (join 2+ players)");
                        l.Add("Back");
                        return l.ToArray();
                    }
                case PanelKind.Quit: return new[] { "Yes, Quit", "No" };
                case PanelKind.Join: return new[] { "Code: " + (_editing ? _editBuffer : (_joinText.Length > 0 ? _joinText : "(type or paste)")), "Paste", "Join", "Back" };
                case PanelKind.Browse:
                    {
                        List<string> l = _browse.Take(8).Select(MatchLabel).ToList();
                        l.Add(_browseSearching ? "Searching..." : "Search Again");
                        l.Add("Back");
                        return l.ToArray();
                    }
                case PanelKind.Quick: return _quickSearching ? new[] { "Cancel" } : new[] { "Host a Public Match", "Search Again", "Back" };
                case PanelKind.Lobby: return new[] { LobbyLabel(true), "Copy Invite Code", "Cancel Matchmaking", "Back" };
                case PanelKind.Settings:
                    {
                        int n = Config.MatchSize;
                        return new[]
                        {
                            "Name: " + (_editing ? _editBuffer : Identity.Name),
                            "Profile Picture: " + (Avatars.Current != null ? "Change" : "Choose"),
                            "Players: " + n + " (" + (n / 2) + "v" + (n / 2) + ")",
                            "Online Bots: " + (Config.FillWithBots ? "Fill Empty Slots" : "Off"),
                            "Bot Skill: " + Config.SkillName,
                            "Maps: " + MapChoice.Label,
                            "Back"
                        };
                    }
            }
            return new string[0];
        }

        public static string MatchLabel(MatchTarget m)
        {
            string name = m.Name;
            if (name.Length > 18) name = name.Substring(0, 16) + "..";   // (plain dots: the menu font has no ellipsis)
            string state = !m.Open ? " - playing" : m.Full ? " - full" : "";
            return name + " - " + (Util.Blank(m.Map) ? "?" : m.Map) + " (" + m.Players + "/" + m.Max + ")" + state + (m.World != null ? " [" + m.Where + "]" : "");
        }

        static void HeaderFor(PanelKind kind, out string title, out string body)
        {
            title = body = null;
            switch (kind)
            {
                case PanelKind.Online:
                    title = "PLAY ONLINE";
                    body = NetworkHelp(Config.Network);
                    break;
                case PanelKind.Offline:
                    title = "PLAY OFFLINE";
                    body = "A match against bots on this PC: " + Config.MatchSize + " players, " + Config.SkillName + " bots (Match Settings to change). Split-Screen: 2 to 4 players on this screen.";
                    break;
                case PanelKind.Split:
                    title = "SPLIT-SCREEN";
                    body = _editing ? "Type the name, then press Enter (Esc cancels)."
                        : "Each player: press A / Cross on your controller (Enter on the keyboard) to join. Left / Right on your controller "
                          + "(arrow keys): switch team. Y / Triangle (Backspace): leave. Select a player and press A / Enter to change their name. "
                          + "Bots fill the other places (" + SplitScreen.MatchSize(Config.MatchSize) + " players in all).";
                    break;
                case PanelKind.Quit:
                    title = "QUIT GAME";
                    body = "Are you sure you want to quit Decksplash?";
                    break;
                case PanelKind.Join:
                    title = "JOIN A MATCH";
                    body = _joinProblem ?? (_editing ? "Type the code, then press Enter. Ctrl+V pastes." : "Enter the host's invite code (or, for a public match, an address like 192.168.1.20).");
                    break;
                case PanelKind.Browse:
                    {
                        bool world = _browseQuery != null ? _browseQuery.UsesWorld : WorldLink.Wanted;
                        title = world ? "PUBLIC MATCHES" : "MATCHES ON YOUR NETWORK";
                        string searching = world ? "Searching your network and the world list... (" + (_browseQuery != null ? _browseQuery.Seconds : 0) + " s)" : "Searching...";
                        body = _browseProblem ?? (_browseSearching ? (_browse.Count > 0 ? "Pick a match to join. " : "") + searching : _browse.Count == 0
                            ? (world ? "None found. Public matches on your network and in the world list show up here." : "None found. Public matches hosted on your network (or by hosts you've joined before) show up here.")
                            : "Pick a match to join.");
                        if (WorldLink.Wanted && !World.Running && WorldLink.Problem != null) body += "\n(World list unavailable: " + WorldLink.Problem + ")";
                    }
                    break;
                case PanelKind.Quick:
                    title = _quickReturn == PanelKind.Online ? "JOIN PUBLIC MATCH" : "QUICK MATCH";
                    body = _quickSearching
                        ? (_quickQuery.UsesWorld && _quickQuery.LanDone ? "Looking for a public match in the world list... (" + _quickQuery.Seconds + " s)" : "Looking for a public match on any map...")
                        : "No public matches found. Host one and others can find it with Join Public Match.";
                    break;
                case PanelKind.Lobby:
                    {
                        title = NetLink.HostInviteOnly ? "INVITE-ONLY MATCH" : "PUBLIC MATCH";
                        string code = NetLink.BestCode;
                        List<string> lines = new List<string>();
                        if (code != null) lines.Add("Invite code: <b>" + code + "</b>" + (Time.unscaledTime < _copiedUntil ? "  (copied)" : NetLink.CodeIsWorld ? "  (works from anywhere)" : ""));
                        if (NetLink.InternetCode != null && NetLink.LanCode != null && NetLink.InternetCode != NetLink.LanCode) lines.Add("On your own network: " + NetLink.LanCode);
                        if (NetLink.RouterBusy) lines.Add("Asking your router to open the port...");
                        else if (!Util.Blank(NetLink.HostNote)) lines.Add(NetLink.HostNote);
                        if (!NetLink.HostInviteOnly) lines.Add(World.Running && WorldLink.Wanted ? "On the world list: players anywhere find it with Join Public Match." : "Players on your network can also find it with Quick Match.");
                        body = string.Join("\n", lines.ToArray());
                        break;
                    }
            }
        }

        static Action<int> ClickFor(PanelKind kind)
        {
            switch (kind)
            {
                case PanelKind.Play: return OnPlayChoice;
                case PanelKind.Online: return OnOnlineChoice;
                case PanelKind.Join: return OnJoinChoice;
                case PanelKind.Browse: return OnBrowseChoice;
                case PanelKind.Quick: return OnQuickChoice;
                case PanelKind.Lobby: return OnLobbyChoice;
                case PanelKind.Settings: return OnSettingClicked;
                case PanelKind.Offline: return OnOfflineChoice;
                case PanelKind.Split: return OnSplitChoice;
                case PanelKind.Quit: return OnQuitChoice;
            }
            return i => ClosePanel();
        }

        // ---------------- clicks ----------------
        static bool Busy() { return Time.unscaledTime < _ignoreClicksUntil || _editing; }

        static void Go(PanelKind kind, int select)
        {
            _ignoreClicksUntil = Time.unscaledTime + 0.2f;
            Runtime.Defer(delegate { if (_panel != null) ShowPanel(kind, select); });   // rebuild next frame, not inside a button's click
        }

        static void OnPlayChoice(int idx)
        {
            if (Busy()) return;
            try
            {
                switch (idx)
                {
                    case 0: StartQuick(PanelKind.Play); break;
                    case 1: Go(PanelKind.Online, 0); break;
                    case 2: Go(PanelKind.Offline, 0); break;
                    case 3:
                        {
                            UIButton fs = _freeSkate;
                            ClosePanel();
                            if (fs != null) fs.GetComponent<Button>().onClick.Invoke();
                            break;
                        }
                    default: ClosePanel(); break;
                }
            }
            catch (Exception e) { Log.Exception("Play choice", e); }
        }

        static void OnOnlineChoice(int idx)
        {
            if (Busy()) return;
            try
            {
                switch (idx)
                {
                    case 0: StartQuick(PanelKind.Online); break;
                    case 1: StartHost(false); break;
                    case 2: StartHost(true); break;
                    case 3: _joinText = Config.LastJoin ?? ""; _joinProblem = null; Go(PanelKind.Join, _joinText.Length > 0 ? 2 : 0); break;
                    case 4: StartBrowse(); Go(PanelKind.Browse, 0); break;
                    case 5: Config.Network = NextNetwork(Config.Network); Config.Save(); RefreshTexts(); break;
                    case 6: _mapsReturn = PanelKind.Online; _mapsReturnRow = 6; Go(PanelKind.Maps, 0); break;
                    default: Go(PanelKind.Play, 1); break;
                }
            }
            catch (Exception e) { Log.Exception("Play Online", e); }
        }

        static void OnJoinChoice(int idx)
        {
            if (Busy()) return;
            try
            {
                switch (idx)
                {
                    case 0:
                        BeginEdit("Code: ", _joinText, 48, ch => ch < 128 && !char.IsControl(ch), s => { _joinText = s.Trim(); }, TryJoin);
                        _joinProblem = null;
                        break;
                    case 1:
                        {
                            string clip = Clipboard();
                            if (Util.Blank(clip)) _joinProblem = "The clipboard is empty. Copy the invite code first.";
                            else { _joinText = clip; _joinProblem = null; }
                            RefreshTexts();
                            break;
                        }
                    case 2: TryJoin(); break;
                    default: Go(PanelKind.Online, 3); break;
                }
            }
            catch (Exception e) { Log.Exception("Join", e); }
        }

        static string Clipboard()
        {
            string c = "";
            try { c = GUIUtility.systemCopyBuffer ?? ""; } catch { }
            c = c.Trim();
            int nl = c.IndexOfAny(new[] { '\r', '\n' });
            if (nl >= 0) c = c.Substring(0, nl).Trim();
            if (c.Length > 64) c = c.Substring(0, 64);
            return c;
        }

        static void TryJoin()
        {
            string text = (_joinText ?? "").Trim();
            System.Net.IPAddress ip;
            int port;
            string secret, problem, host;
            if (text.Length == 0) { _joinProblem = "Type or paste the invite code first."; RefreshTexts(); return; }
            if (InviteCode.TryRead(text, out ip, out port, out secret, out problem))
            {
                Config.LastJoin = text; Config.Save();
                StartJoin(ip.ToString(), port, secret);
                return;
            }
            if (InviteCode.TryReadAddress(text, Config.HostPort, out host, out port) && (text.IndexOf('.') > 0 || text.IndexOf(':') > 0))
            {
                Config.LastJoin = text; Config.Save();
                StartJoin(host, port, null);
                return;
            }
            _joinProblem = problem ?? "That isn't an invite code or an address.";
            RefreshTexts();
        }

        static void StartBrowse()
        {
            _browseProblem = null;
            if (_browseQuery != null) _browseQuery.Stop();
            _browse = new List<MatchTarget>();
            _browseShown = -1;
            _browseQuery = PublicSearch.Start(WorldLink.Wanted);
        }

        static void OnBrowseChoice(int idx)
        {
            if (Busy()) return;
            try
            {
                int shown = Mathf.Min(8, _browse.Count);
                if (idx < shown)
                {
                    MatchTarget m = _browse[idx];
                    if (!m.Open) { _browseProblem = "That match has already started."; RefreshTexts(); return; }
                    if (m.Full) { _browseProblem = "That match is full."; RefreshTexts(); return; }
                    if (_browseQuery != null) { _browseQuery.Stop(); _browseQuery = null; }
                    StartJoin(m);
                }
                else if (idx == shown) { if (!_browseSearching) { StartBrowse(); RefreshTexts(); } }
                else Go(PanelKind.Online, 4);
            }
            catch (Exception e) { Log.Exception("Find matches", e); }
        }

        static void OnQuickChoice(int idx)
        {
            if (Busy()) return;
            try
            {
                if (_quickSearching) { CancelQuick(); Go(_quickReturn, 0); return; }
                switch (idx)
                {
                    case 0: StartHost(false); break;
                    case 1: StartQuick(_quickReturn); break;
                    default: Go(_quickReturn, 0); break;
                }
            }
            catch (Exception e) { Log.Exception("Quick Match", e); }
        }

        static void OnLobbyChoice(int idx)
        {
            if (Busy()) return;
            try
            {
                if (idx == 1)
                {
                    string code = NetLink.BestCode;
                    if (code != null) { GUIUtility.systemCopyBuffer = code; _copiedUntil = Time.unscaledTime + 3f; Log.Info("Invite code copied: " + code); }
                    return;
                }
                ClosePanel();
                if (idx == 0 && Lobby.HostWaiting) { Lobby.StartRequested = true; Log.Info("Host pressed Start Now"); }
                else if (idx == 2)
                {
                    IMatchmaker mm = Matchmaker();
                    if (mm != null && mm.FindingAMatch) { mm.StopMatchMaking(); if (_data != null) _data.DisablePlayOnlineFor(1.4f); }
                }
            }
            catch (Exception e) { Log.Exception("Lobby choice", e); }
        }

        static void OnOfflineChoice(int idx)
        {
            if (Busy()) return;
            try
            {
                switch (idx)
                {
                    case 0: ClosePanel(); StartMatch(PlayMode.Offline); break;
                    case 1: SplitScreen.ClearSeats(); Go(PanelKind.Split, 0); break;
                    case 2: _mapsReturn = PanelKind.Offline; _mapsReturnRow = 2; Go(PanelKind.Maps, 0); break;
                    default: Go(PanelKind.Play, 2); break;
                }
            }
            catch (Exception e) { Log.Exception("Play Offline", e); }
        }

        // ---------------- split-screen join screen (1.9.17) ----------------
        static void OnSplitChoice(int idx)
        {
            if (Busy()) return;
            try
            {
                if (SplitScreen.JustJoined) return;   // the button press that just joined someone
                if (idx < SplitScreen.MaxPlayers)
                {
                    bool mouse = Input.GetMouseButton(0) || Input.GetMouseButtonUp(0) || Input.GetMouseButtonDown(0);
                    InControl.InputDevice pad = mouse ? null : SplitScreen.PressingPad();
                    if (mouse && SplitScreen.SeatOf(null) == null) { SplitScreen.Join(null); RefreshTexts(); return; }   // the mouse goes with the keyboard
                    if (pad != null && SplitScreen.SeatOf(pad) == null) return;            // a new controller: its press joins it
                    if (pad == null && !mouse && SplitScreen.SeatOf(null) == null) return;  // Enter on the keyboard joins it
                    if (idx >= SplitScreen.Seats.Count) return;
                    int seat = idx;
                    BeginEdit("P" + (seat + 1) + " Name: ", SplitScreen.NameOf(seat), 16, ch => ch < 128 && ch != '|' && ch != ';' && ch != '=',
                        name => { if (!Util.Blank(name)) SplitScreen.SetName(seat, name); }, null, seat);
                    return;
                }
                if (idx == SplitScreen.MaxPlayers)
                {
                    if (!SplitScreen.Begin()) return;
                    ClosePanel();
                    StartMatch(PlayMode.Offline);
                    return;
                }
                SplitScreen.ClearSeats();
                Go(PanelKind.Offline, 1);
            }
            catch (Exception e) { Log.Exception("Split-Screen", e); }
        }

        static void TickSplit()
        {
            SplitScreen.LobbyTick(_editing || Time.unscaledTime < _ignoreClicksUntil);   // (the Enter that ends typing doesn't join the keyboard)
            if (SplitScreen.Changed && !_editing) { SplitScreen.Changed = false; RefreshTexts(); }
        }

        // ---------------- quit: asks first ----------------
        /// <summary>MainMenuScreenData.Exit: true = skip the game's exit (the question is shown instead).</summary>
        public static bool ConfirmExit(object data)
        {
            if (_quitConfirmed) { _quitConfirmed = false; return false; }
            try
            {
                if (_data == null || data != (object)_data) return false;
                OpenPanel(PanelKind.Quit, _exitBtn);
                return _panel != null && _kind == PanelKind.Quit;      // couldn't ask: quit as before
            }
            catch (Exception e) { Log.Exception("quit question", e); return false; }
        }

        static void OnQuitChoice(int idx)
        {
            if (Busy()) return;
            try
            {
                if (idx != 0) { ClosePanel(); return; }
                object data = _data;
                ClosePanel();
                Log.Info("Quit confirmed");
                _quitConfirmed = true;
                R.Call(data, "Exit");
            }
            catch (Exception e) { Log.Exception("quit", e); _quitConfirmed = false; }
        }

        // ---------------- Quick Match / Join Public Match ----------------
        static void StartQuick(PanelKind back)
        {
            _quickReturn = back;
            _quickNone = false;
            if (_quickQuery != null) _quickQuery.Stop();
            _quickQuery = PublicSearch.Start(WorldLink.Wanted);
            Go(PanelKind.Quick, 0);
        }

        static void CancelQuick() { if (_quickQuery != null) _quickQuery.Stop(); _quickQuery = null; }

        public static string NetworkLabel(string mode)
        {
            switch (Config.NormalNetwork(mode))
            {
                case "LAN": return "Your Network (LAN)";
                case "P2P": return "P2P (no port forwarding)";
                default: return "Internet (you host)";
            }
        }

        static string NetworkHelp(string mode)
        {
            switch (Config.NormalNetwork(mode))
            {
                case "LAN": return "Hosting is for players on your network (same router / Wi-Fi). Their games connect to yours.";
                case "P2P": return "Players connect straight to each other: no router ports needed. Public matches can be found from anywhere.";
                default: return "You host: your game is the server and players anywhere connect to you. Public matches can be found from anywhere.";
            }
        }

        public static string NextNetwork(string mode)
        {
            switch (Config.NormalNetwork(mode))
            {
                case "Internet": return "P2P";
                case "P2P": return "LAN";
                default: return "Internet";
            }
        }

        static void OnSettingClicked(int idx)
        {
            if (Busy()) return;
            try
            {
                switch (idx)
                {
                    case 0: BeginEdit("Name: ", Identity.Name, 24, ch => ch != '|' && ch != ';', s => { if (s.Trim().Length > 0) Identity.SetName(s); }, null); return;
                    case 1: Avatars.Pick(); _ignoreClicksUntil = Time.unscaledTime + 0.5f; break;
                    case 2: Config.MatchSize = Config.MatchSize >= 12 ? 2 : Config.MatchSize + 2; break;
                    case 3: Config.FillWithBots = !Config.FillWithBots; break;
                    case 4: Config.BotSkill = (Config.BotSkill + 1) % 3; break;
                    case 5: _mapsReturn = PanelKind.Settings; _mapsReturnRow = 5; Go(PanelKind.Maps, 0); return;
                    default: ClosePanel(); return;
                }
                Config.Save();
                RefreshTexts();
            }
            catch (Exception e) { Log.Exception("Match Settings", e); }
        }

        // ---------------- every frame ----------------
        public static void Tick()
        {
            if (_editing) { try { TickEdit(); } catch (Exception e) { Log.Exception("text edit", e); EndEdit(false); } }
            GitHubLink.SetEnabled(_panel == null && !_editing);   // not reachable from the Play / Match Settings lists
            try { TickOnline(); } catch (Exception e) { Log.Exception("online lists", e); }
            if (_panel == null) return;
            if (_kind == PanelKind.Split) { try { TickSplit(); } catch (Exception e) { Log.Exception("split-screen join", e); } }
            try
            {
                if (_kind == PanelKind.Lobby && !Lobby.HostWaiting) { ClosePanel(); return; }
                if (_kind == PanelKind.Lobby) RefreshTexts();
                if (_header != null)
                {
                    string title, body;
                    HeaderFor(_kind, out title, out body);
                    _header.Set(title, body);
                    if (_panelButtons != null && _panelButtons.Count > 0 && _panelButtons[0]) _header.Place(_panelButtons[0]);
                }
            }
            catch (Exception e) { Log.Exception("menu panel", e); }
        }

        static void TickOnline()
        {
            if (_quickQuery != null)
            {
                MatchTarget best = _quickQuery.Best;
                if (best != null || _quickQuery.Done)
                {
                    PublicSearch q = _quickQuery;
                    _quickQuery = null;
                    q.Stop();
                    Log.Info("Quick Match: " + q.Results.Count + " match(es) found" + (best != null ? ", joining " + best.Name + " (" + best.Where + ")" : ""));
                    if (_panel != null && _kind == PanelKind.Quick)
                    {
                        if (best != null) StartJoin(best);
                        else { _quickNone = true; ShowPanel(PanelKind.Quick, 0); }
                    }
                }
            }
            if (_browseQuery != null)
            {
                List<MatchTarget> r = _browseQuery.Results;
                bool done = _browseQuery.Done;
                if (done) { _browseQuery.Stop(); _browseQuery = null; }
                // rebuild the list when it changes (matches keep coming in from the world list)
                if (done || r.Count != _browseShown)
                {
                    _browse = r;
                    _browseShown = r.Count;
                    if (_panel != null && _kind == PanelKind.Browse && !_editing) ShowPanel(PanelKind.Browse, CurrentRow());
                }
            }
            // a new online lobby: show the invite code straight away
            if (!Lobby.HostWaiting || Session.Active != PlayMode.Online) _lobbyAutoShown = false;
            else if (!_lobbyAutoShown && _panel == null && _data != null && !_editing && NetLink.Hosting && PhotonNetwork.inRoom)
            {
                _lobbyAutoShown = true;
                OpenPanel(PanelKind.Lobby, _play);
            }
        }

        // ---------------- panels: drawn over the faded-out main buttons ----------------
        static void OpenPanel(PanelKind kind, UIButton origin)
        {
            try
            {
                if (_data == null || _panel != null || Time.unscaledTime < _ignoreClicksUntil) return;
                RectTransform parent = R.Get<RectTransform>(_data, "_buttonParent");
                GameObject panel = UnityEngine.Object.Instantiate(parent.gameObject, parent.parent, false);
                panel.name = "DSR_MenuPanel";
                for (int i = panel.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(panel.transform.GetChild(i).gameObject);
                CanvasGroup cloned = panel.GetComponent<CanvasGroup>();
                if (cloned != null) { cloned.alpha = 1f; cloned.interactable = true; cloned.blocksRaycasts = true; }
                panel.transform.SetSiblingIndex(parent.GetSiblingIndex() + 1);
                _panel = panel;
                _panelOrigin = origin;
                _header = PanelHeader.Create(panel.transform);
                GridLayoutGroup grid = panel.GetComponent<GridLayoutGroup>();
                if (grid != null && grid.cellSize.y > 1f) _cellHeight = grid.cellSize.y;

                _mainGroup = parent.GetComponent<CanvasGroup>();
                if (_mainGroup == null) _mainGroup = parent.gameObject.AddComponent<CanvasGroup>();
                _mainGroup.alpha = 0f;
                _mainGroup.interactable = false;
                _mainGroup.blocksRaycasts = false;

                IMenuInputController mi = MenuInput();
                if (mi != null) { _savedCancel = mi.OnCancel; mi.OnCancel = OnPanelCancel; }
                ShowPanel(kind, kind == PanelKind.Quit ? 1 : 0);   // the quit question starts on No
            }
            catch (Exception e)
            {
                Log.Exception("OpenPanel " + kind, e);
                ClosePanel();
            }
        }

        static void ShowPanel(PanelKind kind, int select)
        {
            if (_panel == null) return;
            if (_editing) EndEdit(false);
            _kind = kind;
            if (kind == PanelKind.Maps) { ShowMapPicker(); return; }
            Populate(TextsFor(kind), ClickFor(kind), select, _cellHeight);
        }

        /// <summary>Fills the open panel with buttons.</summary>
        static void Populate(string[] texts, Action<int> onClick, int select, float cellHeight)
        {
            if (_panel == null) return;
            for (int i = _panel.transform.childCount - 1; i >= 0; i--)
            {
                Transform c = _panel.transform.GetChild(i);
                if (c.name != "DSR_PanelHeader") UnityEngine.Object.DestroyImmediate(c.gameObject);
            }
            GridLayoutGroup grid = _panel.GetComponent<GridLayoutGroup>();
            if (grid != null) grid.cellSize = new Vector2(grid.cellSize.x, cellHeight);
            RectTransform parent = R.Get<RectTransform>(_data, "_buttonParent");
            Selectable[] saved = _data.Buttons;
            R.Set(_data, "_buttonParent", _panel.GetComponent<RectTransform>());
            try { _panelButtons = _data.SetButtonTexts(texts); }
            finally { R.Set(_data, "_buttonParent", parent); _data.Buttons = saved; }
            for (int i = 0; i < _panelButtons.Count; i++)
            {
                int idx = i;
                _panelButtons[i].GetComponent<Button>().onClick.AddListener(delegate { onClick(idx); });
            }
            IMenuInputController mi = MenuInput();
            if (mi != null && _panelButtons.Count > 0)
                mi.CurrentSelectable = _panelButtons[Mathf.Clamp(select, 0, _panelButtons.Count - 1)].GetComponent<Selectable>();
            if (_header != null) { string t, b; HeaderFor(_kind, out t, out b); _header.Set(t, b); }
        }

        /// <summary>The row the player has selected in the open panel (0 if none).</summary>
        static int CurrentRow()
        {
            try
            {
                IMenuInputController mi = MenuInput();
                Selectable cur = mi != null ? mi.CurrentSelectable : null;
                if (cur == null || _panelButtons == null) return 0;
                for (int i = 0; i < _panelButtons.Count; i++) if (_panelButtons[i] && _panelButtons[i].GetComponent<Selectable>() == cur) return i;
            }
            catch { }
            return 0;
        }

        /// <summary>New texts on the same buttons (or a rebuild if the number of buttons changed).</summary>
        static void RefreshTexts()
        {
            if (_panel == null || _panelButtons == null || _kind == PanelKind.Maps) return;
            string[] texts = TextsFor(_kind);
            if (texts.Length != _panelButtons.Count) { ShowPanel(_kind, 0); return; }
            for (int i = 0; i < texts.Length; i++)
                if (_panelButtons[i]) _panelButtons[i].SetText(texts[i]);
        }

        static void OnPanelCancel()
        {
            if (_editing) return;
            switch (_kind)
            {
                case PanelKind.Maps: Go(_mapsReturn, _mapsReturnRow); break;
                case PanelKind.Online: Go(PanelKind.Play, 1); break;
                case PanelKind.Offline: Go(PanelKind.Play, 2); break;
                case PanelKind.Split: SplitScreen.ClearSeats(); Go(PanelKind.Offline, 1); break;
                case PanelKind.Quick: CancelQuick(); Go(_quickReturn, 0); break;
                case PanelKind.Join: Go(PanelKind.Online, 3); break;
                case PanelKind.Browse: Go(PanelKind.Online, 4); break;
                default: ClosePanel(); break;
            }
        }

        static void ClosePanel()
        {
            try
            {
                if (_panel == null) return;
                if (_editing) EndEdit(false);
                UnityEngine.Object.Destroy(_panel);
                _panel = null;
                _panelButtons = null;
                _header = null;
                _kind = PanelKind.None;
                if (_mainGroup != null)
                {
                    // switching the flags back (rather than removing the group) makes every main button re-check
                    // that it may be used again, so none stay greyed out
                    _mainGroup.alpha = 1f; _mainGroup.interactable = true; _mainGroup.blocksRaycasts = true;
                    _mainGroup = null;
                }
                _ignoreClicksUntil = Time.unscaledTime + 0.25f;
                IMenuInputController mi = MenuInput();
                if (mi != null)
                {
                    mi.OnCancel = _savedCancel;
                    if (_panelOrigin) mi.CurrentSelectable = _panelOrigin.GetComponent<Selectable>();
                }
                _savedCancel = null;
            }
            catch (Exception e) { Log.Exception("ClosePanel", e); }
        }

        // ---------------- map picker ----------------
        static void ShowMapPicker()
        {
            if (_panel == null) return;
            _kind = PanelKind.Maps;
            List<string> labels = new List<string>();
            _mapValues = new List<string>();
            Action<string, string> add = (label, value) => { labels.Add(label); _mapValues.Add(value); };
            add("All Maps", "");
            add("New Maps Only", MapChoice.Join(MapChoice.New));
            add("Classic Maps Only", MapChoice.Join(MapChoice.Classic));
            foreach (string n in MapChoice.New) add(n, n);
            foreach (string n in MapChoice.Classic) add(n, n);
            string cur = MapChoice.Normal(Config.Maps);
            int current = _mapValues.FindIndex(v => string.Equals(v, cur, StringComparison.OrdinalIgnoreCase));
            if (current >= 0) labels[current] = "> " + labels[current];
            labels.Add("Back");
            // a long list: slightly shorter rows so it fits on every screen shape
            Populate(labels.ToArray(), OnMapPicked, current >= 0 ? current : 0, Mathf.Min(_cellHeight, 40f));
            if (_header != null) _header.Set(null, null);
        }

        static void OnMapPicked(int idx)
        {
            try
            {
                if (Busy()) return;
                if (_mapValues != null && idx >= 0 && idx < _mapValues.Count)
                {
                    Config.Maps = _mapValues[idx];
                    Config.Save();
                    Log.Info("Maps: " + MapChoice.Label);
                }
                Go(_mapsReturn, _mapsReturnRow);
            }
            catch (Exception e) { Log.Exception("Map picker", e); }
        }

        // ---------------- typing into the first button (name, invite code) ----------------
        static void BeginEdit(string prefix, string initial, int max, Func<char, bool> allow, Action<string> commit, Action submit, int row = 0)
        {
            _editing = true;
            _editRow = row;
            _editStarted = Time.unscaledTime;
            _editPrefix = prefix;
            _editBuffer = initial ?? "";
            _editMax = max;
            _editAllow = allow;
            _editCommit = commit;
            _editSubmit = submit;
            IMenuInputController mi = MenuInput();
            if (mi != null) mi.DisableInput();
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null) { _savedNav = es.sendNavigationEvents; es.sendNavigationEvents = false; }
            ShowEditText();
        }

        static void EndEdit(bool commit)
        {
            if (!_editing) return;
            _editing = false;
            _ignoreClicksUntil = Time.unscaledTime + 0.4f;
            if (commit && _editCommit != null) { try { _editCommit(_editBuffer); } catch (Exception e) { Log.Exception("text edit", e); } }
            IMenuInputController mi = MenuInput();
            if (mi != null) mi.EnableInput();
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null) es.sendNavigationEvents = _savedNav;
            RefreshTexts();
        }

        static void AddText(string s)
        {
            foreach (char ch in s)
                if (!char.IsControl(ch) && (_editAllow == null || _editAllow(ch)) && _editBuffer.Length < _editMax) _editBuffer += ch;
        }

        static void TickEdit()
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (ctrl && Input.GetKeyDown(KeyCode.V)) AddText(Clipboard());
            foreach (char ch in Input.inputString)
            {
                if (ch == '\b') { if (_editBuffer.Length > 0) _editBuffer = _editBuffer.Substring(0, _editBuffer.Length - 1); }
                else if (ch == '\n' || ch == '\r')
                {
                    Action submit = _editSubmit;
                    EndEdit(true);
                    if (submit != null) submit();
                    return;
                }
                else if (!ctrl) AddText(ch.ToString());
            }
            if (Input.GetKeyDown(KeyCode.Escape)) { EndEdit(false); return; }
            if (Time.unscaledTime - _editStarted > 0.3f)
            {
                InControl.InputDevice dev = InControl.InputManager.ActiveDevice;
                if (dev != null && dev.Action2.WasPressed) { EndEdit(false); return; }
                if (dev != null && dev.Action1.WasPressed) { EndEdit(true); return; }
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) { EndEdit(true); return; }
            }
            ShowEditText();
        }

        static void ShowEditText()
        {
            if (_panelButtons == null || _editRow < 0 || _editRow >= _panelButtons.Count || !_panelButtons[_editRow]) return;
            bool caret = ((int)(Time.unscaledTime * 2f)) % 2 == 0;
            _panelButtons[_editRow].SetText(_editPrefix + _editBuffer + (caret ? "_" : " "));
        }
    }

    /// <summary>Switches PUN to offline mode, then lets the normal "create a private room" flow run (bots fill the room).</summary>
    public class GoOfflineState : IState, Framework.Core.FSM.IUpdateable
    {
        readonly IMatchmaker _mm;
        readonly IPartyHandler _ph;
        IState _next;
        float _t;

        public GoOfflineState(IMatchmaker mm, IPartyHandler ph) { _mm = mm; _ph = ph; }

        public void OnEnterState()
        {
            _mm.OnMatchMakingStopped = (Action)Delegate.Combine(_mm.OnMatchMakingStopped, new Action(Stopped));
            NetLink.StopHosting("offline match");
            NetLink.Disconnect("offline match");
            if (!PhotonNetwork.offlineMode && PhotonNetwork.connected) { Log.Info("Disconnecting for an offline match"); PhotonNetwork.Disconnect(); }
        }

        public void OnExitState() { _mm.OnMatchMakingStopped = (Action)Delegate.Remove(_mm.OnMatchMakingStopped, new Action(Stopped)); }
        public bool CanTransition() { return _next != null; }
        public IState GetNextState() { return _next; }

        public void Update(float dt)
        {
            if (_next != null) return;
            _t += dt;
            bool ready = PhotonNetwork.offlineMode || !PhotonNetwork.connected;
            if (!ready && _t < 6f) return;
            try
            {
                if (!PhotonNetwork.offlineMode) PhotonNetwork.offlineMode = true;
                if (PhotonNetwork.inRoom) PhotonNetwork.LeaveRoom();
                Identity.ApplyToPhotonPlayer();
                Identity.ApplyLoadout();
                _ph.StartMatchMaking();
                Log.Info("Starting offline match vs bots (" + Config.MatchSize + " players, " + Config.SkillName + " bots)");
                _next = (IState)R.New("MatchMakingStateMachine.PartyHostCreateRoomState", _mm, _ph, false);
            }
            catch (Exception e)
            {
                Log.Exception("GoOffline", e);
                _next = new WaitForStartState(_mm, _ph);
                try { _mm.StopMatchMaking(); } catch { }
                Session.ShowError("Offline Mode", "Could not start an offline match: " + e.Message);
            }
        }

        void Stopped() { if (_next == null) _next = new WaitForStartState(_mm, _ph); }
    }

    /// <summary>Match Settings "Maps" row: all maps, the new ones, the classic ones, or one map.</summary>
    public static class MapChoice
    {
        public static List<string> Classic { get { return new List<string>(CustomMaps.OriginalMaps); } }
        public static List<string> New { get { return CustomMaps.Names; } }

        static List<string> Choices()
        {
            List<string> c = new List<string> { "", Join(New), Join(Classic) };
            c.AddRange(New);
            c.AddRange(Classic);
            return c;
        }

        public static string Join(List<string> l) { return string.Join(",", l.ToArray()); }

        public static string Normal(string s)
        {
            return string.Join(",", (s ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
        }

        public static string Label
        {
            get
            {
                string cur = Normal(Config.Maps);
                if (cur.Length == 0) return "All (" + (New.Count + Classic.Count) + ")";
                if (string.Equals(cur, Join(New), StringComparison.OrdinalIgnoreCase)) return "New Maps Only";
                if (string.Equals(cur, Join(Classic), StringComparison.OrdinalIgnoreCase)) return "Classic Maps Only";
                if (cur.IndexOf(',') < 0) return cur;
                return "Custom List";
            }
        }

        public static void Next()
        {
            List<string> c = Choices();
            string cur = Normal(Config.Maps);
            int i = c.FindIndex(x => string.Equals(x, cur, StringComparison.OrdinalIgnoreCase));
            Config.Maps = c[(i + 1) % c.Count];
        }
    }

    /// <summary>1.9.19: keeps a menu box where it is, after its animation has moved it (each frame, before it is drawn).</summary>
    public class HoldPosition : MonoBehaviour
    {
        public Vector2 Spot;
        void LateUpdate()
        {
            RectTransform rt = transform as RectTransform;
            if (rt != null && rt.anchoredPosition != Spot) rt.anchoredPosition = Spot;
        }
    }

    /// <summary>"Decksplash Revived - GitHub" on the main menu (top right), made from the game's own news panel so it
    /// looks like the rest of the menu. Mouse click, or select it with a controller / arrow keys and press A / Enter.</summary>
    public static class GitHubLink
    {
        public const string Url = "https://github.com/KowabungaOfficial/Decksplash-Revived";
        public const string Label = "Decksplash Revived - GitHub";

        static Button _button;

        public static void SetEnabled(bool on)
        {
            Updater.FollowGitHub(on);
            if (_button == null || _button.interactable == on) return;
            _button.interactable = on;
        }

        public const string CornerName = "DSR GitHub Corner";
        // the panel's own button animation puts it at (-297, 0) from its anchor (-305, 8 when highlighted; 1.9.19: held at -297, 0)
        public static readonly Vector2 AnimatedSpot = new Vector2(-297f, 0f);
        static readonly Vector2 Margin = new Vector2(16f, 14f);   // the top right corner, like the player card in the top left

        /// <summary>The panel goes into a holder in the top right corner of the screen. Its own highlight animation keeps
        /// setting its position relative to its anchor, so the holder sits that far the other way: the panel lands
        /// in the corner and still nudges when highlighted.</summary>
        public static void FromNewsPanel(Transform panel)
        {
            Transform screen = panel.parent;
            if (screen != null && screen.name == CornerName) screen = screen.parent;
            if (screen == null) return;
            Transform corner = screen.Find(CornerName);
            if (corner == null)
            {
                GameObject go = new GameObject(CornerName, typeof(RectTransform));
                go.layer = panel.gameObject.layer;
                corner = go.transform;
                corner.SetParent(screen, false);
            }
            RectTransform crt = (RectTransform)corner;
            crt.anchorMin = crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(1f, 1f);
            crt.sizeDelta = Vector2.zero;
            crt.anchoredPosition = new Vector2(-AnimatedSpot.x - Margin.x, -AnimatedSpot.y - Margin.y);
            crt.localScale = Vector3.one;
            if (panel.parent != corner) panel.SetParent(corner, false);
            foreach (WishlistButton w in panel.GetComponents<WishlistButton>()) UnityEngine.Object.Destroy(w);
            Button b = panel.GetComponent<Button>();
            if (b == null) { panel.gameObject.SetActive(false); return; }
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++) b.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(Open);
            _button = b;
            // a compact bar in the top right corner (the player card is in the top left): the rounded box and one line
            // of text in the header style
            RectTransform rt = (RectTransform)panel;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(500f, 62f);
            rt.anchoredPosition = AnimatedSpot;
            rt.localScale = Vector3.one;
            foreach (string hide in new[] { "MessageText", "Image", "HeaderBackground" })
            {
                Transform t = panel.Find(hide);
                if (t != null) t.gameObject.SetActive(false);
            }
            Transform header = panel.Find("HeaderText");
            Text text = header != null ? header.GetComponent<Text>() : null;
            if (text != null)
            {
                RectTransform hrt = (RectTransform)header;
                hrt.anchorMin = Vector2.zero; hrt.anchorMax = Vector2.one;
                hrt.offsetMin = new Vector2(14f, 6f); hrt.offsetMax = new Vector2(-14f, -6f);
                hrt.localScale = Vector3.one;
                text.text = Label;
                text.alignment = TextAnchor.MiddleCenter;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.resizeTextMaxSize = 34;
                text.resizeTextMinSize = 16;
                text.resizeTextForBestFit = true;
            }
            Navigation nav = b.navigation; nav.mode = Navigation.Mode.Automatic; b.navigation = nav;
            b.interactable = true;
            // 1.9.19: the highlight animation moved the box 8 units up and left; with the mouse near its bottom or right
            // edge that took the box away from the mouse, which un-highlighted it, which moved it back - it kept jumping.
            // It now stays where it is (it still lights up). The UPDATE NOW copy below gets the same.
            HoldPosition hold = panel.GetComponent<HoldPosition>();
            if (hold == null) hold = panel.gameObject.AddComponent<HoldPosition>();
            hold.Spot = AnimatedSpot;
            panel.gameObject.SetActive(true);
            Updater.Attach(panel, crt.anchoredPosition);   // 1.9.16: UPDATE NOW below it, when there is an update
        }

        public static void Open()
        {
            Log.Info("Opening " + Url);
            try { Application.OpenURL(Url); } catch (Exception e) { Log.Exception("open GitHub page", e); }
        }
    }
}
