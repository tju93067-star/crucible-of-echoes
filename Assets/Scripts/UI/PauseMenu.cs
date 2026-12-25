using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>暂停：左边菜单，右边是这一趟的经过；在圣所里右边换成主角立绘。</summary>
    public class PauseMenu : MonoBehaviour
    {
        public static PauseMenu Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.gameObject.activeSelf;

        private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f), Left = new Vector2(0f, 0.5f);

        private RectTransform _route, _loot, _seals, _run, _poster;
        private LivingPortrait _living;
        private SlashMenu _runMenu, _hubMenu, _menu;
        private Image _slashA, _slashB;
        private Text _sealLine, _leaveLine, _title, _kills, _time, _coins;
        private float _age;
        private int _readyFrame;
        private CanvasGroup _group;

        public static void Create(Transform canvas)
        {
            RectTransform rt = CrucibleUIBuilder.StretchRect("PauseMenu", canvas);
            Instance = rt.gameObject.AddComponent<PauseMenu>();
            Instance.Build(rt);
            rt.gameObject.SetActive(false);
        }

        private void Build(RectTransform rt)
        {
            _group = rt.gameObject.AddComponent<CanvasGroup>();
            rt.gameObject.AddComponent<Image>().color = new Color(0.030f, 0.022f, 0.050f, 0.90f);
            Sprite slash = Resources.Load<Sprite>("UI/boss_slash");
            _slashB = CrucibleUIBuilder.CreateSpriteIcon("SlashColor", rt, slash, Left, Left, Left, new Vector2(-60f, 302f), new Vector2(980f, 230f), false);
            _slashA = CrucibleUIBuilder.CreateSpriteIcon("SlashInk", rt, slash, Left, Left, Left, new Vector2(-60f, 316f), new Vector2(950f, 216f), false);
            _slashA.color = new Color(0.075f, 0.055f, 0.105f, 1f);
            _title = CrucibleUIBuilder.CreateText("Title", rt, "暂停", 116, new Color(0.98f, 0.94f, 0.86f), TextAnchor.MiddleLeft, FontStyle.Bold, Left, Left, Left, new Vector2(128f, 318f), new Vector2(600f, 150f));
            _title.font = CrucibleUIBuilder.GetTitleFont();
            _title.lineSpacing = 1f;

            _runMenu = SlashMenu.Create(rt, new Vector2(118f, -84f), 78f, 48, ("继续", Resume), ("图鉴", Codex), ("设置", () => Sub(false)), ("按键", () => Sub(true)), ("回到标题", LeaveRun), ("放弃远征", GiveUp));
            _leaveLine = CrucibleUIBuilder.CreateText("LeaveLine", _runMenu.transform, "", 24, new Color(0.80f, 0.75f, 0.72f), TextAnchor.MiddleLeft, FontStyle.Normal, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(18f, -8f), new Vector2(560f, 36f));
            _hubMenu = SlashMenu.Create(rt, new Vector2(118f, -110f), 88f, 50, ("继续", Resume), ("图鉴", Codex), ("设置", () => Sub(false)), ("按键", () => Sub(true)), ("回到标题", ToTitle));

            _run = CrucibleUIBuilder.CreateRect("Run", rt, Mid, Mid, Mid, new Vector2(330f, -20f), new Vector2(1080f, 800f));
            _route = CrucibleUIBuilder.CreateRect("Route", _run, Mid, Mid, Mid, new Vector2(0f, 262f), new Vector2(1080f, 200f));
            _loot = CrucibleUIBuilder.CreateRect("Loot", _run, Mid, Mid, Mid, new Vector2(0f, 46f), new Vector2(1080f, 200f));
            _seals = CrucibleUIBuilder.CreateRect("Seals", _run, Mid, Mid, Mid, new Vector2(0f, -152f), new Vector2(1080f, 140f));
            _sealLine = CrucibleUIBuilder.CreateText("SealLine", _run, "", 28, new Color(0.88f, 0.84f, 0.80f), TextAnchor.MiddleCenter, FontStyle.Normal, Mid, Mid, Mid, new Vector2(0f, -238f), new Vector2(1080f, 40f));
            _kills = Stat(-300f, Resources.Load<Sprite>("UI/st_kill"));
            _time = Stat(0f, Resources.Load<Sprite>("UI/st_time"));
            _coins = Stat(300f, PixelArtFactory.GetHudIconSprite("coin"));

            Image frame = CrucibleUIBuilder.CreateSlicedPanel("Poster", rt, CrucibleUIBuilder.FrameObsidianGold, Mid, Mid, Mid, new Vector2(470f, 0f), new Vector2(672f, 836f));
            _poster = frame.rectTransform;
            _living = LivingPortrait.Create(CrucibleUIBuilder.StretchRect("Living", _poster, 14f, 14f, 14f, 14f));
            _living.Focus = new Vector2(400f, 440f);
            _living.Zoom = 0.93f;
        }

        private Text Stat(float x, Sprite icon)
        {
            RectTransform g = CrucibleUIBuilder.CreateRect("Stat", _run, Mid, Mid, Mid, new Vector2(x, -308f), new Vector2(260f, 72f));
            RunSummary.Icon(g, icon, new Vector2(-72f, 0f), new Vector2(66f, 66f));
            return CrucibleUIBuilder.CreateText("Num", g, "", 44, new Color(0.98f, 0.94f, 0.86f), TextAnchor.MiddleLeft, FontStyle.Bold, Mid, Mid, Mid, new Vector2(60f, 0f), new Vector2(180f, 60f));
        }

        public void Open()
        {
            GameManager gm = GameManager.Instance;
            PlayerController p = PlayerController.Instance;
            if (gm == null || p == null) return;
            gm.IsPaused = true;
            bool run = gm.IsInRun;
            HeroKit kit = HeroRoster.Find(p.ClassDef.Id) ?? HeroRoster.Kits[0];
            _slashB.color = kit.Theme;
            _run.gameObject.SetActive(run);
            _poster.gameObject.SetActive(!run);
            _runMenu.gameObject.SetActive(run);
            _hubMenu.gameObject.SetActive(!run);
            _menu = run ? _runMenu : _hubMenu;
            _menu.Accent = Color.Lerp(kit.Theme, Color.white, 0.25f);
            _menu.Active = true;
            _group.alpha = 1f;
            gameObject.SetActive(true);
            _menu.Restart(0.05f);
            _age = 0f;
            _readyFrame = Time.frameCount + 1;
            if (run)
            {
                RunSummary.Clear(_route);
                RunSummary.Clear(_loot);
                RunSummary.Clear(_seals);
                RunSummary.ShowAll(RunSummary.Route(_route, gm, false));
                RunSummary.ShowAll(RunSummary.Loot(_loot, p));
                RunSummary.ShowAll(RunSummary.Seals(_seals, 0f, 124f));
                int sec = Mathf.FloorToInt(gm.RunElapsedSeconds);
                _kills.text = gm.RunKills.ToString();
                _time.text = $"{sec / 60}:{sec % 60:00}";
                _coins.text = gm.CrucibleShards.ToString();
            }
            else _living.Show($"hero_{kit.ClassId}");
            ProceduralAudioManager.Instance?.PlaySfx("deny", 0.35f, 0.8f);
        }

        private void Close()
        {
            SlashMenu.ClosedFrame = Time.frameCount;
            Keys.Eat();
            if (GameManager.Instance != null) GameManager.Instance.IsPaused = false;
            gameObject.SetActive(false);
        }

        private void Resume() => Close();

        private void Codex()
        {
            Close();
            if (GameManager.Instance.IsInRun) GameManager.Instance.IsPaused = true;
            GameHUD.Instance.ShowCodexOverlay = true;
        }

        private void Sub(bool keys)
        {
            _menu.Active = false;
            _group.alpha = 0f;
            SettingsPanel.Open(keys, () => { _menu.Active = true; _group.alpha = 1f; });
        }

        /// <summary>歇一会儿：这一趟留着，标题画面上能接着打。</summary>
        private void LeaveRun()
        {
            Close();
            GameManager.Instance.LeaveForTitle();
        }

        private void GiveUp()
        {
            Close();
            GameManager.Instance.ReturnToSanctuary();
        }

        private void ToTitle()
        {
            Close();
            GameManager.Instance.SaveProgress();
            TitleScreen.Instance.Open();
        }

        private void Update()
        {
            _age += Mathf.Min(GameFeel.RealDt, 0.05f);
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / 0.3f), 3f);
            _slashA.rectTransform.anchoredPosition = new Vector2(-60f - 900f * (1f - e), 316f);
            _slashB.rectTransform.anchoredPosition = new Vector2(-60f - 1300f * (1f - e), 302f);
            _title.color = new Color(0.98f, 0.94f, 0.86f, e);
            _run.anchoredPosition = new Vector2(330f + 90f * (1f - e), -20f);
            _poster.anchoredPosition = new Vector2(470f + 160f * (1f - e), 0f);
            // 鼠标指着哪枚炉印，就写出它的效果
            string tip = "";
            for (int i = 0; _run.gameObject.activeSelf && i < _seals.childCount && i < Marks.Owned.Count; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_seals.GetChild(i), Input.mousePosition, null)) tip = Marks.Owned[i].NameCn + "：" + Marks.Owned[i].Text;
            if (_sealLine.text != tip) _sealLine.text = tip;
            string leave = _menu != _runMenu ? "" : _runMenu.Selected == 4 ? "这一趟会留着，下次从这一层的入口接着打" : _runMenu.Selected == 5 ? "这一趟就此结束，不能再接着打" : "";
            if (_leaveLine.text != leave) _leaveLine.text = leave;
            if (_poster.gameObject.activeSelf) _living.Look = GameHUD.PointerLook();
            if (!SettingsPanel.IsOpen && _menu.Active && Time.frameCount > _readyFrame && SlashMenu.ClosedFrame != Time.frameCount && Keys.Down(KeyCode.Escape)) Close();
        }
    }
}
