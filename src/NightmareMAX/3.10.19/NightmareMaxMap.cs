using System;
using System.IO;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EnchantingCoinDrop
{
    [HarmonyPatch]
    internal static class NightmareMaxMapPatch
    {
        private const string Art = "EnchantingCoinDrop.NightmareMaxMap.png";
        private static Sprite _map;
        private static bool _failed;
        private static Image _mapLayer;
        private static CanvasGroup _page;
        private static UIFade _fade;
        private static float _start, _fadeIn, _exit, _fadeOut, _exitAlpha;
        private static readonly Image[] Trail = new Image[25];
        private static readonly Vector2[] Stops = {
            new Vector2(.094f,.39f), new Vector2(.21f,.685f), new Vector2(.344f,.414f),
            new Vector2(.481f,.695f), new Vector2(.69f,.343f), new Vector2(.881f,.732f)
        };

        private static bool Selected => ExtraDifficulty.Tier == ExtraDifficulty.TierMax && ExtraDifficulty.IsModRun;

        private static Sprite Map()
        {
            if (_map != null || _failed) return _map;
            Texture2D tex = null;
            try
            {
                using (var stream = typeof(NightmareMaxMapPatch).Assembly.GetManifestResourceStream(Art))
                using (var reader = new BinaryReader(stream))
                {
                    var bytes = reader.ReadBytes(checked((int)stream.Length));
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    var load = typeof(ImageConversion).GetMethod("LoadImage",
                        new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) });
                    if (load == null || !(bool)load.Invoke(null, new object[] { tex, bytes, true }))
                        throw new InvalidDataException("卷轴贴图解码失败");
                    tex.wrapMode = TextureWrapMode.Clamp;
                    _map = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f),
                        100f, 0, SpriteMeshType.FullRect);
                    _map.name = "NightmareMaxMap";
                    EnchantingCoinPlugin.Log.LogInfo($"噩梦MAX 卷轴已加载 {tex.width}×{tex.height}");
                }
            }
            catch (Exception e)
            {
                if (tex != null) Object.Destroy(tex);
                _failed = true;
                EnchantingCoinPlugin.Log.LogWarning("噩梦MAX 使用原版地图 " + e.Message);
            }
            return _map;
        }

        // 两个入口分别用于难度选择和章节过场。原生节点、人物、按钮、走图动画保持不变。
        [HarmonyPostfix, HarmonyPatch(typeof(UIChapterThrough), "UpdateSelectedDifficulty")]
        private static void Select(UIChapterThrough __instance, DifficultyType ___selectedDifficulty)
            => ApplyMap(__instance, ___selectedDifficulty);

        [HarmonyPostfix, HarmonyPatch(typeof(UIChapterThrough), "UpdateBloodBG")]
        private static void Chapter(UIChapterThrough __instance, DifficultyType ___selectedDifficulty)
            => ApplyMap(__instance, ___selectedDifficulty);

        private static void ApplyMap(UIChapterThrough ui, DifficultyType difficulty)
        {
            try
            {
                var layer = ui.BGBlood;
                bool show = difficulty == DifficultyType.Nightmare3 && Selected;
                if (_mapLayer != null && (!show || layer != _mapLayer))
                {
                    if (_mapLayer.overrideSprite == _map) _mapLayer.overrideSprite = null;
                    _mapLayer = null;
                }
                if (!show || layer == null || Map() == null) return;
                _mapLayer = layer;
                layer.overrideSprite = _map;
            }
            catch (Exception e) { Warn(e); }
        }

        // 仅在营地确认出发时跟随原生淡入。不改动加载回调、存档或时间缩放。
        [HarmonyPostfix, HarmonyPatch(typeof(UIFade), "Show", typeof(float), typeof(Action))]
        private static void Begin(UIFade __instance, float __0, Action __1)
        {
            try
            {
                Close();
                if (!(__1?.Target is UIChapterThrough ui) || __1.Method.Name != "HideFinish" ||
                    !Selected || SceneManager.GetActiveScene().name != "Camp" || Map() == null) return;
                BuildPage(__instance, ui, __0);
            }
            catch (Exception e) { Close(); Warn(e); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(UIFade), "Hide", typeof(float), typeof(Action))]
        private static void End(UIFade __instance, float __0)
        {
            if (_page == null || _fade != __instance) return;
            if (__0 <= 0) { Close(); return; }
            _exit = Time.unscaledTime;
            _exitAlpha = _page.alpha;
            _fadeOut = Mathf.Min(.2f, __0);
        }

        private static void BuildPage(UIFade fade, UIChapterThrough ui, float seconds)
        {
            var parent = (RectTransform)fade.transform;
            var root = new GameObject("NightmareMaxLoading", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            _page = root.GetComponent<CanvasGroup>();
            _page.interactable = _page.blocksRaycasts = false;
            _page.alpha = 0;
            _fade = fade;
            var bg = root.GetComponent<Image>();
            bg.color = new Color32(19, 17, 29, 255);
            bg.raycastTarget = false;
            var rect = bg.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            var board = Part(rect, "Scroll", 1600, 900, 0, 0);
            float scale = Mathf.Min(parent.rect.width / 1600f, parent.rect.height / 900f);
            if (scale <= 0) { Close(); return; }
            board.localScale = Vector3.one * scale;
            Picture(board, "Map", _map, 1440, 720, 0, 0);
            if (ui.rtsf_BG2_Right != null)
            {
                foreach (var image in ui.rtsf_BG2_Right.GetComponentsInChildren<Image>(true))
                {
                    if (image.sprite == null || image.sprite.name != "UIChapterThrough_BG2") continue;
                    Picture(board, "Left", image.sprite, 198, 792, -720, 0);
                    Picture(board, "Right", image.sprite, 198, 792, 720, 0);
                    break;
                }
            }
            var font = ui.text_Nightmare3 != null ? ui.text_Nightmare3.font : null;
            if (font == null && ui.text_DifficultyDesc_P != null) font = ui.text_DifficultyDesc_P.font;
            if (font != null)
            {
                Label(board, font, "噩梦 <color=#FF8176>MAX</color>", 42, 405);
                Label(board, font, "打碎初始房间的草，拾取三件史诗遗物", 25, -404);
            }
            for (int i = 0; i < Trail.Length; i++)
            {
                int leg = i / 5;
                float t = (i % 5 + 1) / 6f;
                var at = Vector2.Lerp(Stops[leg], Stops[leg + 1], t);
                float arc = 26f * Mathf.Sin(t * Mathf.PI) * (leg % 2 == 0 ? 1 : -1);
                Trail[i] = Picture(board, "Waypoint", null, 7, 7, (at.x - .5f) * 1440, (at.y - .5f) * 720 + arc);
                Trail[i].rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            }
            if (ui.Portrait != null && ui.Portrait.sprite != null)
                Picture(board, "Traveler", ui.Portrait.sprite, 78, 78, -416, 174).preserveAspect = true;
            _start = Time.unscaledTime;
            _fadeIn = Mathf.Clamp(seconds * .6f, .01f, .24f);
            _fadeOut = 0;
            EnchantingCoinPlugin.Log.LogInfo("噩梦MAX 开战卷轴展开");
        }

        private static RectTransform Part(Transform parent, string name, float w, float h, float x, float y)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }

        private static Image Picture(Transform parent, string name, Sprite sprite, float w, float h, float x, float y)
        {
            var img = Part(parent, name, w, h, x, y).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        private static void Label(Transform parent, Font font, string text, int size, float y)
        {
            var label = Part(parent, "Label", 1250, 78, 0, y).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.supportRichText = true;
            label.color = new Color32(246, 220, 175, 255);
            label.raycastTarget = false;
            label.text = text;
        }

        internal static void Tick()
        {
            if (ReferenceEquals(_page, null)) return;
            try
            {
                float now = Time.unscaledTime;
                float age = now - _start;
                if (_page == null || _fade == null || !_fade.IsOpen || age > 20f ||
                    (_fadeOut > 0 && now - _exit >= _fadeOut))
                {
                    Close();
                    return;
                }
                _page.alpha = _fadeOut > 0 ? _exitAlpha * (1 - (now - _exit) / _fadeOut)
                    : Mathf.SmoothStep(0, 1, age / _fadeIn);
                for (int i = 0; i < Trail.Length; i++)
                {
                    float light = Mathf.Pow(Mathf.Max(0, Mathf.Cos(age * 4.6f - i * .25f)), 4);
                    Trail[i].color = Color.Lerp(new Color32(202, 140, 108, 185), new Color32(255, 228, 159, 255), light);
                }
            }
            catch (Exception e) { Close(); Warn(e); }
        }

        private static void Close()
        {
            var page = _page;
            _page = null;
            _fade = null;
            Array.Clear(Trail, 0, Trail.Length);
            if (page == null) return;
            page.gameObject.SetActive(false);
            Object.Destroy(page.gameObject);
        }

        private static void Warn(Exception e)
            => EnchantingCoinPlugin.Log.LogWarning("噩梦MAX 卷轴显示异常 " + e.Message);
    }
}
