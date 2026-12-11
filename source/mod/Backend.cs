// Decksplash Revived - local replacements for PlayFab (catalog, inventory, XP, cloud scripts) and the Steam party
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Newtonsoft.Json;
using WellFired.Promise;
using Playfab.Data;
using PlayFab.ClientModels;
using Data.Customisation;
using Data.Stats;
using Game.Data;
using Bossa.Decksplash.Game.Logic;
using Bossa.Decksplash.Game.Stats;
using Bossa.Decksplash.Net.Players;
using Bossa.Decksplash.Net.Party;
using Bossa.Skateyboard;
using Networking;

namespace DeckSplashRevival
{
    public static class LocalBackend
    {
        static Catalog _catalog;
        static CareerStats _career;

        // ---------------- cosmetics ----------------
        public static Catalog BuildCatalog()
        {
            if (_catalog != null) return _catalog;
            List<CatalogItem> items = new List<CatalogItem>();
            try
            {
                BoardVisualisationDataLookup lookup = BoardVisualisationDataLookup.Create();
                Add(items, lookup.Decks, "deck");
                Add(items, lookup.Trucks, "truck");
                Add(items, lookup.Wheels, "wheel");
                EnsureCommons(items);
            }
            catch (Exception e) { Log.Exception("BuildCatalog", e); }
            CatalogItem box = new CatalogItem();
            box.ItemId = Rewards.LootBoxId;
            box.ItemClass = "lootbox";
            box.CatalogVersion = "DeckCatalogue";
            box.DisplayName = "Loot Box";
            box.Description = "";
            box.Tags = new List<string> { "lootbox", "common", "dsr" };
            box.VirtualCurrencyPrices = new Dictionary<string, uint> { { "DS", 0u } };
            box.RealCurrencyPrices = new Dictionary<string, uint>();
            items.Add(box);
            _catalog = new Catalog { Data = items };
            Log.Info("Local cosmetics catalog: " + _catalog.Decks.Count() + " decks, " + _catalog.Trucks.Count() + " trucks, " + _catalog.Wheels.Count() + " wheels (all unlocked)");
            return _catalog;
        }

        static void Add(List<CatalogItem> items, Dictionary<string, BoardVisualisationData> dict, string itemClass)
        {
            if (dict == null) return;
            foreach (string key in dict.Keys)
            {
                CatalogItem item = new CatalogItem();
                item.ItemId = key;
                item.ItemClass = itemClass;
                item.CatalogVersion = "DeckCatalogue";
                item.DisplayName = Boards.DisplayName(key) ?? Pretty(key, itemClass);
                item.Description = "";
                item.Tags = new List<string> { itemClass, RarityOf(key), "dsr" };
                // Customise Deck reads a coin price for every item (shown on locked ones); without it the list stays empty
                item.VirtualCurrencyPrices = new Dictionary<string, uint> { { "DS", PriceOf(item.Tags[1]) } };
                item.RealCurrencyPrices = new Dictionary<string, uint>();
                items.Add(item);
            }
        }

        static uint PriceOf(string rarity)
        {
            return rarity == "legendary" ? 2000u : rarity == "epic" ? 1000u : rarity == "rare" ? 500u : 250u;
        }

        static readonly Dictionary<string, string> _rarity = new Dictionary<string, string>();

        public static string RarityOf(string id)
        {
            string r;
            if (id == null) return "common";
            if (_rarity.TryGetValue(id, out r)) return r;
            string l = id.ToLowerInvariant();
            if ((r = Boards.Rarity(id)) != null) { }
            else if (l.Contains("iambread") || l.Contains("surgeon") || l.Contains("alpha")) r = "legendary";
            else
            {
                uint h = 2166136261;
                foreach (char ch in id) { h ^= ch; h *= 16777619; }
                uint v = h % 100;
                r = v < 55 ? "common" : v < 82 ? "rare" : v < 95 ? "epic" : "legendary";
            }
            _rarity[id] = r;
            return r;
        }

        static void EnsureCommons(List<CatalogItem> items)
        {
            foreach (string cls in new[] { "deck", "truck", "wheel" })
            {
                List<CatalogItem> ofClass = items.Where(i => i.ItemClass == cls).OrderBy(i => i.ItemId).ToList();
                int commons = ofClass.Count(i => i.Tags[1] == "common");
                foreach (CatalogItem i in ofClass)
                {
                    if (commons >= 3) break;
                    if (i.Tags[1] == "common") continue;
                    i.Tags[1] = "common"; _rarity[i.ItemId] = "common"; commons++;
                    if (i.VirtualCurrencyPrices != null) i.VirtualCurrencyPrices["DS"] = PriceOf("common");
                }
            }
        }

        static string Pretty(string id, string itemClass)
        {
            string s = id ?? "";
            if (s.StartsWith(itemClass + "_", StringComparison.OrdinalIgnoreCase)) s = s.Substring(itemClass.Length + 1);
            string[] words = s.Replace('-', '_').Split(new[] { '_', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
                words[i] = words[i].Length > 1 ? char.ToUpperInvariant(words[i][0]) + words[i].Substring(1) : words[i].ToUpperInvariant();
            return words.Length == 0 ? id : string.Join(" ", words);
        }

        public static List<ItemInstance> InventoryList()
        {
            Catalog c = BuildCatalog();
            List<ItemInstance> list = new List<ItemInstance>();
            foreach (CatalogItem ci in c.Data)
            {
                if (ci.ItemClass == "lootbox" || !Rewards.IsOwned(ci.ItemId)) continue;
                ItemInstance ii = new ItemInstance();
                ii.ItemId = ci.ItemId;
                ii.ItemInstanceId = "dsr-" + ci.ItemId;
                ii.ItemClass = ci.ItemClass;
                ii.CatalogVersion = ci.CatalogVersion;
                ii.DisplayName = ci.DisplayName;
                list.Add(ii);
            }
            for (int i = 0; i < Rewards.LootBoxes; i++)
            {
                ItemInstance box = new ItemInstance();
                box.ItemId = Rewards.LootBoxId;
                box.ItemInstanceId = "dsr-lootbox-" + i;
                box.ItemClass = "lootbox";
                box.CatalogVersion = "DeckCatalogue";
                box.DisplayName = "Loot Box";
                list.Add(box);
            }
            return list;
        }

        public static void ApplyToPlayerData(Catalog catalog)
        {
            try
            {
                Rewards.GrantLevelUpBoxes();   // pays out any level reached without its box
                SaveData.PlayerData pd = SaveData.PlayerData.Load();
                foreach (string id in new[] { pd.CurrentDeck, pd.CurrentTruck, pd.CurrentWheel })
                    if (!Util.Blank(id) && catalog.Data.Any(o => o.ItemId == id)) Rewards.Own(id);
                pd.Inventory = new Catalog(catalog, InventoryList());
                catalog = pd.Inventory;
                if (catalog.Decks.Any() && (Util.Blank(pd.CurrentDeck) || !catalog.Decks.Any(o => o.ItemId == pd.CurrentDeck)))
                    pd.CurrentDeck = catalog.RandomDeck(Rarity.Common).ItemId;
                if (catalog.Trucks.Any() && (Util.Blank(pd.CurrentTruck) || !catalog.Trucks.Any(o => o.ItemId == pd.CurrentTruck)))
                    pd.CurrentTruck = catalog.RandomTruck(Rarity.Common).ItemId;
                if (catalog.Wheels.Any() && (Util.Blank(pd.CurrentWheel) || !catalog.Wheels.Any(o => o.ItemId == pd.CurrentWheel)))
                    pd.CurrentWheel = catalog.RandomWheel(Rarity.Common).ItemId;
                SaveData.PlayerData.Save(pd);
            }
            catch (Exception e) { Log.Exception("ApplyToPlayerData", e); }
        }

        public static void SyncPlayerInventory()
        {
            try
            {
                SaveData.PlayerData pd = SaveData.PlayerData.Load();
                pd.Inventory = new Catalog(BuildCatalog(), InventoryList());
                SaveData.PlayerData.Save(pd);
            }
            catch (Exception e) { Log.Exception("SyncPlayerInventory", e); }
        }

        public static string RandomItem(string itemClass)
        {
            Catalog c = BuildCatalog();
            IEnumerable<CatalogItem> src = itemClass == "deck" ? c.Decks : itemClass == "truck" ? c.Trucks : c.Wheels;
            List<CatalogItem> list = src.ToList();
            return list.Count == 0 ? "" : list[UnityEngine.Random.Range(0, list.Count)].ItemId;
        }

        // ---------------- PlayfabClientApiCall replacements ----------------
        public static object GetCatalogItems(object version) { return Promise<Catalog>.Resolved(BuildCatalog()); }
        public static object GetInventory() { return Promise<List<ItemInstance>>.Resolved(InventoryList()); }
        public static object UnlockLootBox(object a, object b) { return Promise<List<ItemInstance>>.Rejected(new Exception("Loot boxes need the old PlayFab servers. Everything is already unlocked.")); }
        public static object Login() { return Promise<LoginResult>.Rejected(new Exception("PlayFab login is disabled by Decksplash Revived")); }
        static float _claimedAt = -1f;

        public static object CheckMailingList(object email)
        {
            string response = "AlreadyClaimed";
            if (!Rewards.FreeClaimed)
            {
                Rewards.FreeClaimed = true;
                Rewards.AddLootBoxes(Rewards.FreeClaimAmount, "free loot box claim");
                SyncPlayerInventory();
                _claimedAt = Time.realtimeSinceStartup;
                response = "Subscribed";
            }
            else if (_claimedAt >= 0f && Time.realtimeSinceStartup - _claimedAt < 120f)
                response = "Subscribed";   // the claim button pressed again on the same screen: the box is already there
            return Promise<CheckMailingListSubscriptionStatusResponse>.Resolved(JsonConvert.DeserializeObject<CheckMailingListSubscriptionStatusResponse>("{\"SubscriptionResponse\":\"" + response + "\"}"));
        }

        public static object CheckEmailReward()
        {
            string claimed = Rewards.FreeClaimed ? "true" : "false";
            return Promise<CheckIfClaimedEmailRewardAlreadyResponse>.Resolved(JsonConvert.DeserializeObject<CheckIfClaimedEmailRewardAlreadyResponse>("{\"RewardClaimedAlready\":\"" + claimed + "\"}"));
        }
        public static object GrantBoard() { return Promise<object>.Resolved(null); }
        public static object GetExperienceTables() { return Promise<IDictionary<int, int>>.Resolved(ExperienceTable()); }

        static IDictionary<int, int> ExperienceTable()
        {
            Dictionary<int, int> d = new Dictionary<int, int>();
            for (int i = 0; i <= 200; i++) d[i] = Progress.Threshold(i);
            return d;
        }

        public static object GetBreakdown(object teamObj, object outcomeObj, object groupsObj, object trackerObj)
        {
            try
            {
                Team team = (Team)teamObj;
                IOutCome outcome = outcomeObj as IOutCome;
                IEnumerable<IGrouping<int, ExpectedPlayer>> groups = groupsObj as IEnumerable<IGrouping<int, ExpectedPlayer>>;
                StatsTracker tracker = trackerObj as StatsTracker;
                bool win = outcome != null && outcome.IsWin(team);

                PlayerStats mine = null;
                List<PlayerStats> all = new List<PlayerStats>();
                if (groups != null && tracker != null)
                    foreach (IGrouping<int, ExpectedPlayer> g in groups)
                        foreach (ExpectedPlayer p in g)
                        {
                            PlayerStats s = null;
                            try { s = tracker.StatsForPlayer(p.PlayerId); } catch { }
                            if (s == null) continue;
                            all.Add(s);
                            if (p.IsMe) mine = s;
                        }

                MedalType mLanded = Medal(mine, all, s => s.ScoreLanded);
                MedalType mCombo = Medal(mine, all, s => s.HighestComboScoreLanded);
                MedalType mBuffed = Medal(mine, all, s => s.ScoreBuffed);
                MedalType mDenied = Medal(mine, all, s => s.ScoreDenied);
                MedalType[] medals = { mLanded, mCombo, mBuffed, mDenied };

                int finish = 300, winXp = win ? 250 : 0;
                int gold = medals.Count(m => m == MedalType.Gold) * 150;
                int silver = medals.Count(m => m == MedalType.Silver) * 100;
                int bronze = medals.Count(m => m == MedalType.Bronze) * 50;

                int prevLevel = Progress.Level, prevXp = Progress.XP;
                Progress.Add(finish + winXp + gold + silver + bronze);
                int earned = Rewards.GrantLevelUpBoxes();
                if (earned > 0) LevelUpToast.Show(Progress.Level, earned);
                SyncPlayerInventory();

                GameBreakdownData data = new GameBreakdownData();
                data.Breakdown = new Breakdown
                {
                    Bonuses = new Bonuses { MatchFinished = finish, Win = winXp, GoldenMedal = gold, SilverMedal = silver, BronzeMedal = bronze, FirstWinOfTheDay = 0 },
                    Modifiers = new Modifiers { GroupBonus = 0f, LeaverPenalty = 0f }
                };
                data.Progression = new Progression { PreviousLevel = prevLevel, PreviousXP = prevXp, Level = Progress.Level, XP = Progress.XP };
                data.Medals = new Medals { ScoreLanded = mLanded, HighestComboScoreLanded = mCombo, ScoreBuffed = mBuffed, ScoreDenied = mDenied };
                data.AverageStats = new List<Stat>
                {
                    MakeStat("ScoreLanded", all, s => s.ScoreLanded),
                    MakeStat("HighestComboScoreLanded", all, s => s.HighestComboScoreLanded),
                    MakeStat("ScoreBuffed", all, s => s.ScoreBuffed),
                    MakeStat("ScoreDenied", all, s => s.ScoreDenied)
                };
                return Promise<GameBreakdownData>.Resolved(data);
            }
            catch (Exception e)
            {
                Log.Exception("GetBreakdown", e);
                return Promise<GameBreakdownData>.Rejected(e);
            }
        }

        static MedalType Medal(PlayerStats mine, List<PlayerStats> all, Func<PlayerStats, int> f)
        {
            if (mine == null || f(mine) <= 0) return MedalType.None;
            int rank = all.Count(s => f(s) > f(mine));
            return rank == 0 ? MedalType.Gold : rank == 1 ? MedalType.Silver : rank == 2 ? MedalType.Bronze : MedalType.None;
        }

        static Stat MakeStat(string name, List<PlayerStats> all, Func<PlayerStats, int> f)
        {
            Stat st = new Stat();
            st.StatisticName = name;
            st.Value = all.Count == 0 ? 0f : (float)all.Average(s => (double)f(s));
            st.IsCareerBest = false;
            return st;
        }

        // ---------------- PlayfabCloudScript.Execute<T> replacement ----------------
        public static object CloudScript(string fn, object data, RuntimeTypeHandle handle)
        {
            Type t = Type.GetTypeFromHandle(handle);
            string json = null;
            switch (fn)
            {
                case "checkClientVersion": json = "{\"ResultCode\":1,\"Message\":\"OK\",\"Header\":\"\"}"; break;
                case "getMapData": json = MapDataJson(); break;
                case "getExperienceTables": json = JsonConvert.SerializeObject(ExperienceTable()); break;
                case "getPlayerDataFor": json = "{}"; break;
                case "openALootBox":
                    json = Rewards.OpenLootBoxJson();
                    if (json == null) return Invoke(typeof(Promise<>).MakeGenericType(t), "Rejected", new Exception("You have no loot boxes"));
                    break;
                case "grantBreadBoard":
                case "grantSurgeonBoard":
                case "grantAlphaBoard": json = "null"; break;
            }
            Type promiseType = typeof(Promise<>).MakeGenericType(t);
            if (json != null)
            {
                try { return Invoke(promiseType, "Resolved", JsonConvert.DeserializeObject(json, t)); }
                catch (Exception e) { Log.Exception("CloudScript " + fn, e); return Invoke(promiseType, "Rejected", e); }
            }
            Log.Info("Old online feature '" + fn + "' skipped (not needed offline)");
            return Invoke(promiseType, "Rejected", new Exception("Cloud function '" + fn + "' is not available"));
        }

        static object Invoke(Type promiseType, string name, object arg)
        {
            foreach (MethodInfo m in promiseType.GetMethods(BindingFlags.Public | BindingFlags.Static))
                if (m.Name == name && m.GetParameters().Length == 1) return m.Invoke(null, new object[] { arg });
            throw new MissingMethodException(promiseType.FullName, name);
        }

        public static List<string> MapNames()
        {
            List<string> names = new List<string>(CustomMaps.OriginalMaps);
            names.AddRange(CustomMaps.Names);
            if (!Util.Blank(Config.Maps))
                names = Config.Maps.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            try
            {
                MapLibrary lib = Resources.Load<MapLibrary>("Data/MapLibrary");
                if (lib != null)
                {
                    HashSet<string> valid = new HashSet<string>(lib.GetMapsInfos().Where(m => m != null).Select(m => m.MapName));
                    List<string> filtered = names.Where(n => valid.Contains(n)).ToList();
                    if (filtered.Count == 0)
                    {
                        Log.Warn("None of the configured maps exist (" + string.Join(",", names.ToArray()) + "); available: " + string.Join(",", valid.ToArray()));
                        filtered = CustomMaps.OriginalMaps.Concat(CustomMaps.Names).Where(n => valid.Contains(n)).ToList();
                    }
                    if (filtered.Count > 0) names = filtered;
                }
            }
            catch (Exception e) { Log.Exception("MapNames", e); }
            return names;
        }

        static string MapDataJson()
        {
            List<string> names = MapNames();
            Dictionary<string, int> w = new Dictionary<string, int>();
            foreach (string n in names) w[n] = 1;
            Log.Info("Map rotation: " + string.Join(", ", names.ToArray()));
            return JsonConvert.SerializeObject(new Dictionary<string, object> { { "WeightMaps", w } });
        }

        // ---------------- career stats (kept in memory for the session) ----------------
        public static object GetCareerStats()
        {
            if (_career == null) _career = new CareerStats();
            return Promise<CareerStats>.Resolved(_career);
        }

        public static object SaveCareerStats(object stats)
        {
            CareerStats cs = stats as CareerStats;
            if (cs != null) _career = cs;
            if (_career == null) _career = new CareerStats();
            return Promise<CareerStats>.Resolved(_career);
        }
    }

    /// <summary>Replaces the Steam lobby party: you are always the party host.</summary>
    public class LocalPartyHandler : IPartyHandler, IPartyConnectionDistributor
    {
        readonly List<IRecievePlayerConnectionMessages> _listeners = new List<IRecievePlayerConnectionMessages>();

        public LocalPartyHandler(PartyDataContainer container)
        {
            PartyDataContainer = container;
            OnHostMigrated = delegate { };
            OnJoin = delegate { };
            OnLeave = delegate { };
            OnMatchMakingStarted = delegate { };
            OnMatchMakingStopped = delegate { };
            OnFoundMatch = delegate { };
        }

        public PartyDataContainer PartyDataContainer { get; private set; }
        public string PartyId { get { return "dsr-party-" + Identity.Id; } }
        public bool IsHost { get { return true; } }
        public Action OnHostMigrated { get; set; }
        public Action OnJoin { get; set; }
        public Action OnLeave { get; set; }
        public Action OnMatchMakingStarted { get; set; }
        public Action OnMatchMakingStopped { get; set; }
        public Action<string> OnFoundMatch { get; set; }

        public void StartMatchMaking() { }
        public void StopMatchMaking() { }
        public void FoundMatch(string matchId) { }
        public void Join() { }
        public void Leave() { }
        public void Invite() { Log.Info("Steam party invites are not used; friends can join with Play Online."); }
        public void Kick(INetPlayer netPlayer) { }
        public void Update(float deltaTime) { }

        public IPromise Sync()
        {
            try
            {
                foreach (NetPlayerData d in PartyDataContainer.NetPlayerData)
                {
                    d.DisplayName = Identity.Name;
                    d.Level = Progress.Level;
                    d.ExperiencePoints = Progress.XP;
                    d.Rating = 1000;
                    if (d.NetPlayer != null && d.NetPlayer.UniqueId == Identity.Id && Avatars.Current != null) d.Avatar = Avatars.Current;
                }
            }
            catch (Exception e) { Log.Exception("Party.Sync", e); }
            return Promise.Resolved();
        }

        public void Register(IRecievePlayerConnectionMessages register) { if (register != null && !_listeners.Contains(register)) _listeners.Add(register); }
        public void Unregister(IRecievePlayerConnectionMessages unregister) { _listeners.Remove(unregister); }
        public IPartyHandler GetPartyHandler() { return this; }
    }

    public class TeamGroup : IGrouping<int, ExpectedPlayer>
    {
        readonly List<ExpectedPlayer> _items;
        public TeamGroup(int key, List<ExpectedPlayer> items) { Key = key; _items = items; }
        public int Key { get; private set; }
        public IEnumerator<ExpectedPlayer> GetEnumerator() { return _items.GetEnumerator(); }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() { return _items.GetEnumerator(); }
    }
}
