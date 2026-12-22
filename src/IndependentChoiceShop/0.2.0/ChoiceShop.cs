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
    [BepInPlugin("jasper.magicraft.independentshop", "Independent Choice Shop", "0.2.0")]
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


        private readonly Dictionary<int, Sprite> spellIcons = new Dictionary<int, Sprite>();
        private readonly Dictionary<int, Texture> rawSpellIcons = new Dictionary<int, Texture>();
        private readonly HashSet<int> missingSpellIcons = new HashSet<int>();
        private readonly List<Entry> visibleSpells = new List<Entry>();
        private Entry? detailEntry;
        private string spellEffect = "";
        private string spellStats = "";
        private string spellExtra = "";
        private Vector2 detailScroll;
        private GUIStyle detailTitle;
        private GUIStyle spellBody;
        private GUIStyle smallLabel;
        private int iconLoadsFrame;
        private int lastIconFrame = -1;

        private void DrawSpellIcon(Rect rect, int id)
        {
            // Ask the same resource loader as the native spell gallery. Load only
            // visible rows over successive frames, not the entire catalogue at once.
            if (Event.current.type != EventType.Repaint) return;
            if (Time.frameCount != lastIconFrame)
            { lastIconFrame = Time.frameCount; iconLoadsFrame = 0; }
            Sprite icon;
            Texture raw;
            spellIcons.TryGetValue(id, out icon);
            rawSpellIcons.TryGetValue(id, out raw);
            if (icon == null && raw == null && !missingSpellIcons.Contains(id) && iconLoadsFrame < 4)
            {
                iconLoadsFrame++;
                try
                {
                    SpellConfig spell;
                    if (SpellConfig.dic != null && SpellConfig.dic.TryGetValue(id, out spell) && spell != null)
                    {
                        string path = spell.GetIconPath();
                        // Native item display loads the Texture variant; the gallery loads the Sprite variant.
                        icon = ABResources.LoadAsset<Sprite>(path);
                        if (icon == null || (icon.packed && icon.packingRotation != SpritePackingRotation.None))
                            raw = ABResources.LoadAsset<Texture>(path);
                    }
                    if (raw != null) rawSpellIcons[id] = raw;
                    else if (icon != null) spellIcons[id] = icon;
                    else missingSpellIcons.Add(id);
                }
                catch (Exception ex)
                {
                    missingSpellIcons.Add(id);
                    Logger.LogWarning("Spell icon #" + id + ": " + ex.Message);
                }
            }
            if (raw != null)
            {
                GUI.DrawTexture(rect, raw, ScaleMode.ScaleToFit, true);
                return;
            }
            if (icon != null && icon.texture != null &&
                (!icon.packed || icon.packingRotation == SpritePackingRotation.None))
            {
                var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(icon);
                Rect source = new Rect(uv.x, uv.y, uv.z - uv.x, uv.w - uv.y);
                if (source.width > 0f && source.height > 0f)
                {
                    float aspect = (source.width * icon.texture.width) / (source.height * icon.texture.height);
                    if (aspect > 1f) { float h = rect.width / aspect; rect.y += (rect.height - h) * .5f; rect.height = h; }
                    else { float w = rect.height * aspect; rect.x += (rect.width - w) * .5f; rect.width = w; }
                    GUI.DrawTextureWithTexCoords(rect, icon.texture, source, true);
                    return;
                }
            }
            GUI.Box(rect, GUIContent.none);
            if (missingSpellIcons.Contains(id) || icon != null) GUI.Label(rect, "—", smallLabel);
        }

        private static string ReadableGameText(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            // The game's panel uses TextMeshPro. Remove only recognized presentation
            // markup that IMGUI cannot format, preserve values, symbols and line breaks.
            return System.Text.RegularExpressions.Regex.Replace(
                s.Replace("\\n", "\n").Replace("<br>", "\n").Replace("<br/>", "\n").Replace("<br />", "\n"),
                @"</?(?:color|size|b|i|u|s|link|indent|line-height|line-indent|margin|space|noparse|nobr|align|voffset|font|style|alpha|mark|sub|sup|cspace|mspace|pos|width)(?:\s[^>]*|=[^>]*)?>",
                "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
        }

        private void OpenSpellDetails(Entry entry)
        {
            detailEntry = entry;
            detailScroll = Vector2.zero;
            spellEffect = spellStats = spellExtra = "";
            if (SpellConfig.dic == null || !SpellConfig.dic.TryGetValue(entry.Id, out var spell) || spell == null)
                return;
            // Same base-description and stat formatters used by UIInfoSpell for a spell
            // viewed on its own; no equipped wand modifiers or guessed effect text.
            try { spellEffect = ReadableGameText(spell.GetDes(1d, TextMgr.str_DescPrefixSquareSpace, GameConst.colorSpellDes, TextMgr.str_DescPrefixSquareSpace)); }
            catch (Exception ex) { Logger.LogWarning("Spell effect #" + entry.Id + ": " + ex.Message); }
            try { spellStats = ReadableGameText(spell.GetInfo(1d, TextMgr.str_DescPrefixSquareSpace, true)); }
            catch (Exception ex) { Logger.LogWarning("Spell stats #" + entry.Id + ": " + ex.Message); }
            try { spellExtra = ReadableGameText(new SlotData(entry.Id).GetAdditionalInfo(null, null)); }
            catch (Exception ex) { Logger.LogWarning("Spell extra #" + entry.Id + ": " + ex.Message); }
        }

        private Entry? DrawSpellCatalogue(string term, float width, float height)
        {
            visibleSpells.Clear();
            foreach (var entry in entries)
                if (entry.Kind == ItemType.Spell && (term.Length == 0 ||
                    EntryName(entry).IndexOf(term, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                    entry.Id.ToString().Contains(term)))
                    visibleSpells.Add(entry);
            if (visibleSpells.Count == 0)
            {
                GUILayout.Label("没有匹配的法术。", wideLabel);
                return null;
            }
            const float rowH = 54f;
            var viewport = GUILayoutUtility.GetRect(width - 16f, Mathf.Max(48f, height - 188f),
                GUILayout.ExpandWidth(true));
            float innerWidth = Mathf.Max(1f, viewport.width - 18f);
            float totalHeight = visibleSpells.Count * rowH;
            scroll.y = Mathf.Clamp(scroll.y, 0f, Mathf.Max(0f, totalHeight - viewport.height));
            scroll = GUI.BeginScrollView(viewport, scroll,
                new Rect(0f, 0f, innerWidth, totalHeight), false, true);
            Entry? selected = null, inspect = null;
            int first = Mathf.Max(0, Mathf.FloorToInt(scroll.y / rowH));
            int end = Mathf.Min(visibleSpells.Count, Mathf.CeilToInt((scroll.y + viewport.height) / rowH));
            Event current = Event.current;
            for (int i = 0; i < visibleSpells.Count; i++)
            {
                Entry entry = visibleSpells[i];
                var row = new Rect(1f, i * rowH + 1f, Mathf.Max(1f, innerWidth - 2f), rowH - 3f);
                bool inView = i >= first && i < end;
                // Reserve the same button IDs on every event (including change of view);
                // skip offscreen drawing with the scroll view's GUI clip.
                if (inView && current.type == EventType.MouseDown && current.button == 1 &&
                    row.Contains(current.mousePosition) &&
                    current.mousePosition.y >= scroll.y && current.mousePosition.y < scroll.y + viewport.height)
                {
                    inspect = entry;
                    current.Use();
                }
                if (GUI.Button(row, GUIContent.none, rowButton)) selected = entry;
                if (!inView || current.type != EventType.Repaint) continue;
                DrawSpellIcon(new Rect(row.x + 8f, row.y + 5f, 41f, 41f), entry.Id);
                GUI.Label(new Rect(row.x + 59f, row.y + 4f, row.width - 66f, 24f),
                    EntryName(entry), spellBody);
                GUI.Label(new Rect(row.x + 59f, row.y + 27f, row.width - 66f, 19f),
                    "#" + entry.Id + " · 右键看效果", smallLabel);
            }
            GUI.EndScrollView();
            if (inspect.HasValue) { OpenSpellDetails(inspect.Value); return null; }
            return selected;
        }

        private void DrawSpellDetails()
        {
            var entry = detailEntry.Value;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("‹ 返回商品", shopButton, GUILayout.Width(112), GUILayout.Height(32)))
                detailEntry = null;
            GUILayout.FlexibleSpace();
            GUILayout.Label("法术详情 · 仅预览", smallLabel);
            GUILayout.EndHorizontal();
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            DrawSpellIcon(GUILayoutUtility.GetRect(64f, 64f, GUILayout.Width(64f)), entry.Id);
            GUILayout.BeginVertical();
            GUILayout.Label(EntryName(entry), detailTitle);
            SpellConfig spell;
            if (SpellConfig.dic != null && SpellConfig.dic.TryGetValue(entry.Id, out spell) && spell != null)
                GUILayout.Label("#" + entry.Id + " · 等级 " + spell.level, smallLabel);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            detailScroll = GUILayout.BeginScrollView(detailScroll);
            GUILayout.Label("效果", detailTitle);
            GUILayout.Label(string.IsNullOrWhiteSpace(spellEffect) && string.IsNullOrWhiteSpace(spellExtra)
                ? "游戏资料未提供单独的效果文字。" : (string.IsNullOrWhiteSpace(spellEffect) ? spellExtra : spellEffect), spellBody);
            if (!string.IsNullOrWhiteSpace(spellEffect) && !string.IsNullOrWhiteSpace(spellExtra))
                GUILayout.Label(spellExtra, spellBody);
            if (!string.IsNullOrWhiteSpace(spellStats))
            {
                GUILayout.Space(12f);
                GUILayout.Label("原版基础属性", detailTitle);
                GUILayout.Label(spellStats, spellBody);
            }
            GUILayout.EndScrollView();
        }

        private void Awake()
        {
            enabledShop = Config.Bind("Shop", "Enabled", true, "Show the choice shop beside a normal or endless refresh orb.");
            interactDistance = Config.Bind("Shop", "InteractDistance", 5f, "Distance from the native refresh orb.");
            offsetX = Config.Bind("Shop", "OfferOffsetX", 1.6f, "Place the selected item beside the orb; negative moves it left.");
            Logger.LogInfo("Independent Choice Shop 0.2.0 loaded; no changes to other plugins, currency or ranking logic.");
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
            entries.Clear(); spellIcons.Clear(); rawSpellIcons.Clear(); missingSpellIcons.Clear(); detailEntry = null;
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
                detailTitle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, wordWrap = true };
                spellBody = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, richText = false };
                smallLabel = new GUIStyle(GUI.skin.label) { fontSize = 13 };
                try
                {
                    var font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimSun" }, 16);
                    if (font != null && font.HasCharacter('商')) wideLabel.font = shopButton.font = rowButton.font = searchBox.font = detailTitle.font = spellBody.font = smallLabel.font = font;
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
            { if (detailEntry.HasValue) detailEntry = null; else show = false; Event.current.Use(); GUIUtility.ExitGUI(); return; }
            float width = Mathf.Min(570f, Screen.width - 24f), height = Mathf.Min(590f, Screen.height - 24f);
            var window = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
            GUILayout.BeginArea(window, GUI.skin.box);
            if (detailEntry.HasValue)
            {
                DrawSpellDetails();
                GUILayout.EndArea();
                if (!detailEntry.HasValue) GUIUtility.ExitGUI();
                return;
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("自定义商店", wideLabel);
            if (GUILayout.Button("关闭", GUILayout.Width(76))) show = false;
            GUILayout.EndHorizontal();
            GUILayout.Label("点选商品只会摆上货位；靠近后再按游戏交互键。价格以货位显示为准。", wideLabel);
            GUILayout.BeginHorizontal();
            Tab(ItemType.Wand, "法杖"); Tab(ItemType.Spell, "法术"); Tab(ItemType.Potion, "药水");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索", wideLabel, GUILayout.Width(48));
            search = GUILayout.TextField(search, 80, searchBox);
            GUILayout.EndHorizontal();
            if (activeKind == ItemType.Spell)
            {
                GUILayout.Label("左键选商品摆上货位，右键看原版效果，不会购买。", smallLabel);
                Entry? spellSelected = DrawSpellCatalogue(search.Trim(), width, height);
                if (!string.IsNullOrEmpty(feedback)) GUILayout.Label(feedback, wideLabel);
                GUILayout.EndArea();
                if (detailEntry.HasValue) GUIUtility.ExitGUI();
                if (spellSelected.HasValue) Select(spellSelected.Value);
                return;
            }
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

