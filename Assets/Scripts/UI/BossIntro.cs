using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>首领亮相：镜头推近，登场报名号，和主角对一句话，开打。点击看下一句，空格整段跳过。</summary>
    public class BossIntro : MonoBehaviour
    {
        public static BossIntro Instance { get; private set; }
        public static bool IsOpen { get; private set; }
        public static BossController Talker { get; private set; }
        public static bool HeroTalking { get; private set; }

        private const float BarH = 124f;

        private RectTransform _root, _top, _bottom, _plate, _slashBack, _slashFront;
        private Image _slashFrontImg;
        private CanvasGroup _plateGroup, _hintGroup;
        private Text _name, _title, _english, _line, _speaker;
        private string _full = "";
        private float _chars, _bars, _plateIn, _age;
        private bool _plateRight, _next, _skip, _barsWant, _plateWant;
        private Coroutine _run;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { IsOpen = false; Talker = null; HeroTalking = false; Instance = null; }

        public static void Create(Transform canvas)
        {
            RectTransform rt = CrucibleUIBuilder.StretchRect("BossIntro", canvas);
            Instance = rt.gameObject.AddComponent<BossIntro>();
            Instance.Build(rt);
        }

        private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);

        private void Build(RectTransform rt)
        {
            _root = rt;
            _top = Bar("Top", 1f);
            _bottom = Bar("Bottom", 0f);

            Sprite slash = Resources.Load<Sprite>("UI/boss_slash");
            _plate = CrucibleUIBuilder.CreateRect("Plate", rt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(1060f, 300f));
            _plateGroup = _plate.gameObject.AddComponent<CanvasGroup>();
            Image back = CrucibleUIBuilder.CreateSpriteIcon("SlashColor", _plate, slash, Mid, Mid, Mid, new Vector2(16f, -16f), new Vector2(1060f, 268f), false);
            _slashFrontImg = back;
            _slashBack = back.rectTransform;
            Image front = CrucibleUIBuilder.CreateSpriteIcon("SlashInk", _plate, slash, Mid, Mid, Mid, Vector2.zero, new Vector2(1040f, 252f), false);
            front.color = new Color(0.075f, 0.055f, 0.105f, 0.97f);
            _slashFront = front.rectTransform;
            _title = CrucibleUIBuilder.CreateText("Title", _plate, "", 32, CrucibleUIBuilder.GoldBright, TextAnchor.MiddleLeft, FontStyle.Bold, Mid, Mid, Mid, new Vector2(-10f, 72f), new Vector2(860f, 44f));
            _name = CrucibleUIBuilder.CreateText("Name", _plate, "", 104, new Color(0.97f, 0.93f, 0.85f), TextAnchor.MiddleLeft, FontStyle.Bold, Mid, Mid, Mid, new Vector2(-10f, -8f), new Vector2(860f, 120f));
            _name.font = CrucibleUIBuilder.GetTitleFont();
            _name.lineSpacing = 1f;
            _english = CrucibleUIBuilder.CreateText("English", _plate, "", 22, new Color(0.72f, 0.68f, 0.76f), TextAnchor.MiddleLeft, FontStyle.Normal, Mid, Mid, Mid, new Vector2(-10f, -90f), new Vector2(860f, 30f));

            _speaker = CrucibleUIBuilder.CreateText("Speaker", _bottom, "", 24, CrucibleUIBuilder.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(0f, 32f), new Vector2(1500f, 32f));
            _line = CrucibleUIBuilder.CreateText("Line", _bottom, "", 36, new Color(0.97f, 0.94f, 0.88f), TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(0f, -14f), new Vector2(1600f, 50f));

            Text hint = CrucibleUIBuilder.CreateText("Hint", _top, "点击继续    空格跳过", 20, CrucibleUIBuilder.TextMuted, TextAnchor.MiddleRight, FontStyle.Normal, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-48f, 0f), new Vector2(420f, 30f));
            KeyText.Bind(hint, "{0}", "点击继续    空格跳过", "A 继续    B 跳过", "✕ 继续    ○ 跳过");
            _hintGroup = hint.gameObject.AddComponent<CanvasGroup>();

            gameObject.SetActive(false);
        }

        private RectTransform Bar(string n, float side)
        {
            RectTransform r = CrucibleUIBuilder.CreateRect(n, _root, new Vector2(0f, side), new Vector2(1f, side), new Vector2(0.5f, side), Vector2.zero, new Vector2(0f, BarH));
            Image img = r.gameObject.AddComponent<Image>();
            img.color = new Color(0.035f, 0.025f, 0.05f, 1f);
            img.raycastTarget = false;
            return r;
        }

        // ---------------------------------------------------------------- 演出
        public static void Play()
        {
            if (Instance == null || PlayerController.Instance == null) return;
            Instance.gameObject.SetActive(true);
            if (Instance._run != null) Instance.StopCoroutine(Instance._run);
            foreach (BossController b in BossController.ActiveBosses) b.Rig.Waiting = true;
            IsOpen = true;
            Instance._run = Instance.StartCoroutine(Instance.Run());
        }

        /// <summary>最终首领换段：旧身子说最后一句，换身，报新名号，说第一句。界面没建好时返回 false，由外面直接换。</summary>
        public static bool Turn(BossController b, string last, System.Action swap, string line)
        {
            if (Instance == null || PlayerController.Instance == null) return false;
            Instance.gameObject.SetActive(true);
            if (Instance._run != null) Instance.StopCoroutine(Instance._run);
            IsOpen = true;
            Instance._run = Instance.StartCoroutine(Instance.RunTurn(b, last, swap, line));
            return true;
        }

        private IEnumerator RunTurn(BossController b, string last, System.Action swap, string line)
        {
            _skip = _next = false;
            _age = 0f;
            _barsWant = true;
            _plateWant = false;
            _plateIn = 0f;
            _plateRight = true;
            Talk("", "");
            bool was = CameraRig2D.Wide;
            CameraRig2D.Instance?.Focus((Vector2)b.transform.position + new Vector2(0f, was ? 1.1f : -0.2f), was ? 6.2f : 3.9f);
            yield return Wait(0.35f);
            if (!string.IsNullOrEmpty(last))
            {
                Talker = b;
                Talk(b.Definition.NameCn, last);
                yield return Hold();
                Talker = null;
                Talk("", "");
            }
            swap();
            bool big = CameraRig2D.Wide;
            CameraRig2D.Instance?.Focus((Vector2)b.transform.position + (big ? new Vector2(3.6f, 0.9f) : new Vector2(2.3f, -0.55f)), big ? 6.9f : 3.9f);
            yield return Wait(1.0f);
            ShowPlate(b.Definition);
            yield return Wait(0.35f);
            string reply = null;
            BossStory st = BossStories.Find(b.Definition.Id);
            int hero = PlayerController.Instance != null ? PlayerController.Instance.ClassDef.Id : -1;
            if (st?.ToHero != null && st.ToHero.TryGetValue(hero, out var pair)) { line = pair.boss; reply = pair.hero; }
            Talker = b;
            Talk(b.Definition.NameCn, line);
            yield return Hold();
            Talker = null;
            _plateWant = false;
            if (!_skip && reply != null && PlayerController.Instance != null)
            {
                CameraRig2D.Instance?.Focus((Vector2)PlayerController.Instance.transform.position + new Vector2(0f, 0.25f), 3.4f);
                Talk("", "");
                yield return Wait(0.30f);
                HeroTalking = true;
                Talk(CharacterStories.Find($"hero_{hero}")?.Name ?? "", reply);
                yield return Hold();
                HeroTalking = false;
            }
            Finish(new[] { b });
            float t = 0f;
            while (t < 0.4f) { t += GameFeel.RealDt; yield return null; }
            gameObject.SetActive(false);
            _run = null;
        }

        /// <summary>整段跳过。</summary>
        public static void Skip()
        {
            if (Instance != null && IsOpen) Instance._skip = true;
        }

        private IEnumerator Run()
        {
            _skip = _next = false;
            _age = 0f;
            _barsWant = true;
            _plateWant = false;
            _plateIn = 0f;
            Talk("", "");
            var bosses = BossController.ActiveBosses.ToArray();
            int hero = PlayerController.Instance.ClassDef.Id;
            string reply = null;

            for (int i = 0; i < bosses.Length && !_skip; i++)
            {
                BossController b = bosses[i];
                if (b == null) continue;
                BossStory st = BossStories.Find(b.Definition.Id);
                _plateRight = i % 2 == 0; // 名牌放在首领的另一侧
                CameraRig2D.Instance?.Focus((Vector2)b.transform.position + new Vector2(_plateRight ? 2.3f : -2.3f, -0.55f), 3.7f);
                yield return Wait(0.26f);
                b.Rig.Waiting = false;
                yield return Wait(0.42f);
                ShowPlate(b.Definition);
                ProceduralAudioManager.Instance?.PlaySfx("boss_roar", 0.7f, 0.86f + 0.09f * (b.Definition.Id % 5));
                yield return Wait(0.28f);

                string line = st?.Intro;
                if (i == bosses.Length - 1 && st != null && st.ToHero.TryGetValue(hero, out var pair)) { line = pair.boss; reply = pair.hero; }
                if (RunMemory.Greet(b.Definition.Id, hero, out string known, out string back)) { line = known; if (i == bosses.Length - 1) reply = back; }
                Talker = b;
                Talk(b.Definition.NameCn, line);
                yield return Hold();
                Talker = null;
                _plateWant = false;
            }

            if (!_skip && !string.IsNullOrEmpty(reply) && PlayerController.Instance != null)
            {
                CameraRig2D.Instance?.Focus((Vector2)PlayerController.Instance.transform.position + new Vector2(0f, 0.25f), 3.4f);
                Talk("", "");
                yield return Wait(0.30f);
                HeroTalking = true;
                Talk(CharacterStories.Find($"hero_{hero}")?.Name ?? "", reply);
                yield return Hold();
                HeroTalking = false;
            }

            Talk("", "");
            CameraRig2D.Instance?.Focus(null);
            Finish(bosses);
            // 字牌边收边打，不耽误开战
            float t = 0f;
            while (t < 0.4f) { t += GameFeel.RealDt; yield return null; }
            gameObject.SetActive(false);
            _run = null;
        }

        private void Finish(BossController[] bosses)
        {
            foreach (BossController b in bosses) if (b != null) b.Rig.Waiting = false;
            Talker = null;
            HeroTalking = false;
            _barsWant = _plateWant = false;
            Talk("", "");
            CameraRig2D.Instance?.Focus(null);
            IsOpen = false;
        }

        private void OnDisable()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Talker = null;
            HeroTalking = false;
            CameraRig2D.Instance?.Focus(null);
        }

        private IEnumerator Wait(float s)
        {
            while (s > 0f && !_skip) { s -= GameFeel.RealDt; yield return null; }
        }

        /// <summary>等一句话说完再停一会儿；点一下先补全，再点一下往下走。</summary>
        private IEnumerator Hold()
        {
            _next = false;
            while (_chars < _full.Length && !_skip)
            {
                if (_next) { _chars = _full.Length; _next = false; }
                yield return null;
            }
            float rest = 0.75f + _full.Length * 0.035f;
            while (rest > 0f && !_skip && !_next) { rest -= GameFeel.RealDt; yield return null; }
            _next = false;
        }

        private void Talk(string who, string line)
        {
            _speaker.text = who;
            _full = CrucibleUIBuilder.Fit(_line, line ?? "", _line.fontSize, _line.fontSize);
            _chars = 0f;
            _line.text = "";
        }

        private void ShowPlate(BossDefinition d)
        {
            _title.text = d.TitleCn;
            _name.text = d.NameCn;
            _english.text = d.NameEn.ToUpperInvariant();
            _slashFrontImg.color = d.PrimaryColor;
            TextAnchor side = _plateRight ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            _title.alignment = _name.alignment = _english.alignment = side;
            _plateIn = 0f;
            _plateWant = true;
            CameraRig2D.Instance?.Kick(_plateRight ? Vector2.left : Vector2.right, 0.03f);
        }

        private void Update()
        {
            float dt = Mathf.Min(GameFeel.RealDt, 0.05f);
            _age += dt;
            if (IsOpen && _age > 0.35f)
            {
                if (Keys.DashKey || Keys.Down(KeyCode.Escape)) _skip = true;
                else if (Input.GetMouseButtonDown(0) || Keys.Down(KeyCode.E) || Keys.Down(KeyCode.Return)) _next = true;
            }
            if (IsOpen && BossController.ActiveBosses.Count == 0) { gameObject.SetActive(false); return; } // 房间没了就收场

            _bars = Mathf.MoveTowards(_bars, _barsWant ? 1f : 0f, dt * 4.2f);
            float b = 1f - Mathf.Pow(1f - _bars, 3f);
            _top.anchoredPosition = new Vector2(0f, (1f - b) * BarH);
            _bottom.anchoredPosition = new Vector2(0f, (b - 1f) * BarH);
            _hintGroup.alpha = b * 0.9f;

            if (_chars < _full.Length)
            {
                _chars = Mathf.Min(_full.Length, _chars + dt * 24f);
                _line.text = _full.Substring(0, (int)_chars);
            }
            else if (_line.text.Length != _full.Length) _line.text = _full;

            _plateIn = Mathf.MoveTowards(_plateIn, _plateWant ? 1f : 0f, dt * (_plateWant ? 4.6f : 6f));
            float p = _plateIn - 1f, ease = 1f + 2.4f * p * p * p + 1.4f * p * p;
            _plateGroup.alpha = Mathf.Clamp01(_plateIn * 2f);
            float dir = _plateRight ? 1f : -1f, drift = Mathf.Sin(Time.unscaledTime * 0.9f) * 5f;
            _plate.anchorMin = _plate.anchorMax = new Vector2(_plateRight ? 1f : 0f, 0f);
            _plate.pivot = new Vector2(_plateRight ? 1f : 0f, 0f);
            _plate.anchoredPosition = new Vector2(dir * (70f + (1f - ease) * 900f), BarH + 60f + drift);
            _slashBack.localScale = _slashFront.localScale = new Vector3(-dir, 1f, 1f);
            _slashBack.anchoredPosition = new Vector2(-dir * 14f, -16f + drift * 0.6f);
            float inset = _plateRight ? -40f : 40f;
            _title.rectTransform.anchoredPosition = new Vector2(inset, 84f);
            _name.rectTransform.anchoredPosition = new Vector2(inset, 12f);
            _english.rectTransform.anchoredPosition = new Vector2(inset, -74f);
        }
    }
}
