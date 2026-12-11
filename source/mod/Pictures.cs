// Decksplash Revived 1.9.18 - everyone sees everyone's profile picture, and every skater's name.
//
// Sharing: our picture goes to the match as a small JPG (128x128, a few KB) in the player property "dsrPic", next to
// the name, level and board the game already shares that way. Other players' pictures are read from their properties,
// checked (PNG or JPG, at most 256x256 and 32 KB) and kept for the rest of the match, so a player who leaves still has
// a picture on the results screens. An empty value means "no picture".
//
// Showing: next to each name on the pre-match screen, the results screens (victory, defeat, stats) and the name tags
// over skaters in the match, in a frame of the player's team colour. Players without a picture (bots, split-screen
// guests, older versions) show just their name, as before.
//
// Name tags: the game hid the tag of every skater "owned" by this computer. Offline every skater is (bots and
// split-screen players too), and online the host owns the bots, so those names never showed. A tag is now hidden only
// on the HUD of the skater it belongs to.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using Game.Data;
using Game.Multiplayer.Player;

namespace DeckSplashRevival
{
    public static class ProfilePictures
    {
        public const string Key = "dsrPic";
        public const int SendSize = 128, MaxBytes = 32 * 1024, MaxSide = 256;
        public const string ObjName = "DSR Picture";
        public static readonly Color Background = new Color(0.12f, 0.12f, 0.12f, 1f);   // under transparent parts

        // ---------------- checking picture bytes (no Unity needed) ----------------

        /// <summary>Width and height from a PNG or JPG header. False for anything else.</summary>
        public static bool ImageSize(byte[] b, out int w, out int h)
        {
            w = h = 0;
            if (b == null || b.Length < 24) return false;
            if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A)
            {
                if (b[12] != (byte)'I' || b[13] != (byte)'H' || b[14] != (byte)'D' || b[15] != (byte)'R') return false;
                long pw = BE32(b, 16), ph = BE32(b, 20);
                if (pw <= 0 || ph <= 0 || pw > 65535 || ph > 65535) return false;
                w = (int)pw; h = (int)ph;
                return true;
            }
            if (b[0] != 0xFF || b[1] != 0xD8) return false;
            int p = 2;
            while (p + 3 < b.Length)
            {
                if (b[p] != 0xFF) return false;
                byte m = b[p + 1];
                if (m == 0xFF) { p++; continue; }                                   // fill byte
                if (m == 0xD8 || m == 0x01 || (m >= 0xD0 && m <= 0xD7)) { p += 2; continue; }   // no length
                if (m == 0xD9 || m == 0xDA) return false;                            // image data before any frame header
                int len = (b[p + 2] << 8) | b[p + 3];
                if (len < 2) return false;
                bool sof = m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC;
                if (sof)
                {
                    if (p + 8 >= b.Length || len < 7) return false;
                    h = (b[p + 5] << 8) | b[p + 6];
                    w = (b[p + 7] << 8) | b[p + 8];
                    return w > 0 && h > 0;
                }
                p += 2 + len;
            }
            return false;
        }

        static long BE32(byte[] b, int o) { return ((long)b[o] << 24) | ((long)b[o + 1] << 16) | ((long)b[o + 2] << 8) | b[o + 3]; }

        /// <summary>A picture from another player we are willing to decode: a PNG/JPG of at most 256x256 and 32 KB.</summary>
        public static bool Acceptable(byte[] b)
        {
            int w, h;
            return b != null && b.Length > 0 && b.Length <= MaxBytes && ImageSize(b, out w, out h) && w <= MaxSide && h <= MaxSide;
        }

        public static bool SameBytes(byte[] a, byte[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>The role a self-test copy plays, from its user id ("...-test-join"), or null.</summary>
        public static string TestRoleOf(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return null;
            int i = userId.LastIndexOf("-test-", StringComparison.Ordinal);
            return i < 0 ? null : userId.Substring(i + 6);
        }

        // ---------------- our own picture ----------------
        static byte[] _mine;
        static Texture2D _mineFrom;

        /// <summary>Our picture as sent to others (128x128 JPG), or null with no picture.</summary>
        public static byte[] Mine()
        {
            Texture2D t = Avatars.Current;
            if (t == null) return null;
            if (ReferenceEquals(t, _mineFrom) && _mine != null) return _mine;
            byte[] b = null;
            Texture2D small = null;
            try
            {
                small = Avatars.Square(t, SendSize, Background);
                for (int q = 85; q >= 40 && b == null; q -= 15)
                {
                    byte[] j = small.EncodeToJPG(q);
                    if (j != null && j.Length <= MaxBytes) b = j;
                }
            }
            catch (Exception e) { Log.Exception("picture to send", e); }
            finally { if (small != null) UnityEngine.Object.Destroy(small); }
            _mineFrom = t;
            _mine = b;
            if (b != null) Log.Info("Profile picture to share: " + SendSize + "x" + SendSize + " JPG, " + b.Length + " bytes");
            return b;
        }

        /// <summary>Adds our picture to a set of player properties, unless the player already has exactly that one.</summary>
        public static void AddTo(ExitGames.Client.Photon.Hashtable props, PhotonPlayer p)
        {
            byte[] b = Mine() ?? new byte[0];
            object cur = p != null && p.customProperties != null ? p.customProperties[Key] : null;
            if (cur is byte[] && SameBytes((byte[])cur, b)) return;
            props[Key] = b;
        }

        /// <summary>After choosing a new picture: share it (with the match, if we're in one).</summary>
        public static void Publish()
        {
            try
            {
                PhotonPlayer p = PhotonNetwork.player;
                if (p == null) return;
                ExitGames.Client.Photon.Hashtable props = new ExitGames.Client.Photon.Hashtable();
                AddTo(props, p);
                if (props.Count > 0) p.SetCustomProperties(props);
            }
            catch (Exception e) { Log.Exception("share picture", e); }
        }

        // ---------------- other players' pictures ----------------
        class Pic { public byte[] Bytes; public Texture2D Tex; }
        static readonly Dictionary<string, Pic> _seen = new Dictionary<string, Pic>();

        public static bool IsMe(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return false;
            if (userId == Identity.Id) return true;
            PhotonPlayer me = PhotonNetwork.player;
            return me != null && userId == me.userId;
        }

        /// <summary>The picture of the player with this user id, or null (no picture, a bot, not known).</summary>
        public static Texture2D For(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return null;
            if (IsMe(userId)) return Avatars.Current;
            try
            {
                PhotonPlayer[] all = PhotonNetwork.playerList;
                if (all != null)
                    for (int i = 0; i < all.Length; i++)
                    {
                        PhotonPlayer p = all[i];
                        if (p != null && p.userId == userId)
                        {
                            Take(userId, p.customProperties != null ? p.customProperties[Key] as byte[] : null);
                            break;
                        }
                    }
            }
            catch (Exception e) { Log.Exception("picture lookup", e); }
            Pic pic;
            return _seen.TryGetValue(userId, out pic) ? pic.Tex : null;
        }

        static void Take(string userId, byte[] b)
        {
            if (b == null) return;                                 // no picture property (older version): nothing new
            Pic pic;
            if (_seen.TryGetValue(userId, out pic) && ReferenceEquals(pic.Bytes, b)) return;
            Texture2D tex = b.Length == 0 ? null : Decode(b);
            _seen[userId] = new Pic { Bytes = b, Tex = tex };      // the old texture may still be on a screen: freed at the main menu
            Log.Info("Profile picture of " + userId + ": " + (tex != null ? tex.width + "x" + tex.height : b.Length == 0 ? "none" : "not usable (" + b.Length + " bytes)"));
        }

        public static Texture2D Decode(byte[] b)
        {
            if (!Acceptable(b)) return null;
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!t.LoadImage(b) || t.width > MaxSide || t.height > MaxSide || t.width < 1 || t.height < 1)
            {
                UnityEngine.Object.Destroy(t);
                return null;
            }
            t.name = "DSR picture";
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            return t;
        }

        /// <summary>Main menu: forget the last match's players.</summary>
        public static void OnMainMenu()
        {
            foreach (Pic p in _seen.Values) if (p.Tex != null) UnityEngine.Object.Destroy(p.Tex);
            _seen.Clear();
            _views.Clear();
            TagsSeen.Clear();
            Shown.Clear();
        }

        // ---------------- what was shown (read by the self-test) ----------------
        public class ShownEntry { public string UserId, Name, Deck; public int Team; public bool Picture; }
        public static readonly Dictionary<string, List<ShownEntry>> Shown = new Dictionary<string, List<ShownEntry>>();
        /// <summary>user id -> picture shown on a name tag (any HUD), since the main menu.</summary>
        public static readonly Dictionary<string, bool> TagsSeen = new Dictionary<string, bool>();

        static void Note(string screen, ExpectedPlayer p, int team, bool picture)
        {
            List<ShownEntry> l;
            if (!Shown.TryGetValue(screen, out l)) Shown[screen] = l = new List<ShownEntry>();
            l.Add(new ShownEntry { UserId = p.UserId, Name = p.Name, Deck = p.DeckName, Team = team, Picture = picture });
        }

        public static Color TeamColor(int team)
        {
            return team == SplitScreen.Blue ? new Color(0f, 192f / 255f, 1f, 1f) : new Color(1f, 228f / 255f, 14f / 255f, 1f);
        }

        // ---------------- placing a picture ----------------

        /// <summary>The picture under this parent (made the first time), showing tex in a frame of the team colour.</summary>
        public static PictureView Place(Transform parent, Texture2D tex, int team, float size)
        {
            Transform t = parent.Find(ObjName);
            PictureView v = t != null ? t.GetComponent<PictureView>() : null;
            if (v == null) v = PictureView.Create(parent, size);
            v.Set(tex, TeamColor(team));
            return v;
        }

        static IEnumerable<IGrouping<int, ExpectedPlayer>> Groups(object groups)
        {
            return (groups as IEnumerable<IGrouping<int, ExpectedPlayer>>) ?? Enumerable.Empty<IGrouping<int, ExpectedPlayer>>();
        }

        /// <summary>Pre-match screen: the picture goes first in the row "level  name" (the row is a layout group).</summary>
        public static void OnPreMatch(object data, object groups)
        {
            try
            {
                UI.Screens.Multiplayer.PreMatchScreenData d = data as UI.Screens.Multiplayer.PreMatchScreenData;
                if (d == null) return;
                Shown.Remove("pre-match");
                foreach (IGrouping<int, ExpectedPlayer> g in Groups(groups))
                {
                    List<Text> names = g.Key == 1 ? d.Team1Names : d.Team2Names;
                    int i = 0;
                    foreach (ExpectedPlayer p in g)
                    {
                        if (names == null || i >= names.Count) break;
                        Text name = names[i++];
                        if (name == null || name.transform.parent == null) continue;
                        Texture2D tex = For(p.UserId);
                        PictureView v = Place(name.transform.parent, tex, g.Key, 60f);
                        v.InLayout(60f);
                        v.transform.SetSiblingIndex(0);
                        v.Follow = name;
                        v.Side = 0;
                        Note("pre-match", p, g.Key, tex != null);
                    }
                }
                TestDriver.PreMatchShown();
            }
            catch (Exception e) { Log.Exception("pre-match pictures", e); }
        }

        /// <summary>Stats screen: the picture goes on the outer side of the level number.</summary>
        public static void OnStats(object data, object groups)
        {
            try
            {
                UI.Screens.Multiplayer.GameStatsScreenData d = data as UI.Screens.Multiplayer.GameStatsScreenData;
                if (d == null) return;
                Shown.Remove("stats");
                foreach (IGrouping<int, ExpectedPlayer> g in Groups(groups))
                {
                    List<Text> levels = g.Key == 1 ? d.Team1Levels : d.Team2Levels;
                    int i = 0;
                    foreach (ExpectedPlayer p in g)
                    {
                        if (levels == null || i >= levels.Count) break;
                        Text level = levels[i++];
                        if (level == null) continue;
                        Texture2D tex = For(p.UserId);
                        PictureView v = Place(level.transform, tex, g.Key, 52f);
                        v.Follow = level;
                        v.Side = g.Key == 1 ? -1 : 1;
                        Note("stats", p, g.Key, tex != null);
                    }
                }
            }
            catch (Exception e) { Log.Exception("stats pictures", e); }
        }

        /// <summary>Victory / defeat screens: the picture goes beside the name, on the side away from the text's alignment.</summary>
        public static void OnResults(object data, object groups, object teamObj, string screen)
        {
            try
            {
                UI.Screens.Multiplayer.ResultsScreenData d = data as UI.Screens.Multiplayer.ResultsScreenData;
                if (d == null) return;
                int team = Convert.ToInt32(teamObj);
                Shown.Remove(screen);
                foreach (IGrouping<int, ExpectedPlayer> g in Groups(groups))
                {
                    List<Text> names = g.Key == team ? d.Team1Names : d.Team2Names;   // the game's own choice of lists
                    int i = 0;
                    foreach (ExpectedPlayer p in g)
                    {
                        if (names == null || i >= names.Count) break;
                        Text name = names[i++];
                        if (name == null) continue;
                        Texture2D tex = For(p.UserId);
                        PictureView v = Place(name.transform, tex, g.Key, 48f);
                        v.Follow = name;
                        v.Side = (int)name.alignment % 3 == 2 ? 1 : -1;
                        Note(screen, p, g.Key, tex != null);
                    }
                }
            }
            catch (Exception e) { Log.Exception(screen + " pictures", e); }
        }

        // ---------------- name tags over skaters ----------------
        static FieldInfo _fEntries, _fName;
        static readonly Dictionary<UI.PlayerIndicator, PictureView> _views = new Dictionary<UI.PlayerIndicator, PictureView>();
        static bool _tagWarned;

        /// <summary>PlayerIndicatorHUDWidget.UpdatePlayerIndicatorEntry (postfix, every frame for each shown tag).</summary>
        public static void OnTag(object widget, object player, int team)
        {
            try
            {
                PlayerDefinition pd = player as PlayerDefinition;
                if (ReferenceEquals(pd, null) || widget == null) return;
                if (_fEntries == null) _fEntries = widget.GetType().GetField("_playerIndicatorEntries", BindingFlags.Instance | BindingFlags.NonPublic);
                IDictionary<PlayerDefinition, UI.PlayerIndicator> entries = _fEntries.GetValue(widget) as IDictionary<PlayerDefinition, UI.PlayerIndicator>;
                UI.PlayerIndicator ind;
                if (entries == null || !entries.TryGetValue(pd, out ind) || ind == null) return;
                PictureView v;
                if (!_views.TryGetValue(ind, out v) || v == null)
                {
                    if (_fName == null) _fName = typeof(UI.PlayerIndicator).GetField("_name", BindingFlags.Instance | BindingFlags.NonPublic);
                    Text name = _fName.GetValue(ind) as Text;
                    if (name == null) return;
                    v = Place(name.transform, null, team, 52f);
                    v.Follow = name;
                    v.Side = -1;
                    v.Gap = 10f;
                    _views[ind] = v;
                }
                string owner = pd.Owner;
                Texture2D tex = For(owner);
                v.Set(tex, TeamColor(team));
                if (!string.IsNullOrEmpty(owner)) TagsSeen[owner] = tex != null;
            }
            catch (Exception e) { if (!_tagWarned) { _tagWarned = true; Log.Exception("name tag picture", e); } }
        }

        // whose HUD a tag widget belongs to
        static PlayerDefinition _tagOwner;
        static bool _tagOwnerKnown;

        /// <summary>PlayerIndicatorHUDWidget.Ready (postfix): remember the HUD's own player.</summary>
        public static void OnTagWidgetReady(object widget, object myDefinition)
        {
            try
            {
                Component c = widget as Component;
                if (c == null) return;
                TagOwner o = c.GetComponent<TagOwner>();
                if (o == null) o = c.gameObject.AddComponent<TagOwner>();
                o.Owner = myDefinition as PlayerDefinition;
            }
            catch (Exception e) { Log.Exception("name tags ready", e); }
        }

        /// <summary>PlayerIndicatorHUDWidget.UpdatePlayerIndicators (prefix): which player's HUD is being updated.</summary>
        public static void BeginTags(object widget)
        {
            _tagOwner = null;
            _tagOwnerKnown = false;
            try
            {
                Component c = widget as Component;
                TagOwner o = c != null ? c.GetComponent<TagOwner>() : null;
                if (o != null && !ReferenceEquals(o.Owner, null) && o.Owner != null) { _tagOwner = o.Owner; _tagOwnerKnown = true; }
            }
            catch { }
        }

        /// <summary>Replaces "photonView.isMine" in UpdatePlayerIndicators: hide only the tag of the HUD's own skater.</summary>
        public static bool TagIsOwn(object view)
        {
            PhotonView v = view as PhotonView;
            if (ReferenceEquals(v, null)) return true;
            try { return OwnTag(v); }
            catch { return true; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static bool OwnTag(PhotonView v)
        {
            if (!_tagOwnerKnown) return v.isMine;      // the game's rule
            return v.gameObject == _tagOwner.gameObject;
        }
    }

    /// <summary>Stored on a name tag widget: the player whose HUD it is.</summary>
    public class TagOwner : MonoBehaviour
    {
        public PlayerDefinition Owner;
    }

    /// <summary>A framed profile picture beside a text. Fades with the text; can follow the text's visible edge.</summary>
    public class PictureView : MonoBehaviour
    {
        public RawImage Pic;
        public Image Frame;
        public CanvasGroup Group;
        public LayoutElement Layout;
        public Text Follow;
        public int Side;          // -1 before the text, 1 after it, 0 leave where it is
        public float Gap = 12f;

        public static PictureView Create(Transform parent, float size)
        {
            GameObject go = new GameObject(ProfilePictures.ObjName, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.localScale = Vector3.one;
            PictureView v = go.AddComponent<PictureView>();
            v.Group = go.AddComponent<CanvasGroup>();
            v.Group.blocksRaycasts = false;
            v.Group.interactable = false;
            v.Layout = go.AddComponent<LayoutElement>();
            v.Layout.ignoreLayout = true;
            v.Frame = go.AddComponent<Image>();
            v.Frame.raycastTarget = false;

            GameObject pg = new GameObject("Picture", typeof(RectTransform));
            pg.layer = go.layer;
            RectTransform pr = (RectTransform)pg.transform;
            pr.SetParent(rt, false);
            pr.anchorMin = Vector2.zero;
            pr.anchorMax = Vector2.one;
            float inset = Mathf.Max(2f, Mathf.Round(size / 20f));
            pr.offsetMin = new Vector2(inset, inset);
            pr.offsetMax = new Vector2(-inset, -inset);
            v.Pic = pg.AddComponent<RawImage>();
            v.Pic.raycastTarget = false;
            return v;
        }

        /// <summary>Takes part in the parent's layout group, as a square of this size.</summary>
        public void InLayout(float size)
        {
            Layout.ignoreLayout = false;
            Layout.minWidth = Layout.preferredWidth = size;
            Layout.minHeight = Layout.preferredHeight = size;
            Layout.flexibleWidth = Layout.flexibleHeight = 0f;
            RectTransform rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(size, size);
        }

        public Texture Shown { get { return Pic != null ? Pic.texture : null; } }

        public void Set(Texture tex, Color frame)
        {
            if (Pic != null && !ReferenceEquals(Pic.texture, tex)) Pic.texture = tex;
            if (Frame != null && Frame.color != frame) Frame.color = frame;
            bool on = tex != null;
            if (gameObject.activeSelf != on)
            {
                gameObject.SetActive(on);
                if (!Layout.ignoreLayout && transform.parent is RectTransform) LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform.parent);
            }
            if (on) LateUpdate();
        }

        void LateUpdate()
        {
            if (Follow == null) return;
            if (Group != null) Group.alpha = Follow.isActiveAndEnabled ? Follow.color.a * Follow.canvasRenderer.GetAlpha() : 0f;
            if (Side == 0 || transform.parent != Follow.transform) return;
            RectTransform tr = Follow.rectTransform;
            Rect r = tr.rect;
            float w = Mathf.Min(Follow.preferredWidth, r.width);
            if (w < 0f) w = 0f;
            int h = (int)Follow.alignment % 3;                     // 0 left, 1 centre, 2 right
            float left = h == 0 ? r.xMin : h == 1 ? r.center.x - w * 0.5f : r.xMax - w;
            RectTransform rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = tr.pivot;
            rt.pivot = new Vector2(Side < 0 ? 1f : 0f, 0.5f);
            rt.anchoredPosition = new Vector2(Side < 0 ? left - Gap : left + w + Gap, r.center.y);
        }
    }
}
