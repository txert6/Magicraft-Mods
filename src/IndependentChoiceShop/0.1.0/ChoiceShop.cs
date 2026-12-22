using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace Jasper.Magicraft.FreeShop
{
    [BepInPlugin("jasper.magicraft.independentshop", "Independent Choice Shop", "0.1.0")]
    public sealed class ChoiceShop : BaseUnityPlugin
    {
        private struct Entry
        {
            internal ItemType Kind;
            internal int Id;
            internal string Name;
            internal Entry(ItemType kind, int id, string name)
            { Kind = kind; Id = id; Name = name; }
        }

        private readonly List<Entry> entries = new List<Entry>();
        private ConfigEntry<bool> enabledShop;
        private ConfigEntry<float> interactDistance;
        private ConfigEntry<float> offsetX;
        private Entity offer;
        private World offerWorld;
        private Entity normalBall;
        private SpecialObj303EndlessStoreRefresher endlessBall;
        private int refreshStamp;
        private ItemType offerKind;
        private int offerId;
        private RoomController offerRoom;
        private Vector2Int offerRoomPos;
        private Vector3 anchor;
        private bool nearby;
        private bool show;
        private float nextScan;
        private Vector2 scroll;
        private ItemType activeKind = ItemType.Wand;
        private string search = "";
        private string feedback = "";
        private GUIStyle wideLabel;
        private GUIStyle shopButton;
        private GUIStyle rowButton;
        private GUIStyle searchBox;

        private void Awake()
        {
            enabledShop = Config.Bind("Shop", "Enabled", true, "Show the choice shop beside a normal or endless refresh orb.");
            interactDistance = Config.Bind("Shop", "InteractDistance", 5f, "Distance from the native refresh orb.");
            offsetX = Config.Bind("Shop", "OfferOffsetX", 1.6f, "Place the selected item beside the orb; negative moves it left.");
            Logger.LogInfo("Independent Choice Shop 0.1.0 loaded; no changes to other plugins, currency or ranking logic.");
        }

        private static bool InRun(LevelMgr level, PlayerMgr player)
        {
            return level != null && player != null && level.CurrentRoomCtrller != null &&
                QuickCreateSystem.Inst != null;
        }

        private static float PlanarDistanceSquared(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dy = a.y - b.y;
            return dx * dx + dy * dy;
        }

        private bool NativeAnchor(EntityManager em, Vector3 player, out Vector3 p)
        {
            normalBall = Entity.Null;
            endlessBall = null;
            p = default;
            float radius = Mathf.Clamp(interactDistance.Value, 1f, 8f);
            float best = radius * radius;
            if (GameMgr.InEndlessMode)
            {
                if (SpecialObj301EndlessStoreCtrller.Inst == null) return false;
                foreach (var orb in FindObjectsByType<SpecialObj303EndlessStoreRefresher>(FindObjectsSortMode.None))
                {
                    if (orb == null || !orb.isActiveAndEnabled ||
                        orb.Model == null || !orb.Model.activeInHierarchy) continue;
                    float d = PlanarDistanceSquared(orb.transform.position, player);
                    if (d >= best) continue;
                    best = d;
                    endlessBall = orb;
                    p = orb.transform.position;
                }
                return endlessBall != null;
            }

            using (var query = em.CreateEntityQuery(ComponentType.ReadOnly<SpecialObj18>(),
                                                    ComponentType.ReadOnly<LocalTransform>()))
            using (var candidates = query.ToEntityArray(Allocator.Temp))
            {
                for (int i = 0; i < candidates.Length; i++)
                {
                    Entity e = candidates[i];
                    SpecialObj18 b = em.GetComponentData<SpecialObj18>(e);
                    if (!b.isInitialized) continue;
                    if (em.HasComponent<Parent>(e) && !em.HasComponent<LocalToWorld>(e)) continue;
                    Vector3 pos = em.HasComponent<LocalToWorld>(e)
                        ? (Vector3)em.GetComponentData<LocalToWorld>(e).Position
                        : (Vector3)em.GetComponentData<LocalTransform>(e).Position;
                    float d = PlanarDistanceSquared(pos, player);
                    if (d >= best) continue;
                    best = d;
                    normalBall = e;
                    p = pos;
                }
            }
            return normalBall != Entity.Null;
        }

        private int Stamp(EntityManager em)
        {
            if (endlessBall != null) return unchecked((endlessBall.costStage * 397) ^ endlessBall.freeCost);
            return normalBall != Entity.Null && em.Exists(normalBall)
                ? em.GetComponentData<SpecialObj18>(normalBall).useTimer : int.MinValue;
        }

        private void TryRemoveOffer()
        {
            World w = offerWorld;
            Entity e = offer;
            offer = Entity.Null;
            offerWorld = null;
            offerRoom = null;
            if (w == null || !w.IsCreated || e == Entity.Null) return;
            var em = w.EntityManager;
            if (!em.Exists(e) || !em.HasComponent<Item>(e)) return;
            Item item = em.GetComponentData<Item>(e);
            // A purchase already claimed this item; let the native lifecycle finish.
            if (!item.isStore || item.onPick) return;
            if (item.isInitialized && item.itemMono.Value != null && ObjPoolMgr.Inst != null)
                ObjPoolMgr.Inst.RecycleGO(item.itemMono.Value.gameObject);
            em.DestroyEntity(e);
        }

        private void Update()
        {
            try
            {
                var w = World.DefaultGameObjectInjectionWorld;
                var level = LevelMgr.Inst;
                var player = PlayerMgr.Inst;
                if (!enabledShop.Value || w == null || !w.IsCreated || !InRun(level, player))
                {
                    nearby = show = false;
                    TryRemoveOffer();
                    return;
                }
                var em = w.EntityManager;
                if (offer != Entity.Null)
                {
                    if (w != offerWorld || level.CurrentRoomCtrller != offerRoom ||
                        level.CurrentRoomMapPos != offerRoomPos || !em.Exists(offer) ||
                        !em.HasComponent<Item>(offer))
                    {
                        TryRemoveOffer();
                    }
                    else
                    {
                        var item = em.GetComponentData<Item>(offer);
                        if (!item.isStore)
                        {
                            offer = Entity.Null; offerWorld = null; offerRoom = null;
                        }
                        else if (!item.onPick && (item.onRefresh || item.info.type != offerKind ||
                            item.info.id != offerId || Stamp(em) != refreshStamp))
                        {
                            TryRemoveOffer();
                            feedback = "原商店已刷新，请重新选货。";
                        }
                    }
                }
                if (Time.unscaledTime < nextScan) return;
                nextScan = Time.unscaledTime + 0.25f;
                nearby = NativeAnchor(em, player.PlayerPointIgnoreZ, out anchor);
                if (!nearby) show = false;
            }
            catch (Exception ex)
            {
                nearby = show = false;
                Logger.LogWarning("Shop update suspended for this frame: " + ex.Message);
                nextScan = Time.unscaledTime + 1f;
            }
        }

        private static int ModeSpellId(int id)
        { return SpellConfig.ResolveCurrentModeID(id); }

        private void RefreshCatalogue()
        {
            entries.Clear();
            if (WandConfig.list != null)
            {
                foreach (var w in WandConfig.list)
                    if (w != null && w.id > 0 && (w.priceCoin > 0 || w.priceHP > 0))
                        entries.Add(new Entry(ItemType.Wand, w.id, w.GetName()));
            }
            if (SpellConfig.list != null && SpellConfig.dic != null)
            {
                var seen = new HashSet<int>();
                foreach (var original in SpellConfig.list)
                {
                    if (original == null || original.id <= 0) continue;
                    int id = ModeSpellId(original.id);
                    SpellConfig s;
                    if (!seen.Add(id) || !SpellConfig.dic.TryGetValue(id, out s) || s == null ||
                        (s.priceCoin <= 0 && s.priceHP <= 0) ||
                        (!GameMgr.InEndlessMode && (s.endlessOriginalID > 0 || s.isEndlessUnlockSpell))) continue;
                    entries.Add(new Entry(ItemType.Spell, id, s.GetName(false)));
                }
            }
            if (PotionConfig.list != null)
                foreach (var p in PotionConfig.list)
                    if (p.id > 0 && p.priceCoin > 0)
                        entries.Add(new Entry(ItemType.Potion, p.id, p.GetName(null)));
            entries.Sort((a,b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) :
                string.Compare(a.Name, b.Name, StringComparison.CurrentCulture));
        }

        private static bool Allowed(ItemType t)
        { return t == ItemType.Wand || t == ItemType.Spell || t == ItemType.Potion; }

        private void Select(Entry entry)
        {
            Entity staged = Entity.Null;
            World w = World.DefaultGameObjectInjectionWorld;
            LevelMgr level = LevelMgr.Inst;
            PlayerMgr player = PlayerMgr.Inst;
            if (w == null || !w.IsCreated || !InRun(level, player) || !Allowed(entry.Kind)) return;
            var em = w.EntityManager;
            Vector3 orb;
            if (!NativeAnchor(em, player.PlayerPointIgnoreZ, out orb)) return;
            try
            {
                TryRemoveOffer();
                float ox = Mathf.Clamp(offsetX.Value, -3f, 3f);
                if (Mathf.Abs(ox) < .8f) ox = ox < 0f ? -.8f : .8f;
                Vector3 position = orb + new Vector3(ox, 0f, -.15f);
                int id = entry.Id;
                staged = QuickCreateSystem.Inst.CreateItem(level.CurrentRoomMapPos,
                    new ItemInfo(entry.Kind, id, 1), (float3)position, true, false);
                if (staged == Entity.Null || !em.Exists(staged) || !em.HasComponent<Item>(staged))
                    throw new InvalidOperationException("Native item factory did not return a shop item.");
                var item = em.GetComponentData<Item>(staged);
                item.priceFactor = 1f;
                item.onUpdatePrice = true;
                // This is a separately offered item, not a limited/free native shelf slot.
                item.isEndlessNormalStoreItem = GameMgr.InEndlessMode;
                item.isEndlessPickMoreFreeItem = false;
                em.SetComponentData(staged, item);
                offer = staged;
                offerWorld = w;
                offerRoom = level.CurrentRoomCtrller;
                offerRoomPos = level.CurrentRoomMapPos;
                offerKind = item.info.type;
                offerId = item.info.id;
                refreshStamp = Stamp(em);
                show = false;
                feedback = "已摆出：" + EntryName(entry) + "。靠近商品，用原交互键购买。";
                Logger.LogInfo("Native offer staged: " + offerKind + " #" + offerId);
            }
            catch (Exception ex)
            {
                if (staged != Entity.Null && staged != offer && em.Exists(staged)) em.DestroyEntity(staged);
                feedback = "未能摆出商品，未由本模组扣费。详见 BepInEx 日志。";
                Logger.LogWarning(ex.ToString());
            }
        }

        private static string EntryName(Entry e)
        { return string.IsNullOrWhiteSpace(e.Name) ? ("#" + e.Id) : e.Name; }

        private void OnGUI()
        {
            if (!nearby) return;
            var camera = Camera.main;
            if (camera == null) return;
            if (wideLabel == null)
            {
                wideLabel = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
                shopButton = new GUIStyle(GUI.skin.button) { fontSize = 16 };
                rowButton = new GUIStyle(GUI.skin.button) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
                searchBox = new GUIStyle(GUI.skin.textField) { fontSize = 14 };
                try
                {
                    var font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimSun" }, 16);
                    if (font != null && font.HasCharacter('商')) wideLabel.font = shopButton.font = rowButton.font = searchBox.font = font;
                }
                catch (Exception) { /* Native default remains usable on other locales. */ }
            }
            var screen = camera.WorldToScreenPoint(anchor + new Vector3(.9f, .7f, 0f));
            if (screen.z <= 0f || screen.x < 0f || screen.x > Screen.width ||
                screen.y < 0f || screen.y > Screen.height) return;
            var button = new Rect(Mathf.Clamp(screen.x + 12f, 12f, Screen.width - 144f),
                Mathf.Clamp(Screen.height - screen.y - 22f, 12f, Screen.height - 50f), 126f, 38f);
            if (GUI.Button(button, show ? "关闭选购" : "自定义商店", shopButton))
            {
                show = !show;
                if (show)
                {
                    try { RefreshCatalogue(); }
                    catch (Exception e) { Logger.LogWarning(e.ToString()); feedback = "加载货目失败，详见日志。"; }
                }
            }
            if (!show) return;
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            { show = false; Event.current.Use(); return; }
            float width = Mathf.Min(510f, Screen.width - 24f), height = Mathf.Min(590f, Screen.height - 24f);
            var window = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
            GUILayout.BeginArea(window, GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("自定义商店", wideLabel);
            if (GUILayout.Button("关闭", GUILayout.Width(76))) show = false;
            GUILayout.EndHorizontal();
            GUILayout.Label("点选商品只会摆上货位；靠近后再按游戏交互键。价格以货位显示为准。", wideLabel);
            GUILayout.BeginHorizontal();
            Tab(ItemType.Wand, "法杖"); Tab(ItemType.Spell, "法术"); Tab(ItemType.Potion, "药水");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索", GUILayout.Width(48));
            search = GUILayout.TextField(search, 80, searchBox);
            GUILayout.EndHorizontal();
            scroll = GUILayout.BeginScrollView(scroll);
            Entry? selected = null;
            int count = 0;
            string term = search.Trim();
            foreach (var e in entries)
            {
                if (e.Kind != activeKind) continue;
                string name = EntryName(e);
                if (term.Length > 0 && name.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                    !e.Id.ToString().Contains(term)) continue;
                count++;
                if (GUILayout.Button(name + "  (#" + e.Id + ")", rowButton, GUILayout.Height(28)))
                    selected = e;
            }
            if (count == 0) GUILayout.Label("没有匹配的商品。", wideLabel);
            GUILayout.EndScrollView();
            if (!string.IsNullOrEmpty(feedback)) GUILayout.Label(feedback, wideLabel);
            GUILayout.EndArea();
            if (selected.HasValue) Select(selected.Value);
        }

        private void Tab(ItemType type, string label)
        {
            if (GUILayout.Button((activeKind == type ? "● " : "") + label, GUILayout.Height(30)) && activeKind != type)
            { activeKind = type; scroll = Vector2.zero; }
        }

        private void OnDestroy()
        {
            try { TryRemoveOffer(); }
            catch (Exception ex) { Logger.LogWarning("Offer cleanup: " + ex.Message); }
        }
    }
}

