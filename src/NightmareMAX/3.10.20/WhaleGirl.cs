using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EnchantingCoinDrop
{
    /// <summary>
    /// 营地训练场(木桩区)的鲸鱼娘 NPC。
    /// 营地形象:deepseek-chan-meme-pack 的 Q 版表情包,随机循环切换;
    /// 对话立绘:dsh-whale-galgame 的鲸鱼娘立绘(均为开源素材,见 README 出处)。
    /// 走近后按E(交互键)对话,对话结束打开原版研究界面。
    /// </summary>
    public class WhaleGirl : MonoBehaviour
    {
        private static WhaleGirl instance;
        private static float nextSpawnTry;
        private static Sprite portraitSprite;
        private static List<Sprite> campFrames;
        private static int loadFailures;
        // 场景缓存: TickSpawn 每帧都会被调, 如果每帧都 SceneManager.GetActiveScene().name,
        // 那个 name 是原生调用+字符串分配 —— 每帧一个新字符串, 长局 GC 压力会造成周期性掉帧。
        // 改成只在 sceneLoaded 事件里更新一次这个标记, 每帧只读一个 bool。
        private static bool _inCamp;

        private SpriteRenderer sr;
        private SpriteRenderer promptSr;
        private BoxCollider2D clickCollider;
        private Vector3 basePos;
        private bool armed = true;
        private bool dialogPlaying;
        private int frameIndex;
        private bool dragging;
        private float dragMoved;
        private Vector3 grabOffset;
        private Camera cam; // Camera.main 有查询成本, 缓存到实例上(实例只在营地存在)

        /// <summary>对话肖像用 galgame 立绘。</summary>
        internal static Sprite PortraitSprite => (portraitSprite != null) ? portraitSprite
            : ((campFrames != null && campFrames.Count > 0) ? campFrames[0] : null);

        /// <summary>由插件的 sceneLoaded 事件调用, 替代每帧查询场景名。</summary>
        internal static void OnSceneChanged(string sceneName)
        {
            _inCamp = (sceneName == "Camp");
        }

        public static void TickSpawn()
        {
            if (!_inCamp)
            {
                if (instance != null)
                {
                    Destroy(instance.gameObject);
                    instance = null;
                }
                return;
            }
            if (instance == null && Time.time >= nextSpawnTry)
            {
                nextSpawnTry = Time.time + 3f;
                if (campFrames == null && loadFailures >= 3)
                {
                    return; // 连续失败则放弃,避免刷日志
                }
                TrySpawn();
            }
        }

        private static void TrySpawn()
        {
            // 首选训练场(木桩/稻草人区)中间;找不到则退回老头旁边
            Transform anchor = null;
            string where = "训练场";
            if (CampMgr.Inst != null && CampMgr.Inst.tsf_ScarecrowParent != null)
            {
                anchor = CampMgr.Inst.tsf_ScarecrowParent;
            }
            else
            {
                NPC3 oldMan = Object.FindAnyObjectByType<NPC3>();
                if (oldMan != null)
                {
                    anchor = oldMan.transform;
                    where = "老头旁边(未找到训练场锚点)";
                }
            }
            if (anchor == null)
            {
                return;
            }
            WhaleMod.MigrateOldUnlocks();

            if (campFrames == null && !LoadSprites())
            {
                loadFailures++;
                return;
            }
            if (campFrames == null || campFrames.Count == 0)
            {
                return;
            }

            GameObject go = new GameObject("WhaleGirlModNpc");
            instance = go.AddComponent<WhaleGirl>();
            instance.Build(anchor, where);
        }

        /// <summary>加载内嵌 PNG(反射调用 ImageConversion.LoadImage,规避 net472 的 Span 重载问题)。</summary>
        private static bool LoadSprites()
        {
            try
            {
                System.Type imageConversion = System.Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule");
                MethodInfo loadImage = (imageConversion != null)
                    ? imageConversion.GetMethod("LoadImage", new System.Type[2] { typeof(Texture2D), typeof(byte[]) })
                    : null;
                if (loadImage == null)
                {
                    EnchantingCoinPlugin.Log.LogWarning("ImageConversion.LoadImage 不可用,贴图无法加载");
                    return false;
                }

                Assembly asm = typeof(WhaleGirl).Assembly;

                // 对话立绘(UI Image 用,ppu 无关紧要)
                byte[] portraitBytes = ReadResource(asm, "EnchantingCoinDrop.portrait.png");
                if (portraitBytes != null)
                {
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if ((bool)loadImage.Invoke(null, new object[2] { tex, portraitBytes }))
                    {
                        tex.wrapMode = TextureWrapMode.Clamp;
                        portraitSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    }
                }

                // 营地形象:表情包帧,高约2.4个世界单位
                campFrames = new List<Sprite>();
                for (int i = 0; i < 40; i++)
                {
                    byte[] bytes = ReadResource(asm, "EnchantingCoinDrop.meme" + i.ToString("00") + ".png");
                    if (bytes == null)
                    {
                        continue;
                    }
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if ((bool)loadImage.Invoke(null, new object[2] { tex, bytes }))
                    {
                        tex.wrapMode = TextureWrapMode.Clamp;
                        float ppu = tex.height / 2.4f;
                        campFrames.Add(Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu));
                    }
                }
                EnchantingCoinPlugin.Log.LogInfo("鲸鱼娘贴图已加载:表情包 " + campFrames.Count + " 帧"
                    + ((portraitSprite != null) ? ",立绘 1 张" : ",立绘缺失"));
                return campFrames.Count > 0;
            }
            catch (System.Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("鲸鱼娘贴图加载异常: " + e.Message);
                return false;
            }
        }

        private static byte[] ReadResource(Assembly asm, string name)
        {
            using (Stream stream = asm.GetManifestResourceStream(name))
            {
                if (stream == null)
                {
                    return null;
                }
                byte[] data = new byte[stream.Length];
                int read = 0;
                while (read < data.Length)
                {
                    int n = stream.Read(data, read, data.Length - read);
                    if (n <= 0)
                    {
                        break;
                    }
                    read += n;
                }
                return (read == data.Length) ? data : null;
            }
        }

        private void Build(Transform anchor, string where)
        {
            sr = gameObject.AddComponent<SpriteRenderer>();
            frameIndex = Random.Range(0, campFrames.Count);
            sr.sprite = campFrames[frameIndex];
            dragging = false;

            // 排序取主角渲染层并排在其下一层:巨大的表情包不会遮挡主角
            SpriteRenderer refSr = null;
            if (PlayerMgr.Inst != null && PlayerMgr.Inst.PlayerCtrller != null)
            {
                refSr = PlayerMgr.Inst.PlayerCtrller.GetComponentInChildren<SpriteRenderer>();
            }
            if (refSr == null)
            {
                refSr = anchor.GetComponentInChildren<SpriteRenderer>();
            }
            if (refSr != null)
            {
                sr.sortingLayerName = refSr.sortingLayerName;
                sr.sortingOrder = refSr.sortingOrder - 1;
            }

            float ox = (EnchantingCoinPlugin.WhaleOffsetX != null) ? EnchantingCoinPlugin.WhaleOffsetX.Value : 0f;
            float oy = (EnchantingCoinPlugin.WhaleOffsetY != null) ? EnchantingCoinPlugin.WhaleOffsetY.Value : 0f;
            float scale = (EnchantingCoinPlugin.WhaleScale != null) ? EnchantingCoinPlugin.WhaleScale.Value : 1f;
            transform.position = anchor.position + new Vector3(ox, oy, 0f);
            transform.localScale = Vector3.one * scale;
            basePos = transform.position;
            armed = true;

            // 拖动/点击判定用的触发碰撞体(不参与物理推挤)
            Bounds b = sr.sprite.bounds;
            clickCollider = gameObject.AddComponent<BoxCollider2D>();
            clickCollider.isTrigger = true;
            clickCollider.size = b.size;
            clickCollider.offset = b.center;

            // 头顶"按E"提示气泡(纯贴图,玩家靠近时显示并脉动)
            GameObject promptGo = new GameObject("InteractPrompt");
            promptGo.transform.SetParent(transform, false);
            promptGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            promptSr = promptGo.AddComponent<SpriteRenderer>();
            promptSr.sprite = BuildEBubbleSprite();
            promptSr.sortingLayerName = sr.sortingLayerName;
            promptSr.sortingOrder = sr.sortingOrder + 3;
            promptSr.gameObject.SetActive(false);

            EnchantingCoinPlugin.Log.LogInfo("鲸鱼娘已出现在" + where + "~ (按E对话,点击换表情,可拖动)");
        }

        /// <summary>程序化画一个 20x20 的"E"提示气泡贴图(白色圆角气泡+蓝色E)。</summary>
        private static Sprite BuildEBubbleSprite()
        {
            int w = 20, h = 20;
            Color[] px = new Color[w * h];
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color border = NewColor(40, 46, 80);
            Color bubble = NewColor(245, 248, 255);
            Color letter = NewColor(77, 111, 232);
            int r = 5; // 圆角半径
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = clear;
                    int cx = Mathf.Min(x, w - 1 - x);
                    int cy = Mathf.Min(y, h - 1 - y);
                    bool inside = !(cx + cy < r - 1);
                    if (inside)
                    {
                        bool isEdge = cx + cy < r + 1;
                        c = isEdge ? border : bubble;
                        int lx = x - 7;
                        int ly = y - 6;
                        bool inE = lx >= 0 && lx < 6 && ly >= 0 && ly < 8;
                        if (inE && !isEdge)
                        {
                            bool bar = (ly == 0 || ly == 3 || ly == 7) && lx < 5;
                            bool stem = lx == 0;
                            if (bar || stem)
                            {
                                c = letter;
                            }
                        }
                    }
                    px[(h - 1 - y) * w + x] = c;
                }
            }
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 32f);
        }

        private static Color NewColor(int r, int g, int b)
        {
            return new Color32((byte)r, (byte)g, (byte)b, 255);
        }

        private void Update()
        {
            float t = Time.time;

            UpdateDragAndClick();

            transform.position = basePos + new Vector3(0f, 0.09f * Mathf.Sin(t * 2.1f), 0f);
            transform.rotation = Quaternion.Euler(0f, 0f, 2.2f * Mathf.Sin(t * 1.3f));
            float breath = 1f + 0.02f * Mathf.Sin(t * 2.6f);
            float scale = (EnchantingCoinPlugin.WhaleScale != null) ? EnchantingCoinPlugin.WhaleScale.Value : 1f;
            transform.localScale = new Vector3(breath * scale, (2f - breath) * scale, 1f);

            PlayerMgr player = PlayerMgr.Inst;
            if (player == null || player.PlayerCtrller == null)
            {
                return;
            }
            Vector3 pp = player.PlayerPoint;
            if (sr != null)
            {
                sr.flipX = pp.x > transform.position.x;
            }

            float scaleNow = (EnchantingCoinPlugin.WhaleScale != null) ? EnchantingCoinPlugin.WhaleScale.Value : 1f;
            float dist = Vector2.Distance(new Vector2(pp.x, pp.y), new Vector2(basePos.x, basePos.y));
            bool near = dist < 1.7f * scaleNow;
            if (promptSr != null)
            {
                promptSr.gameObject.SetActive(near && !dialogPlaying);
                if (promptSr.gameObject.activeSelf)
                {
                    float pulse = 1f + 0.12f * Mathf.Sin(t * 4.5f);
                    promptSr.transform.localScale = Vector3.one * pulse;
                }
            }
            if (near)
            {
                // 与原版一致:靠近后按交互键(E)才对话
                if (armed && !dialogPlaying && InteractPressed())
                {
                    armed = false;
                    dialogPlaying = true;
                    try
                    {
                        GameUISingletonMono<UIDialogueMgr>.Inst.HDShow(WhaleMod.DialogId, act_HDEvent: null, act_HDFinish: delegate
                        {
                            dialogPlaying = false;
                            StartCoroutine(OpenResearchAfterDialog());
                        });
                    }
                    catch (System.Exception e)
                    {
                        dialogPlaying = false;
                        EnchantingCoinPlugin.Log.LogWarning("鲸鱼娘对话异常: " + e.Message);
                    }
                }
            }
            else if (dist > 2.8f * scaleNow)
            {
                armed = true;
            }
        }

        /// <summary>鼠标交互:按住拖动换位置;原地单击换下一个随机表情。每次进营地重生成在中心。</summary>
        private void UpdateDragAndClick()
        {
            if (clickCollider == null || dialogPlaying)
            {
                dragging = false;
                return;
            }
            // Camera.main 底层带查找开销, 缓存复用; 丢失(场景切换/相机重建)时下一帧自动重找
            if (cam == null)
            {
                cam = Camera.main;
            }
            if (cam == null)
            {
                return;
            }
            Vector3 mp = Input.mousePosition;
            Vector3 wp = cam.ScreenToWorldPoint(mp);
            wp.z = basePos.z;

            if (!dragging && Input.GetMouseButtonDown(0) && clickCollider.OverlapPoint(wp))
            {
                dragging = true;
                dragMoved = 0f;
                grabOffset = basePos - wp;
            }
            if (dragging)
            {
                if (Input.GetMouseButton(0))
                {
                    Vector3 target = wp + grabOffset;
                    dragMoved += Vector3.Distance(target, basePos);
                    basePos = target;
                }
                else
                {
                    dragging = false;
                    if (dragMoved < 0.35f)
                    {
                        NextRandomFrame();
                    }
                }
            }
        }

        private void NextRandomFrame()
        {
            if (campFrames == null || campFrames.Count <= 1)
            {
                return;
            }
            int next = frameIndex;
            while (next == frameIndex)
            {
                next = Random.Range(0, campFrames.Count);
            }
            frameIndex = next;
            if (sr != null)
            {
                sr.sprite = campFrames[frameIndex];
                // 碰撞体随新表情的尺寸更新
                Bounds b = sr.sprite.bounds;
                clickCollider.size = b.size;
                clickCollider.offset = b.center;
            }
        }

        private static bool InteractPressed()
        {
            try
            {
                ControlMgr ctrl = ControlMgr.Inst;
                return ctrl != null && ctrl.inputActions != null
                    && ctrl.inputActions.Player.Interact.WasPressedThisFrame();
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        private IEnumerator OpenResearchAfterDialog()
        {
            // 等对话收尾动画结束再开研究界面,避免同帧输入冲突
            yield return new WaitForSeconds(0.45f);
            GameUISingletonMono<UIResearch>.ShowInit();
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }
    }
}
