using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 炉门前的选择：重燃，或者开门。两幅版画各占半边屏幕，选中的那幅铺满全屏，主角说完三句话，再进收场画面。
    /// </summary>
    public class Ending : MonoBehaviour
    {
        public enum Way { None, Fire, Door }

        public static Ending Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.gameObject.activeSelf;
        /// <summary>首领刚倒下、还没轮到选择的这几秒，主角不会再受伤。</summary>
        public static bool Pending { get; private set; }
        /// <summary>这一趟选了哪条路。</summary>
        public static Way Picked { get; private set; }
        /// <summary>测试用：不停下来问，直接选。</summary>
        public static Way Auto;

        private static readonly Dictionary<int, (string[] Fire, string[] Door)> Words = new Dictionary<int, (string[], string[])>
        {
            [0] = (new[] { "火起来了。圣所的灯，一盏一盏亮了。", "门那头，敲打声停了一下。三轻，一重。", "师父，你再等等。我还会来。" },
                   new[] { "那年你叫我松手，我松了。", "今天换我来拉。……手给我，师父。", "火灭了就灭了。炉子，咱们再砌一座。" }),
            [1] = (new[] { "星图说，点燃它需要的数字，是全部。", "我把图撕了。可我还是点了火。", "今晚的星星很亮。亮得我不敢抬头。" },
                   new[] { "我算过，没有另一种算法。", "原来是我看错了题目。要算的不是火，是人。", "三千六百一十二。天上的，地上的，都对上了。" }),
            [2] = (new[] { "封炉那晚的最后一曲，是我弹的。", "今天我又弹了一遍，一个音都没错。", "没人鼓掌。也好。睡着的人，别吵醒。" },
                   new[] { "那支曲子，我一直少弹一个音。", "那个音是：开门。", "来，都跟着我唱。跑调也不要紧。" }),
            [4] = (new[] { "体温回来了。整座圣所，都回暖了。", "可我的病人，还在里面说梦话。", "我把药放在门口。醒了，记得喝。" },
                   new[] { "别怕，慢慢走。外面有点冷。", "一个一个来，我都记得你们的名字。", "……欢迎回来。今天的药，是甜的。" }),
            [5] = (new[] { "守门指令：不许出来。执行完毕。", "请求更改指令。……无人应答。", "本机将继续浇花。直到有人应答为止。" },
                   new[] { "守门指令：不许出来。", "本机拒绝执行。", "门已打开。请慢走，小心台阶。不要踩到花。" })
        };

        private class Half
        {
            public Way Way;
            public string Key;
            public Vector2 Focus;
            public Color Tone;
            public RectTransform Rt, Words;
            public LivingPortrait Scene;
            public Image Shade;
            public CanvasGroup Group;
            public Text Name;
            public GameObject Row;
            public readonly List<Image> Faces = new List<Image>();
            public float On;
        }

        private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
        private static readonly Color Cream = new Color(0.98f, 0.94f, 0.86f), Ink = new Color(0.075f, 0.055f, 0.105f, 1f);
        private const float Settle = 1.1f; // 刚打完还在点鼠标，先不收输入

        private readonly Half[] _half = new Half[2];
        private RectTransform _rt, _blade, _caption;
        private CanvasGroup _group, _captionGroup, _hintGroup;
        private Image _cover, _face, _faceTrim, _edge;
        private Text _say, _hint, _next;
        private float _age, _split = 0.5f, _open, _shut;
        private int _sel = -1, _chosen = -1;
        private bool _step, _skip;
        private Vector3 _mouse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; Pending = false; Picked = Way.None; Auto = Way.None; }

        public static void Forget() { Pending = false; Picked = Way.None; }

        public static void Create(Transform canvas)
        {
            RectTransform rt = CrucibleUIBuilder.StretchRect("Ending", canvas);
            Instance = rt.gameObject.AddComponent<Ending>();
            Instance.Build(rt);
            rt.gameObject.SetActive(false);
        }

        private void Build(RectTransform rt)
        {
            _rt = rt;
            _group = rt.gameObject.AddComponent<CanvasGroup>();
            rt.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.03f, 0.07f, 1f);
            _half[0] = new Half { Way = Way.Fire, Key = "end_fire", Focus = new Vector2(960f, 540f), Tone = new Color(0.98f, 0.62f, 0.20f) };
            _half[1] = new Half { Way = Way.Door, Key = "end_door", Focus = new Vector2(905f, 540f), Tone = new Color(0.52f, 0.78f, 0.92f) };
            foreach (Half h in _half)
            {
                h.Rt = CrucibleUIBuilder.StretchRect(h.Key, rt);
                h.Scene = LivingPortrait.Create(h.Rt);
            }

            // 版画各自是独立画布，压在上面的东西也要独立一层
            RectTransform front = CrucibleUIBuilder.StretchRect("Front", rt);
            front.gameObject.AddComponent<Canvas>();
            Sprite slash = Resources.Load<Sprite>("UI/boss_slash");
            foreach (Half h in _half)
            {
                h.Shade = CrucibleUIBuilder.StretchRect("Shade", front).gameObject.AddComponent<Image>();
                h.Shade.raycastTarget = false;
            }
            _blade = CrucibleUIBuilder.CreateRect("Blade", front, Mid, Mid, Mid, Vector2.zero, new Vector2(18f, 1400f));
            Plain("Ink", _blade, Vector2.zero, new Vector2(18f, 1400f), Ink);
            Plain("A", _blade, new Vector2(-11f, 0f), new Vector2(4f, 1400f), _half[0].Tone);
            Plain("B", _blade, new Vector2(11f, 0f), new Vector2(4f, 1400f), _half[1].Tone);

            for (int i = 0; i < 2; i++)
            {
                Half h = _half[i];
                h.Words = CrucibleUIBuilder.CreateRect("Words", front, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Mid, new Vector2(0f, 200f), new Vector2(760f, 330f));
                h.Group = h.Words.gameObject.AddComponent<CanvasGroup>();
                Image back = CrucibleUIBuilder.CreateSpriteIcon("SlashColor", h.Words, slash, Mid, Mid, Mid, new Vector2(10f, 64f), new Vector2(700f, 206f), false);
                back.color = h.Tone;
                Image ink = CrucibleUIBuilder.CreateSpriteIcon("SlashInk", h.Words, slash, Mid, Mid, Mid, new Vector2(0f, 74f), new Vector2(690f, 194f), false);
                ink.color = Ink;
                h.Name = CrucibleUIBuilder.CreateText("Name", h.Words, i == 0 ? "重燃" : "开门", 104, Cream, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(-8f, 78f), new Vector2(600f, 140f));
                h.Name.font = CrucibleUIBuilder.GetTitleFont();
                h.Name.lineSpacing = 1f;
                Plain("LineBack", h.Words, new Vector2(0f, -40f), new Vector2(620f, 74f), Ink);
                CrucibleUIBuilder.CreateText("Line", h.Words, i == 0 ? "圣所的灯还亮着，他们接着睡" : "火会灭，他们能回家", 32, Cream, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(0f, -46f), new Vector2(620f, 58f));
                // 哪几位主角走过这条路；一位都没有就不显示
                RectTransform row = CrucibleUIBuilder.CreateRect("Row", h.Words, Mid, Mid, Mid, new Vector2(0f, -122f), new Vector2(460f, 92f));
                h.Row = row.gameObject;
                Plain("RowBack", row, new Vector2(0f, 2f), new Vector2(446f, 92f), Ink);
                for (int k = 0; k < HeroRoster.Kits.Count; k++)
                {
                    Vector2 at = new Vector2((k - (HeroRoster.Kits.Count - 1) * 0.5f) * 84f, 0f);
                    Plain("Trim", row, at, new Vector2(72f, 72f), new Color(0.30f, 0.25f, 0.36f));
                    h.Faces.Add(CrucibleUIBuilder.CreateSpriteIcon("Face", row, null, Mid, Mid, Mid, at, new Vector2(64f, 64f)));
                }
            }

            RectTransform hint = CrucibleUIBuilder.CreateRect("Hint", front, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Mid, new Vector2(0f, 30f), new Vector2(340f, 44f));
            Plain("Back", hint, Vector2.zero, new Vector2(340f, 44f), Ink);
            _hint = CrucibleUIBuilder.CreateText("Text", hint, "", 22, Cream, TextAnchor.MiddleCenter, FontStyle.Normal, Mid, Mid, Mid, Vector2.zero, new Vector2(340f, 32f));
            _hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            KeyText.Bind(_hint, "{0}", "A / D 选　　E 决定", "左摇杆 选　　A 决定", "左摇杆 选　　✕ 决定");

            _caption = CrucibleUIBuilder.CreateRect("Caption", front, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000f, 128f));
            _captionGroup = _caption.gameObject.AddComponent<CanvasGroup>();
            Plain("Back", _caption, Vector2.zero, new Vector2(4000f, 128f), Ink);
            _edge = Plain("Edge", _caption, new Vector2(0f, 63f), new Vector2(4000f, 4f), Cream);
            _faceTrim = Plain("Trim", _caption, new Vector2(-600f, -2f), new Vector2(110f, 110f), Cream);
            _face = CrucibleUIBuilder.CreateSpriteIcon("Face", _caption, null, Mid, Mid, Mid, new Vector2(-600f, -2f), new Vector2(102f, 102f));
            _say = CrucibleUIBuilder.CreateText("Say", _caption, "", 42, Cream, TextAnchor.MiddleLeft, FontStyle.Bold, Mid, Mid, Mid, new Vector2(90f, -2f), new Vector2(1240f, 110f));
            _next = CrucibleUIBuilder.CreateText("Next", _caption, "▼", 26, Cream, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(690f, -36f), new Vector2(50f, 40f));

            _cover = CrucibleUIBuilder.StretchRect("Cover", front).gameObject.AddComponent<Image>();
            _cover.raycastTarget = false;
        }

        private static Image Plain(string name, Transform parent, Vector2 at, Vector2 size, Color c)
        {
            var img = CrucibleUIBuilder.CreateRect(name, parent, Mid, Mid, Mid, at, size).gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        // ------------------------------------------------------------ 什么时候出现
        /// <summary>最后的首领倒下了。等尘埃落定，再把选择摆到面前。</summary>
        public static void Begin()
        {
            if (Pending || Picked != Way.None) return;
            if (Instance == null || GameHUD.Instance == null) { GameManager.Instance?.TriggerCampaignVictory(); return; }
            Pending = true;
            ProjectileManager.Instance?.ClearAllProjectiles();
            GameHUD.Instance.StartCoroutine(Approach());
        }

        private static IEnumerator Approach()
        {
            GameManager gm = GameManager.Instance;
            for (float t = 0f; t < 2.4f && Pending;)
            {
                if (!gm.IsPaused && !GameHUD.MenuOpen && !GameHUD.Instance.IsDialogueOpen && !GameHUD.Instance.ShowCodexOverlay) t += GameFeel.RealDt;
                yield return null;
            }
            if (!Pending || !gm.IsInRun) { Pending = false; yield break; } // 中途放弃了
            if (Auto != Way.None) { Picked = Auto; Pending = false; gm.TriggerCampaignVictory(); yield break; }
            Instance.Open();
        }

        public void Open()
        {
            GameManager.Instance.IsPaused = true;
            gameObject.SetActive(true);
            _age = _open = _shut = 0f;
            _sel = _chosen = -1;
            _split = 0.5f;
            _step = _skip = false;
            _mouse = Input.mousePosition;
            _captionGroup.alpha = 0f;
            _cover.color = Color.black;
            foreach (Half h in _half)
            {
                h.On = 0f;
                bool any = false;
                h.Scene.Show(h.Key);
                h.Scene.Replay();
                for (int k = 0; k < h.Faces.Count; k++)
                {
                    int id = HeroRoster.Kits[k].ClassId;
                    bool seen = Seen(id, h.Way);
                    any |= seen;
                    h.Faces[k].sprite = HeroArt.Face(id);
                    h.Faces[k].color = seen ? Color.white : new Color(0.17f, 0.14f, 0.21f, 1f);
                }
                h.Row.SetActive(any);
            }
            ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.7f, 0.6f);
            Paint(0f);
        }

        public static bool Seen(int hero, Way way)
        {
            List<int> e = GameManager.Instance.SaveData.Endings;
            return hero >= 0 && hero < e.Count && (e[hero] & (1 << (int)way)) != 0;
        }

        /// <summary>凯旋时记下来：谁走过哪条路，圣所现在是什么样子。</summary>
        public static void Record(GameManager gm)
        {
            if (Picked == Way.None || gm.TestRun) return;
            List<int> e = gm.SaveData.Endings;
            while (e.Count <= gm.SelectedClassIndex) e.Add(0);
            e[gm.SelectedClassIndex] |= 1 << (int)Picked;
            gm.SaveData.World = (int)Picked;
        }

        // ------------------------------------------------------------ 选
        private void Update()
        {
            float dt = Mathf.Min(GameFeel.RealDt, 0.05f);
            _age += dt;
            if (_chosen < 0) { if (_age > Settle) Navigate(); }
            else
            {
                if (Input.GetMouseButtonDown(0) || Keys.Down(KeyCode.E) || Keys.Down(KeyCode.Space) || Keys.Down(KeyCode.Return)) _step = true;
                if (Keys.Down(KeyCode.Escape)) { Keys.Eat(); _skip = true; }
            }
            if (gameObject.activeSelf) Paint(dt);
        }

        private void Navigate()
        {
            int before = _sel;
            bool moved = (Input.mousePosition - _mouse).sqrMagnitude > 1f, click = Input.GetMouseButtonDown(0);
            _mouse = Input.mousePosition;
            if ((moved || click) && !Keys.UsingPad) _sel = _mouse.x < Screen.width * _split ? 0 : 1;
            if (Keys.Down(KeyCode.LeftArrow) || Keys.Down(KeyCode.A)) _sel = 0;
            if (Keys.Down(KeyCode.RightArrow) || Keys.Down(KeyCode.D)) _sel = 1;
            if (_sel != before) ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.35f, _sel == 0 ? 0.9f : 1.3f);
            if (_sel < 0) return;
            if (click || Keys.Down(KeyCode.E) || Keys.Down(KeyCode.Return) || Keys.Down(KeyCode.KeypadEnter) || Keys.Down(KeyCode.Space)) Pick(_sel);
        }

        public void Pick(int i)
        {
            if (_chosen >= 0) return;
            Keys.Eat();
            _chosen = _sel = i;
            Picked = _half[i].Way;
            ProceduralAudioManager.Instance?.PlaySfx("crit_hit", 0.8f, i == 0 ? 0.55f : 0.9f);
            ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.7f, i == 0 ? 0.7f : 1.3f);
            StartCoroutine(Epilogue());
        }

        private IEnumerator Epilogue()
        {
            PlayerController p = PlayerController.Instance;
            int hero = p != null && p.ClassDef != null ? p.ClassDef.Id : 0;
            string[] lines = Words.TryGetValue(hero, out var w) ? (Picked == Way.Fire ? w.Fire : w.Door) : new string[0];
            _face.sprite = HeroArt.Face(hero);
            _faceTrim.color = _edge.color = _half[_chosen].Tone;
            _say.text = "";
            _next.enabled = false;
            yield return Hold(1.5f);
            for (float t = 0f; t < 0.3f; t += GameFeel.RealDt) { _captionGroup.alpha = 1f; _caption.anchoredPosition = new Vector2(0f, -128f * Mathf.Pow(1f - t / 0.3f, 3f)); yield return null; }
            _captionGroup.alpha = 1f;
            _caption.anchoredPosition = Vector2.zero;
            foreach (string line in lines)
            {
                if (_skip) break;
                _step = false;
                _next.enabled = false;
                for (float shown = 0f; shown < line.Length && !_step && !_skip; shown += GameFeel.RealDt * 15f) { _say.text = line.Substring(0, Mathf.Min(line.Length, (int)shown + 1)); yield return null; }
                _say.text = line;
                _step = false;
                float wait = 2.6f + line.Length * 0.07f;
                for (float t = 0f; t < wait && !_step && !_skip; t += GameFeel.RealDt) { _next.enabled = t > 0.4f && Mathf.Repeat(t, 0.9f) < 0.6f; yield return null; }
            }
            _next.enabled = false;
            for (float t = 0f; t < 0.25f; t += GameFeel.RealDt) { _caption.anchoredPosition = new Vector2(0f, -132f * t / 0.25f); yield return null; }
            _captionGroup.alpha = 0f;
            _step = false;
            yield return Hold(_skip ? 0f : 1.6f); // 最后让画面自己待一会儿
            for (float t = 0f; t < 0.6f; t += GameFeel.RealDt) { _shut = t / 0.6f; yield return null; }
            Close();
        }

        private IEnumerator Hold(float seconds)
        {
            for (float t = 0f; t < seconds && !_step && !_skip; t += GameFeel.RealDt) yield return null;
        }

        private void Close()
        {
            GameManager gm = GameManager.Instance;
            Pending = false;
            SlashMenu.ClosedFrame = Time.frameCount;
            Keys.Eat();
            gm.IsPaused = false;
            gm.TriggerCampaignVictory();
            gameObject.SetActive(false);
        }

        // ------------------------------------------------------------ 画
        private void Paint(float dt)
        {
            float want = _chosen == 0 ? 1.02f : _chosen == 1 ? -0.02f : _sel == 0 ? 0.585f : _sel == 1 ? 0.415f : 0.5f;
            _split = Mathf.Lerp(_split, want, 1f - Mathf.Exp(-dt * (_chosen >= 0 ? 4.6f : 9f)));
            if (_chosen >= 0) _open += dt;
            float full = _chosen >= 0 ? Mathf.SmoothStep(0f, 1f, _open / 1.1f) : 0f;
            float w = Mathf.Max(1f, _rt.rect.width), h = Mathf.Max(1f, _rt.rect.height), cover = Mathf.Max(w / 1920f, h / 1080f) * 1.05f;
            Vector2 look = GameHUD.PointerLook();
            _group.alpha = 1f;
            _cover.color = new Color(0f, 0f, 0f, Mathf.Max(_shut, 1f - Mathf.Clamp01(_age / 0.7f)));

            for (int i = 0; i < 2; i++)
            {
                Half x = _half[i];
                bool me = i == _sel;
                x.On = Mathf.MoveTowards(x.On, me ? 1f : 0f, dt * 5f);
                float a = i == 0 ? 0f : Mathf.Clamp01(_split), b = i == 0 ? Mathf.Clamp01(_split) : 1f, on = Mathf.SmoothStep(0f, 1f, x.On);
                x.Rt.anchorMin = x.Shade.rectTransform.anchorMin = new Vector2(a, 0f);
                x.Rt.anchorMax = x.Shade.rectTransform.anchorMax = new Vector2(b, 1f);
                bool live = b - a > 0.004f;
                if (x.Scene.gameObject.activeSelf != live) x.Scene.gameObject.SetActive(live);
                x.Scene.Look = look;
                // 重燃慢慢推向那些睡着的脸；开门慢慢拉远，让人都走进画面
                float drift = i == 0 ? 1f + 0.16f * Mathf.SmoothStep(0f, 1f, _open / 16f) : 1.13f - 0.13f * Mathf.SmoothStep(0f, 1f, _open / 13f);
                x.Scene.Zoom = cover * (_chosen < 0 ? (i == 0 ? 1f : 1.13f) + 0.025f * on : drift);
                x.Scene.Focus = Vector2.Lerp(x.Focus, i == 0 ? new Vector2(960f, 540f + 66f * Mathf.SmoothStep(0f, 1f, _open / 16f)) : new Vector2(960f, 566f), full);
                x.Shade.color = new Color(0.03f, 0.02f, 0.05f, _sel < 0 ? 0.10f : 0.42f * (1f - on));
                x.Words.anchorMin = x.Words.anchorMax = new Vector2((a + b) * 0.5f, 0f);
                x.Words.localScale = Vector3.one * (0.94f + 0.08f * on);
                x.Name.color = _sel < 0 ? Cream : Color.Lerp(new Color(0.55f, 0.50f, 0.52f), Color.Lerp(x.Tone, Color.white, 0.35f), on);
                x.Group.alpha = _chosen >= 0 ? Mathf.Clamp01(1f - _open / 0.35f) : Mathf.Clamp01((_age - 0.55f) / 0.4f);
            }
            _blade.anchorMin = _blade.anchorMax = new Vector2(_split, 0.5f);
            _hintGroup.alpha = _chosen >= 0 ? 0f : Mathf.Clamp01((_age - Settle) / 0.3f);
        }
    }
}
