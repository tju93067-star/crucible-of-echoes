using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>一趟远征的收场：立绘、主角的一句话、走过的楼层与打倒的首领、带着的枪和圣物、三个数字。</summary>
    public class RunEnd : MonoBehaviour
    {
        private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
        private static readonly Color Cream = new Color(0.98f, 0.94f, 0.86f);
        private const float Cx = 340f;

        /// <summary>选了重燃时说的话；开门时用下面那句。</summary>
        private static readonly Dictionary<int, string> FireLines = new Dictionary<int, string>
        {
            [0] = "灯都亮了。……里头还在敲。", [1] = "星星很亮。我没敢数。", [2] = "一个音都没错。可惜了。", [4] = "回暖了，整整两度。他们还在睡。", [5] = "炉温正常。本机申请：明天再来。"
        };

        private static readonly Dictionary<int, (string Win, string Lose)> Lines = new Dictionary<int, (string, string)>
        {
            [0] = ("三轻一重。师父，这回我没松手。", "手还没松呢。歇口气，再来。"),
            [1] = ("少掉的那些星星，今晚又亮了。", "这一步算错了。再算一遍。"),
            [2] = ("最后那个音，对上了。", "弦断了。换一根，从头来。"),
            [4] = ("都醒了。一个都没少。", "别担心，我给自己留了一瓶。"),
            [5] = ("指令 0002 执行完毕：门已开。", "本机离线片刻。请代为浇花。")
        };

        private CanvasGroup _all, _titleGroup, _buttons;
        private Image _slashA, _slashB, _titleSlash, _posterFrame, _film, _glow;
        private RectTransform _poster, _titleRt, _route, _loot, _seals, _stats;
        private LivingPortrait _living;
        private Text _title, _line;
        private RectTransform _killer;
        private Image _killerFace, _claw;
        private bool _skip;

        public static GameObject Create(Transform canvas)
        {
            RectTransform rt = CrucibleUIBuilder.StretchRect("RunEnd", canvas);
            rt.gameObject.AddComponent<RunEnd>().Build(rt);
            rt.gameObject.SetActive(false);
            return rt.gameObject;
        }

        private void Build(RectTransform rt)
        {
            _all = rt.gameObject.AddComponent<CanvasGroup>();
            PadFocus.Attach(rt.gameObject, true, () => _buttons.interactable && _buttons.alpha > 0.9f);
            rt.gameObject.AddComponent<Image>().color = new Color(0.030f, 0.022f, 0.050f, 0.955f);
            Sprite slash = Resources.Load<Sprite>("UI/boss_slash");

            _glow = CrucibleUIBuilder.CreateSpriteIcon("Glow", rt, CrucibleUIBuilder.SoftGlow, Mid, Mid, Mid, new Vector2(-520f, 40f), new Vector2(1700f, 1300f), false);
            _slashB = CrucibleUIBuilder.CreateSpriteIcon("SlashColor", rt, slash, Mid, Mid, Mid, new Vector2(-640f, -26f), new Vector2(1060f, 900f), false);
            _slashB.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            _slashA = CrucibleUIBuilder.CreateSpriteIcon("SlashInk", rt, slash, Mid, Mid, Mid, new Vector2(-668f, 4f), new Vector2(1040f, 868f), false);
            _slashA.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            _slashA.color = new Color(0.075f, 0.055f, 0.105f, 1f);

            _posterFrame = CrucibleUIBuilder.CreateSlicedPanel("Poster", rt, CrucibleUIBuilder.FrameObsidianGold, Mid, Mid, Mid, new Vector2(-560f, 0f), new Vector2(672f, 836f));
            _poster = _posterFrame.rectTransform;
            _living = LivingPortrait.Create(CrucibleUIBuilder.StretchRect("Living", _poster, 14f, 14f, 14f, 14f));
            _living.Focus = new Vector2(400f, 440f);
            _living.Zoom = 0.93f;
            RectTransform film = CrucibleUIBuilder.StretchRect("Film", _poster, 14f, 14f, 14f, 14f);
            film.gameObject.AddComponent<Canvas>(); // 立绘是独立画布，蒙层也要独立才盖得住它
            _film = film.gameObject.AddComponent<Image>();
            _film.raycastTarget = false;

            // 是谁干的：墨溅里露出它的脸，三道爪痕划过去
            _killer = CrucibleUIBuilder.CreateRect("Killer", _poster, Mid, Mid, Mid, new Vector2(214f, -286f), new Vector2(270f, 270f));
            _killer.gameObject.AddComponent<Canvas>(); // 和立绘、蒙层一样是独立画布，才盖得住它们
            CrucibleUIBuilder.CreateSpriteIcon("Back", _killer, Resources.Load<Sprite>("UI/killer_back"), Mid, Mid, Mid, Vector2.zero, new Vector2(270f, 270f), false);
            _killerFace = CrucibleUIBuilder.CreateSpriteIcon("Face", _killer, null, Mid, Mid, Mid, Vector2.zero, new Vector2(156f, 156f));
            _claw = CrucibleUIBuilder.CreateSpriteIcon("Claw", _killer, Resources.Load<Sprite>("UI/killer_claw"), Mid, Mid, Mid, Vector2.zero, new Vector2(270f, 270f), false);
            _claw.type = Image.Type.Filled;
            _claw.fillMethod = Image.FillMethod.Vertical;
            _claw.fillOrigin = (int)Image.OriginVertical.Top;
            _killer.gameObject.SetActive(false);

            _titleRt = CrucibleUIBuilder.CreateRect("Title", rt, Mid, Mid, Mid, new Vector2(Cx, 372f), new Vector2(1060f, 230f));
            _titleGroup = _titleRt.gameObject.AddComponent<CanvasGroup>();
            _titleSlash = CrucibleUIBuilder.CreateSpriteIcon("Color", _titleRt, slash, Mid, Mid, Mid, new Vector2(14f, -14f), new Vector2(1060f, 214f), false);
            Image ink = CrucibleUIBuilder.CreateSpriteIcon("Ink", _titleRt, slash, Mid, Mid, Mid, Vector2.zero, new Vector2(1044f, 202f), false);
            ink.color = new Color(0.075f, 0.055f, 0.105f, 1f);
            _title = CrucibleUIBuilder.CreateText("Text", _titleRt, "", 112, Cream, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(-10f, 4f), new Vector2(1000f, 140f));
            _title.font = CrucibleUIBuilder.GetTitleFont();
            _title.lineSpacing = 1f;

            _line = CrucibleUIBuilder.CreateText("Line", rt, "", 34, Cream, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(Cx, 236f), new Vector2(1080f, 48f));
            _route = CrucibleUIBuilder.CreateRect("Route", rt, Mid, Mid, Mid, new Vector2(Cx, 102f), new Vector2(1080f, 200f));
            _loot = CrucibleUIBuilder.CreateRect("Loot", rt, Mid, Mid, Mid, new Vector2(Cx, -84f), new Vector2(1080f, 190f));
            _seals = CrucibleUIBuilder.CreateRect("Seals", rt, Mid, Mid, Mid, new Vector2(Cx, -228f), new Vector2(1080f, 110f));
            _stats = CrucibleUIBuilder.CreateRect("Stats", rt, Mid, Mid, Mid, new Vector2(Cx, -332f), new Vector2(1080f, 80f));

            RectTransform b = CrucibleUIBuilder.CreateRect("Buttons", rt, Mid, Mid, Mid, new Vector2(Cx, -426f), new Vector2(1080f, 80f));
            _buttons = b.gameObject.AddComponent<CanvasGroup>();
            CrucibleUIBuilder.CreateStyledButton("BtnRetry", b, "再次出征", 24, CrucibleUIBuilder.FrameBtnEmerald, Mid, Mid, Mid, new Vector2(-170f, 0f), new Vector2(310f, 72f),
                () => GameManager.Instance.StartNewRun(GameManager.Instance.SelectedClassIndex), out _);
            CrucibleUIBuilder.CreateStyledButton("BtnBackHub", b, "回到圣所", 24, CrucibleUIBuilder.FrameBtnSlate, Mid, Mid, Mid, new Vector2(170f, 0f), new Vector2(310f, 72f),
                () => GameManager.Instance.ReturnToSanctuary(), out _);
        }

        private void OnEnable()
        {
            if (_all == null || GameManager.Instance == null) return;
            StopAllCoroutines();
            StartCoroutine(Play(GameManager.Instance, GameManager.Instance.State == GameManager.AppScreenState.RunVictory));
        }

        private void Update()
        {
            _living.Look = GameHUD.PointerLook();
            if (_all.alpha > 0.9f && (Input.GetMouseButtonDown(0) || Keys.Down(KeyCode.Space))) _skip = true;
        }

        private static float Back(float x) { x -= 1f; return 1f + 2.4f * x * x * x + 1.4f * x * x; }
        private static float Out(float x) => 1f - (1f - x) * (1f - x) * (1f - x);

        private IEnumerator Tween(float seconds, System.Action<float> step)
        {
            for (float t = 0f; t < seconds && !_skip; t += GameFeel.RealDt) { step(t / seconds); yield return null; }
            step(1f);
        }

        private IEnumerator Pop(Transform t, float seconds = 0.2f, string sfx = null, float pitch = 1f)
        {
            t.gameObject.SetActive(true);
            if (sfx != null && !_skip) ProceduralAudioManager.Instance?.PlaySfx(sfx, 0.5f, pitch);
            yield return Tween(seconds, x => t.localScale = Vector3.one * Mathf.Max(0.01f, Back(x)));
        }

        private IEnumerator Play(GameManager gm, bool win)
        {
            _skip = false;
            _all.alpha = 0f;
            _all.blocksRaycasts = false;
            _titleGroup.alpha = 0f;
            _buttons.alpha = 0f;
            _buttons.interactable = false;
            _line.text = "";
            _killer.gameObject.SetActive(false);
            RunSummary.Clear(_route); RunSummary.Clear(_loot); RunSummary.Clear(_seals); RunSummary.Clear(_stats);

            PlayerController p = PlayerController.Instance;
            HeroKit kit = HeroRoster.Find(p != null && p.ClassDef != null ? p.ClassDef.Id : 0) ?? HeroRoster.Kits[0];
            bool door = win && Ending.Picked == Ending.Way.Door, asked = win && Ending.Picked != Ending.Way.None;
            Color main = door ? new Color(0.34f, 0.62f, 0.86f) : win ? new Color(0.98f, 0.62f, 0.20f) : new Color(0.42f, 0.36f, 0.66f);
            Color hero = Color.Lerp(kit.Theme, main, 0.35f);
            _glow.color = new Color(hero.r, hero.g, hero.b, win ? 0.42f : 0.20f);
            _slashB.color = win ? hero : Color.Lerp(hero, new Color(0.2f, 0.18f, 0.3f), 0.6f);
            _titleSlash.color = main;
            _film.color = win ? Color.clear : new Color(0.05f, 0.04f, 0.13f, 0.74f);
            _title.text = door ? "炉门大开" : win ? "母炉重燃" : "余烬黯灭";
            _title.color = win ? Cream : new Color(0.80f, 0.78f, 0.90f);
            string line = Lines.TryGetValue(kit.ClassId, out var l) ? (win ? l.Win : l.Lose) : "";
            if (asked && !door && FireLines.TryGetValue(kit.ClassId, out string fire)) line = fire;
            _living.Show($"hero_{kit.ClassId}");

            // 先让场上的最后一幕演完
            for (float t = 0f; t < (asked ? 0.1f : win ? 2.3f : 2.1f); t += GameFeel.RealDt) yield return null;
            _all.blocksRaycasts = true;
            ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.6f, win ? 1.1f : 0.7f);

            yield return Tween(0.42f, x =>
            {
                float e = Out(x);
                _all.alpha = e;
                _poster.anchoredPosition = new Vector2(-560f - 260f * (1f - e), 0f);
                _slashA.rectTransform.anchoredPosition = new Vector2(-668f - 700f * (1f - e), 4f);
                _slashB.rectTransform.anchoredPosition = new Vector2(-640f - 900f * (1f - e), -26f);
            });
            yield return Tween(0.24f, x =>
            {
                float e = Out(x);
                _titleGroup.alpha = e;
                _titleRt.localScale = Vector3.one * (1.35f - 0.35f * e);
            });

            _living.Talking = true;
            for (float shown = 0f; shown < line.Length && !_skip; shown += GameFeel.RealDt * 22f) { _line.text = "「" + line.Substring(0, Mathf.Min(line.Length, (int)shown + 1)); yield return null; }
            _line.text = line.Length > 0 ? "「" + line + "」" : "";
            _living.Talking = false;

            Sprite face = win ? null : RunMemory.HurtBoss >= 0 ? BossRig.Face(RunMemory.HurtBoss) : RunMemory.HurtMob >= 0 ? MobRig.Icon(MonsterAndBossCatalog.AllMonsters.FirstOrDefault(m => m.Id == RunMemory.HurtMob)) : null;
            if (face != null)
            {
                _killerFace.sprite = face;
                _claw.enabled = false;
                yield return Pop(_killer, 0.22f, "echo_pulse", 0.7f);
                _claw.enabled = true;
                if (!_skip) ProceduralAudioManager.Instance?.PlaySfx("hit_enemy", 0.6f, 0.6f);
                yield return Tween(0.16f, x => { _claw.fillAmount = x; _claw.color = Color.white; });
            }

            yield return PopAll(RunSummary.Route(_route, gm, !win));
            if (p != null) yield return PopAll(RunSummary.Loot(_loot, p));
            yield return PopAll(RunSummary.Seals(_seals, 0f, 104f));
            yield return Stats(gm);
            if (win) yield return NewInks(kit.ClassId);

            _buttons.interactable = true;
            yield return Tween(0.2f, x => _buttons.alpha = x);
        }

        private IEnumerator PopAll(List<RunSummary.Step> steps)
        {
            foreach (RunSummary.Step st in steps) yield return Pop(st.Rt, st.Seconds, st.Sfx, st.Pitch);
        }

        /// <summary>凯旋解锁了新墨色：墨滴落在海报下角，立绘当场换上重印一遍。</summary>
        private IEnumerator NewInks(int hero)
        {
            foreach (int k in RunMemory.NewInks)
            {
                RectTransform g = CrucibleUIBuilder.CreateRect("NewInk", _poster, Mid, Mid, Mid, new Vector2(0f, -352f), new Vector2(420f, 116f));
                g.gameObject.AddComponent<Canvas>();
                CrucibleUIBuilder.StretchRect("Plate", g).gameObject.AddComponent<Image>().color = new Color(0.04f, 0.03f, 0.06f, 0.86f);
                RunSummary.Icon(g, Inks.Drop(hero, k), new Vector2(-138f, 0f), new Vector2(98f, 98f));
                Text a = CrucibleUIBuilder.CreateText("New", g, "新墨色", 20, new Color(0.80f, 0.76f, 0.86f), TextAnchor.MiddleLeft, FontStyle.Normal, Mid, Mid, Mid, new Vector2(60f, 28f), new Vector2(260f, 30f));
                Text b = CrucibleUIBuilder.CreateText("Name", g, Inks.Get(hero, k).NameCn, 44, Cream, TextAnchor.MiddleLeft, FontStyle.Bold, Mid, Mid, Mid, new Vector2(60f, -14f), new Vector2(260f, 60f));
                b.font = CrucibleUIBuilder.GetTitleFont();
                _inkCards.Add(g.gameObject);
                HeroArt.TryHero = hero;
                HeroArt.TryInk = k;
                _living.Show($"hero_{hero}");
                yield return Pop(g, 0.24f, "echo_pulse", 1.3f);
                for (float t = 0f; t < 1.6f && !_skip; t += GameFeel.RealDt) yield return null;
                if (k != RunMemory.NewInks[RunMemory.NewInks.Count - 1]) g.gameObject.SetActive(false);
            }
            HeroArt.TryHero = -1;
        }

        private readonly List<GameObject> _inkCards = new List<GameObject>();
        private void OnDisable()
        {
            HeroArt.TryHero = -1;
            foreach (GameObject g in _inkCards) if (g != null) Destroy(g);
            _inkCards.Clear();
        }

        private IEnumerator Stats(GameManager gm)
        {
            int sec = Mathf.FloorToInt(gm.RunElapsedSeconds);
            var items = new (Sprite Icon, int Value, bool Time)[]
            {
                (Resources.Load<Sprite>("UI/st_kill"), gm.RunKills, false),
                (Resources.Load<Sprite>("UI/st_time"), sec, true),
                (PixelArtFactory.GetHudIconSprite("cinder"), gm.RunCinders, false)
            };
            int vows = Vows.Degree;
            for (int i = 0; i < items.Length; i++)
            {
                var it = items[i];
                RectTransform g = RunSummary.Hidden("Stat", _stats, new Vector2(vows > 0 ? (i - 1.5f) * 252f + 34f : (i - 1) * 300f, 0f), new Vector2(260f, 72f));
                RunSummary.Icon(g, it.Icon, new Vector2(-72f, 0f), new Vector2(66f, 66f));
                Text t = CrucibleUIBuilder.CreateText("Num", g, "", 44, Cream, TextAnchor.MiddleLeft, FontStyle.Bold, Mid, Mid, Mid, new Vector2(60f, 0f), new Vector2(180f, 60f));
                string Show(int v) => it.Time ? $"{v / 60}:{v % 60:00}" : (i == 2 ? "+" + v : v.ToString());
                t.text = Show(0);
                yield return Pop(g, 0.1f);
                yield return Tween(0.26f, x => t.text = Show(Mathf.RoundToInt(it.Value * Out(x))));
                ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.5f, 1.5f);
            }
            if (vows <= 0) yield break;
            // 背着誓约：几枚印叠着盖上来，后面是总度数
            RectTransform v = RunSummary.Hidden("Vows", _stats, new Vector2(1.5f * 252f + 34f, 0f), new Vector2(260f, 72f));
            int n = 0;
            foreach (Vows.Def d in Vows.Carried)
            {
                if (n >= 5) break;
                RunSummary.Icon(v, Vows.Seal(d.Id, true), new Vector2(-96f + n * 24f, n % 2 == 0 ? 4f : -4f), new Vector2(66f, 66f));
                n++;
            }
            CrucibleUIBuilder.CreateText("Num", v, vows + "度", 40, new Color(1f, 0.56f, 0.30f), TextAnchor.MiddleLeft, FontStyle.Bold, Mid, Mid, Mid, new Vector2(-50f + n * 24f + 60f, 0f), new Vector2(160f, 60f));
            yield return Pop(v, 0.2f, "crit_hit", 0.62f);
        }
    }
}
