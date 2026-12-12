// Decksplash Revived 1.9.21 - Free Skate's map list as a grid of pictures: "SELECT A MAP", a Random tile, then every
// map's picture with its name under it, the picked map's description at the bottom. Built from the game's own parts:
// the Customise Deck screen's panel colours and rounded boxes, the menu's brush font for titles and names, and each
// map's own loading picture (the arenas' from the game, the new maps' from the mod). Mouse, keyboard and controller:
// move around the grid, A / Enter / click to skate, B / Esc back, LB / RB for the next page when there are more maps
// than fit. The game's text list is still there underneath (faded out), so nothing else about Free Skate changes.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UI.Screens;
using SinglePlayer.Challenges;

namespace DeckSplashRevival
{
    /// <summary>Where each tile goes and where the arrows lead (no Unity objects: tested outside the game).</summary>
    public static class MapGridLayout
    {
        // 1.9.21: five across (15 a page) so all the maps, the three finished developer maps too, fit on one page
        public const int Columns = 5, Rows = 3, PerPage = Columns * Rows;
        public const float CardW = 204f, CardH = 170f, Gap = 18f, RandomGap = 34f, Pad = 30f;
        public const float PicH = (CardW - 16f) * 9f / 16f;      // the picture keeps the 16:9 of the loading pictures
        public const int TileRadius = 18, OutlineWidth = 5;       // 1.9.22: one corner for the tile, its picture and its outline
        public const int Random = -1;

        public static int Pages(int count) { return Math.Max(1, (count + PerPage - 1) / PerPage); }
        public static int PageOf(int index) { return index / PerPage; }

        /// <summary>A map tile's top-left corner inside the grid area (x right, y down), the Random tile being left of it.</summary>
        public static Vector2 Place(int index)
        {
            int slot = index % PerPage, col = slot % Columns, row = slot / Columns;
            return new Vector2(Pad + CardW + RandomGap + col * (CardW + Gap), Pad + row * (CardH + Gap));
        }

        public static Vector2 RandomPlace() { return new Vector2(Pad, Pad); }
        public static Vector2 AreaSize() { return new Vector2(Pad * 2 + CardW + RandomGap + Columns * CardW + (Columns - 1) * Gap, Pad * 2 + Rows * CardH + (Rows - 1) * Gap); }

        /// <summary>The tile the arrow leads to (Random = -1, none = -2). dir: 0 up, 1 down, 2 left, 3 right.</summary>
        public static int Neighbour(int index, int dir, int count)
        {
            if (count <= 0) return -2;
            if (index == Random)
            {
                if (dir == 3) return 0;
                return -2;
            }
            int page = PageOf(index), first = page * PerPage, last = Math.Min(count, first + PerPage) - 1;
            int slot = index - first, col = slot % Columns, row = slot / Columns;
            switch (dir)
            {
                case 0: return row > 0 ? index - Columns : -2;
                case 1:
                    {
                        if (index + Columns <= last) return index + Columns;
                        int nextRowStart = first + (row + 1) * Columns;
                        return nextRowStart <= last ? last : -2;     // a shorter last row: its last tile
                    }
                case 2: return col > 0 ? index - 1 : Random;
                case 3: return col < Columns - 1 && index + 1 <= last ? index + 1 : -2;
            }
            return -2;
        }

        /// <summary>The part of a 1920 x 1080 loading picture with the map in it (not its name banner or the blue below).</summary>
        public static Rect PictureUv() { return new Rect(420f / 1920f, 1f - (222f + 608f) / 1080f, 1080f / 1920f, 608f / 1080f); }

        /// <summary>The game's arena picture for a level, from its scene name (Level_Beach_Final -> Arena_Beach).</summary>
        public static string ArenaPicture(string scene)
        {
            if (string.IsNullOrEmpty(scene)) return null;
            string s = scene.ToLowerInvariant();
            if (s.Contains("beach")) return "Arena_Beach";
            if (s.Contains("observatory")) return "Arena_Observatory";
            if (s.Contains("plaza")) return "Arena_Plaza";
            if (s.Contains("quadrant")) return "Arena_Quadrant";
            if (s.Contains("strip")) return "Arena_TheStrip";
            return null;
        }
    }

    public class MapCard : MonoBehaviour, IPointerEnterHandler
    {
        public FreeSkateGrid.View View;
        public int Index;                 // -1 = Random
        public Button Button;
        public Image Back, Outline;
        public Text Name;
        public void OnPointerEnter(PointerEventData e) { if (View != null && Cursor.visible) View.Hover(this); }
    }

    public static class FreeSkateGrid
    {
        public const string Title = "SELECT A MAP";
        /// <summary>The Free Skate screen's green blades and their white edges (TutbladeR / tutBladeL).</summary>
        public static readonly string[] Blades = { "RightPane (1)/RightEdge_Blend", "LeftPane (1)/LeftEdge_Blend" };
        static readonly List<Faded> _faded = new List<Faded>();
        static View _view;
        static readonly List<Texture2D> _owned = new List<Texture2D>();
        public static View Current { get { return _view; } }

        public class View : MonoBehaviour
        {
            public SinglePlayerSelectScreenData Data;
            public Sprite PictureBox;
            public IMenuInputController Input;
            public List<SingleLevelData> Maps = new List<SingleLevelData>();
            public List<MapCard> Cards = new List<MapCard>();
            public MapCard RandomCard;
            public Text Footer, FooterName, PageText;
            public Color Normal, Picked, NameColour = Color.white, PickedName;
            public int Page;
            public bool Locked;
            MapCard _shown;

            public int PageCount { get { return MapGridLayout.Pages(Maps.Count); } }

            public void Hover(MapCard c)
            {
                if (Locked || c == null || Input == null) return;
                Input.CurrentSelectable = c.Button;
            }

            public MapCard Selected
            {
                get
                {
                    Selectable cur = Input != null ? Input.CurrentSelectable : null;
                    if (cur == null) return null;
                    if (RandomCard != null && cur == RandomCard.Button) return RandomCard;
                    return Cards.FirstOrDefault(c => c.Button == cur);
                }
            }

            public void ShowPage(int page, bool select)
            {
                Page = Mathf.Clamp(page, 0, PageCount - 1);
                foreach (MapCard c in Cards) c.gameObject.SetActive(MapGridLayout.PageOf(c.Index) == Page);
                Wire();
                if (PageText != null) PageText.text = PageCount > 1 ? "LB   " + (Page + 1) + " / " + PageCount + "   RB" : "";
                if (select && Input != null)
                {
                    MapCard first = Cards.FirstOrDefault(c => c.Index == Page * MapGridLayout.PerPage);
                    if (first != null) Input.CurrentSelectable = first.Button;
                }
            }

            /// <summary>Explicit up / down / left / right for every tile on the page.</summary>
            void Wire()
            {
                Func<int, Selectable> sel = i => i == MapGridLayout.Random ? (RandomCard != null ? RandomCard.Button : null)
                                               : i >= 0 && i < Cards.Count ? Cards[i].Button : null;
                foreach (MapCard c in Cards.Concat(new[] { RandomCard }))
                {
                    if (c == null) continue;
                    int from = c.Index;
                    Navigation n = new Navigation { mode = Navigation.Mode.Explicit };
                    if (c.Index == MapGridLayout.Random)
                        n.selectOnRight = sel(Page * MapGridLayout.PerPage < Maps.Count ? Page * MapGridLayout.PerPage : -2);
                    else
                    {
                        n.selectOnUp = sel(MapGridLayout.Neighbour(from, 0, Maps.Count));
                        n.selectOnDown = sel(MapGridLayout.Neighbour(from, 1, Maps.Count));
                        n.selectOnLeft = sel(MapGridLayout.Neighbour(from, 2, Maps.Count));
                        n.selectOnRight = sel(MapGridLayout.Neighbour(from, 3, Maps.Count));
                    }
                    c.Button.navigation = n;
                }
            }

            void Update()
            {
                try
                {
                    MapCard on = Locked ? null : Selected;
                    foreach (MapCard c in Cards.Concat(new[] { RandomCard }))
                    {
                        if (c == null || !c.gameObject.activeSelf) continue;
                        bool picked = c == on;
                        c.Back.color = picked ? Picked : Normal;
                        if (c.Outline != null) c.Outline.enabled = picked;
                        c.Name.color = picked ? PickedName : NameColour;
                        float target = picked ? 1.06f : 1f;
                        float s = Mathf.MoveTowards(c.transform.localScale.x, target, Time.unscaledDeltaTime * 0.8f);
                        c.transform.localScale = new Vector3(s, s, 1f);
                        if (picked && c.transform.GetSiblingIndex() != c.transform.parent.childCount - 1) c.transform.SetAsLastSibling();
                    }
                    if (on != _shown)
                    {
                        _shown = on;
                        if (on == null) { FooterName.text = ""; Footer.text = ""; }
                        else if (on.Index == MapGridLayout.Random) { FooterName.text = "RANDOM"; Footer.text = "Skate a map picked at random from all " + Maps.Count + "."; }
                        else
                        {
                            SingleLevelData l = Maps[on.Index];
                            FooterName.text = (l.ReadableName ?? "").ToUpperInvariant();
                            string[] hints = l.Hints;
                            Footer.text = hints != null && hints.Length > 0 ? hints[0].Trim() : "";
                        }
                    }
                }
                catch (Exception e) { Log.Exception("map grid", e); enabled = false; }
            }

            public void NextPage() { if (PageCount > 1) ShowPage((Page + 1) % PageCount, true); }
            public void PreviousPage() { if (PageCount > 1) ShowPage((Page + PageCount - 1) % PageCount, true); }
        }

        // ---------------- building ----------------
        /// <summary>SinglePlayerSelectState.OnEnterState (after): Free Skate's screen gets the grid.</summary>
        public static void Build(object state)
        {
            try
            {
                Clear();
                if (R.Get<bool>(state, "_isChallenge")) return;
                SinglePlayerSelectScreenData data = R.Get<SinglePlayerSelectScreenData>(state, "_singlePlayerSelectScreenData");
                SinglePlayerLevelData levels = R.Get<SinglePlayerLevelData>(state, "_singlePlayerLevelData");
                IMenuInputController mi = R.Get<IMenuInputController>(state, "_menuInputController");
                if (data == null || levels == null || levels.Data == null) return;
                List<SingleLevelData> maps = levels.Data.Where(l => l != null && (int)l.TutorialCategory == 2).ToList();
                if (maps.Count == 0) return;

                // the game's own look: the Customise Deck screen's panel, boxes and colours
                CustomiseDeckScreenData deck = Resources.Load<CustomiseDeckScreenData>(PauseDeck.ScreenPath);
                Image panelImg = ImageAt(deck, "Selector/SelectorBG");
                Image areaImg = ImageAt(deck, "Selector/Scroll View Parent/Scroll View");
                ItemData entry = deck != null && deck.EntryPrototype != null ? deck.EntryPrototype.GetComponentInChildren<ItemData>(true) : null;
                Sprite rounded = panelImg != null ? panelImg.sprite : null;
                Sprite outline = entry != null && entry.OutlineImage != null ? entry.OutlineImage.sprite : null;
                Color panelCol = panelImg != null ? panelImg.color : new Color(0.18f, 0.57f, 0.80f);
                Color areaCol = areaImg != null ? areaImg.color : new Color(0.05f, 0.27f, 0.41f);
                Color cardCol = entry != null && entry.BackgroundImage != null ? entry.BackgroundImage.color : new Color(0.10f, 0.34f, 0.48f);
                Color picked = deck != null ? deck.EquippedColour : new Color(1f, 0.55f, 0.05f);
                if (picked.a < 0.5f) picked = new Color(1f, 0.55f, 0.05f);
                Text brush = BrushText(data);

                // the game's text list and its labels fade out; the green blades stay
                if (data.FreeSkateButtonsParent != null) _faded.Add(Faded.Out(data.FreeSkateButtonsParent.gameObject));
                Transform tutorialRoot = data.transform.Find("Popup/TutorialRoot");
                if (tutorialRoot != null) _faded.Add(Faded.Out(tutorialRoot.gameObject));
                // 1.9.22: the screen's big green blades too (they showed beside the panel)
                foreach (string blade in Blades)
                {
                    Transform b = data.transform.Find(blade);
                    if (b != null) _faded.Add(Faded.Out(b.gameObject));
                }

                Vector2 area = MapGridLayout.AreaSize();
                float panelW = area.x + 48f, panelH = 100f + area.y + 100f;
                GameObject root = new GameObject("DSR_MapSelect", typeof(RectTransform));
                root.transform.SetParent(data.transform, false);
                root.transform.SetAsLastSibling();
                RectTransform rrt = (RectTransform)root.transform;
                rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.5f);
                rrt.pivot = new Vector2(0.5f, 0.5f);
                rrt.sizeDelta = new Vector2(panelW, panelH);
                rrt.anchoredPosition = new Vector2(0f, -40f);
                Image bg = root.AddComponent<Image>();
                bg.sprite = rounded; bg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple; bg.color = panelCol;

                View v = root.AddComponent<View>();
                v.Data = data; v.Input = mi; v.Maps = maps;
                v.Normal = cardCol; v.Picked = picked;
                v.NameColour = Color.white;
                v.PickedName = Color.white;

                Text title = Clone(brush, root.transform, "Title", Title, 60, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(38f, -14f), new Vector2(panelW * 0.7f, 76f));
                title.color = Color.white;
                v.PageText = Body(root.transform, "Pages", UiFonts.Title, 30, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-38f, -22f), new Vector2(420f, 56f));

                // the dark area the tiles sit in
                GameObject areaGo = new GameObject("Maps", typeof(RectTransform));
                areaGo.transform.SetParent(root.transform, false);
                RectTransform art = (RectTransform)areaGo.transform;
                art.anchorMin = art.anchorMax = new Vector2(0.5f, 1f);
                art.pivot = new Vector2(0.5f, 1f);
                art.sizeDelta = area;
                art.anchoredPosition = new Vector2(0f, -100f);
                Image areaBg = areaGo.AddComponent<Image>();
                areaBg.sprite = rounded; areaBg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple; areaBg.color = areaCol;

                // 1.9.22: the tiles, their pictures and the picked tile's outline share one corner (the outline's inner
                // corner is the tile's corner, the picture's is the tile's less its margin), drawn here
                Sprite tileBox = Corners.Fill(MapGridLayout.TileRadius), picBox = Corners.Fill(MapGridLayout.TileRadius - 8);
                outline = Corners.Ring(MapGridLayout.TileRadius, MapGridLayout.OutlineWidth);
                rounded = tileBox;
                v.PictureBox = picBox;
                v.RandomCard = Card(v, areaGo.transform, MapGridLayout.Random, "RANDOM", null, MapGridLayout.RandomPlace(), rounded, outline, brush);
                for (int i = 0; i < maps.Count; i++)
                {
                    Texture tex = Picture(maps[i]);
                    v.Cards.Add(Card(v, areaGo.transform, i, maps[i].ReadableName ?? "?", tex, MapGridLayout.Place(i), rounded, outline, brush));
                }

                // the picked map at the bottom
                v.FooterName = Clone(brush, root.transform, "MapName", "", 40, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(38f, 52f), new Vector2(panelW - 76f, 46f));
                v.FooterName.color = Color.white;
                v.Footer = Body(root.transform, "Description", UiFonts.Body, 24, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(38f, 20f), new Vector2(panelW - 76f, 34f));

                v.ShowPage(0, false);
                if (mi != null)
                {
                    mi.NextTab = (Action)Delegate.Combine(mi.NextTab, new Action(v.NextPage));
                    mi.PreviousTab = (Action)Delegate.Combine(mi.PreviousTab, new Action(v.PreviousPage));
                }
                _view = v;
                FreeSkatePause.OnGridBuilt();
                Log.Info("Free Skate: map grid with " + maps.Count + " maps (" + string.Join(", ", maps.Select(m => m.ReadableName).ToArray()) + ")");
            }
            catch (Exception e) { Log.Exception("Free Skate map grid", e); }
        }

        static Image ImageAt(Component root, string path)
        {
            Transform t = root != null ? root.transform.Find(path) : null;
            return t != null ? t.GetComponent<Image>() : null;
        }

        /// <summary>The menu's brush-font text (the Free Skate list's own button text), to copy.</summary>
        static Text BrushText(SinglePlayerSelectScreenData data)
        {
            Selectable prefab = R.Get<Selectable>(data, "_buttonPrefab");
            Text t = prefab != null ? prefab.GetComponentsInChildren<Text>(true).FirstOrDefault(x => x.name == "Text") ?? prefab.GetComponentInChildren<Text>(true) : null;
            return t;
        }

        static Text Clone(Text template, Transform parent, string name, string text, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 sizeDelta)
        {
            Text t;
            if (template != null)
            {
                GameObject go = UnityEngine.Object.Instantiate(template.gameObject);
                go.name = name;
                go.SetActive(true);
                go.transform.SetParent(parent, false);
                t = go.GetComponent<Text>();
            }
            else t = Body(parent, name, UiFonts.Title, size, align, anchor, pos, sizeDelta);
            RectTransform rt = (RectTransform)t.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.sizeDelta = sizeDelta;
            rt.anchoredPosition = pos;
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = size;
            t.resizeTextMinSize = Math.Min(16, size);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        static Text Body(Transform parent, string name, Font font, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor;
            rt.sizeDelta = sizeDelta; rt.anchoredPosition = pos;
            Text t = go.AddComponent<Text>();
            t.font = font ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            t.fontSize = size; t.alignment = align; t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMaxSize = size; t.resizeTextMinSize = Math.Min(14, size);
            t.raycastTarget = false;
            Shadow s = go.AddComponent<Shadow>(); s.effectColor = new Color(0f, 0f, 0f, 0.5f); s.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        static MapCard Card(View v, Transform parent, int index, string name, Texture picture, Vector2 topLeft, Sprite rounded, Sprite outline, Text brush)
        {
            GameObject go = new GameObject(index == MapGridLayout.Random ? "Random" : "Map " + name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(MapGridLayout.CardW, MapGridLayout.CardH);
            rt.anchoredPosition = new Vector2(topLeft.x + MapGridLayout.CardW / 2f, -(topLeft.y + MapGridLayout.CardH / 2f));
            Image back = go.AddComponent<Image>();
            back.sprite = rounded; back.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple; back.color = v.Normal;
            Button b = go.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = back;
            MapCard c = go.AddComponent<MapCard>();
            c.View = v; c.Index = index; c.Button = b; c.Back = back;

            // the picture, its corners rounded like the box
            GameObject frame = new GameObject("Picture", typeof(RectTransform));
            frame.transform.SetParent(go.transform, false);
            RectTransform frt = (RectTransform)frame.transform;
            frt.anchorMin = new Vector2(0f, 1f); frt.anchorMax = new Vector2(1f, 1f);
            frt.pivot = new Vector2(0.5f, 1f);
            frt.offsetMin = new Vector2(8f, -8f - MapGridLayout.PicH); frt.offsetMax = new Vector2(-8f, -8f);
            Image mask = frame.AddComponent<Image>();
            Sprite picSprite = v.PictureBox ?? rounded;
            mask.sprite = picSprite; mask.type = picSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            mask.color = index == MapGridLayout.Random ? new Color(0.05f, 0.2f, 0.32f) : Color.white;
            mask.raycastTarget = false;
            if (picture != null)
            {
                frame.AddComponent<Mask>().showMaskGraphic = false;
                GameObject pic = new GameObject("Image", typeof(RectTransform));
                pic.transform.SetParent(frame.transform, false);
                RectTransform prt = (RectTransform)pic.transform;
                prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
                RawImage raw = pic.AddComponent<RawImage>();
                raw.texture = picture;
                raw.uvRect = picture.width == 1920 && picture.height == 1080 ? MapGridLayout.PictureUv() : new Rect(0f, 0f, 1f, 1f);
                raw.raycastTarget = false;
            }
            else if (index == MapGridLayout.Random)
            {
                Text q = Clone(brush, frame.transform, "Question", "?", 96, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(MapGridLayout.CardW - 24f, MapGridLayout.PicH));
                q.resizeTextForBestFit = false;
                q.horizontalOverflow = HorizontalWrapMode.Overflow; q.verticalOverflow = VerticalWrapMode.Overflow;   // 1.9.22: it was cut off
                q.color = new Color(1f, 0.807f, 0f);
            }

            c.Name = Clone(brush, go.transform, "Name", name.ToUpperInvariant(), 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(MapGridLayout.CardW - 14f, 42f));

            if (outline != null)
            {
                GameObject ol = new GameObject("Outline", typeof(RectTransform));
                ol.transform.SetParent(go.transform, false);
                RectTransform ort = (RectTransform)ol.transform;
                float ow = MapGridLayout.OutlineWidth;
                ort.anchorMin = Vector2.zero; ort.anchorMax = Vector2.one; ort.offsetMin = new Vector2(-ow, -ow); ort.offsetMax = new Vector2(ow, ow);
                c.Outline = ol.AddComponent<Image>();
                c.Outline.sprite = outline; c.Outline.type = Image.Type.Sliced; c.Outline.color = Color.white; c.Outline.raycastTarget = false;
                c.Outline.enabled = false;
            }

            int idx = index;
            b.onClick.AddListener(delegate { Pick(v, idx); });
            return c;
        }

        /// <summary>A map's picture: the new maps' own loading picture (made small), the arenas' from the game.</summary>
        static Texture Picture(SingleLevelData level)
        {
            try
            {
                Texture2D own = LoadingArt.LoadTexture(level.ReadableName);
                if (own != null)
                {
                    Texture2D small = Shrink(own, MapGridLayout.PictureUv(), 448, 252);
                    if (small != null) { UnityEngine.Object.Destroy(own); _owned.Add(small); return small; }
                    _owned.Add(own);
                    return own;
                }
                string arena = MapGridLayout.ArenaPicture(level.Scene);
                Texture2D t = arena != null ? Resources.Load<Texture2D>("UI/LoadingArenas/" + arena) : null;
                return t ?? Resources.Load<Texture2D>("UI/LoadingArenas/Decksplash_Generic");
            }
            catch (Exception e) { Log.Exception("map picture " + level.ReadableName, e); return null; }
        }

        /// <summary>The map part of a big picture, at tile size (so seven 1920 x 1080 pictures don't sit in memory).</summary>
        static Texture2D Shrink(Texture2D src, Rect uv, int w, int h)
        {
            RenderTexture rt = null, prev = RenderTexture.active;
            try
            {
                rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                RenderTexture.active = rt;
                GL.Clear(true, true, Color.black);
                GL.PushMatrix();
                GL.LoadPixelMatrix(0, w, h, 0);
                Graphics.DrawTexture(new Rect(0, 0, w, h), src, uv, 0, 0, 0, 0);
                GL.PopMatrix();
                Texture2D t = new Texture2D(w, h, TextureFormat.RGB24, true);
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                t.Apply(true);
                t.wrapMode = TextureWrapMode.Clamp;
                t.filterMode = FilterMode.Trilinear;
                t.name = "DSR map tile " + src.name;
                return t;
            }
            catch (Exception e) { Log.Exception("map picture", e); return null; }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
            }
        }

        static void Pick(View v, int index)
        {
            try
            {
                if (v == null || v.Locked || v.Maps.Count == 0) return;
                SingleLevelData l = index == MapGridLayout.Random ? v.Maps[UnityEngine.Random.Range(0, v.Maps.Count)] : v.Maps[index];
                Log.Info("Free Skate: " + (index == MapGridLayout.Random ? "random map - " : "") + l.ReadableName);
                if (v.Data.OnSelectLevel != null) v.Data.OnSelectLevel(l.ReadableName);
            }
            catch (Exception e) { Log.Exception("Free Skate pick", e); }
        }

        /// <summary>SinglePlayerSelectState.<OnEnterState>m__3 (the screen has come in and selected the list's first row).</summary>
        public static void Shown(object state)
        {
            try
            {
                View v = _view;
                if (v == null || v.Input == null || v.Cards.Count == 0) return;
                v.Input.CurrentSelectable = v.Cards[0].Button;
            }
            catch (Exception e) { Log.Exception("Free Skate map grid shown", e); }
        }

        /// <summary>SinglePlayerSelectState.OnMatchmakingComplete: the game locks its list (a match was found); so do we.</summary>
        public static void Lock()
        {
            View v = _view;
            if (v == null) return;
            v.Locked = true;
            foreach (MapCard c in v.Cards.Concat(new[] { v.RandomCard })) if (c != null) c.Button.interactable = false;
        }

        /// <summary>Leaving Free Skate's screen (the screen itself goes with the state): the pictures made for it go too.</summary>
        public static void Clear()
        {
            View v = _view;
            _view = null;
            try
            {
                if (v != null && v.Input != null)
                {
                    v.Input.NextTab = (Action)Delegate.Remove(v.Input.NextTab, new Action(v.NextPage));
                    v.Input.PreviousTab = (Action)Delegate.Remove(v.Input.PreviousTab, new Action(v.PreviousPage));
                }
            }
            catch (Exception e) { Log.Exception("Free Skate map grid tabs", e); }
            foreach (Texture2D t in _owned) if (t != null) UnityEngine.Object.Destroy(t);
            _owned.Clear();
            foreach (Faded f in _faded) { try { if (f.Target != null) f.Back(); } catch { } }
            _faded.Clear();
        }
    }

    /// <summary>1.9.22: rounded boxes drawn here, so the tile, its picture and its outline have matching corners
    /// (the game's own box and outline sprites had different corners). Sliced; 1 sprite pixel = 1 canvas unit.</summary>
    public static class Corners
    {
        static readonly Dictionary<string, Sprite> _made = new Dictionary<string, Sprite>();

        /// <summary>Coverage (0..1) of a rounded rectangle of half size (h, h) with corner radius r, at offset (x, y) from its centre.</summary>
        public static float Coverage(float x, float y, float h, float r)
        {
            float qx = Math.Abs(x) - (h - r), qy = Math.Abs(y) - (h - r);
            float ox = Math.Max(qx, 0f), oy = Math.Max(qy, 0f);
            float d = (float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0f) - r;   // signed distance
            return Mathf.Clamp01(0.5f - d);
        }

        public static Sprite Fill(int radius) { return Make("fill" + radius, radius, 0); }
        public static Sprite Ring(int innerRadius, int width) { return Make("ring" + innerRadius + "x" + width, innerRadius, width); }

        static Sprite Make(string key, int r, int ring)
        {
            Sprite s;
            if (_made.TryGetValue(key, out s) && s != null) return s;
            int outerR = r + ring, size = 2 * outerR + 4;
            float h = size / 2f, hi = h - ring;
            Texture2D t = new Texture2D(size, size, TextureFormat.ARGB32, false);
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = x + 0.5f - h, cy = y + 0.5f - h;
                    float a = Coverage(cx, cy, h - 1f, outerR);
                    if (ring > 0) a = Mathf.Clamp01(a - Coverage(cx, cy, hi - 1f, r));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            t.SetPixels32(px);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.Apply(false, true);
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            float b = outerR + 1;
            s = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            s.name = "DSR rounded " + key;
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _made[key] = s;
            return s;
        }
    }
}
