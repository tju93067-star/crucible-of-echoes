using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>设置页和按键页，盖在标题或暂停上面。Esc 或“返回”退回上一层。</summary>
    public class SettingsPanel : MonoBehaviour
    {
        public static SettingsPanel Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.gameObject.activeSelf;

        private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
        private static readonly Color Cream = new Color(0.95f, 0.90f, 0.82f);
        private static readonly Color Gold = new Color(0.98f, 0.62f, 0.20f);
        private static readonly Color Dull = new Color(0.24f, 0.20f, 0.33f);

        private class Row
        {
            public RectTransform Rt;
            public Text Label;
            public Image Bar;
            public Image[] Pips;
            public Text[] Words; // 用文字表示的几档
            public Func<int> Get;
            public Action<int> Set;
            public int Max;
            public float On;
        }

        private readonly List<Row> _rows = new List<Row>();
        private RectTransform _settings, _keys;
        private RectTransform _keyboardPage, _padPage;
        private Text _title;
        private Image _slash;
        private int _sel, _readyFrame;
        private float _age;
        private Vector3 _mouse;
        private Action _closed;

        public static void Create(Transform canvas)
        {
            RectTransform rt = CrucibleUIBuilder.StretchRect("SettingsPanel", canvas);
            Instance = rt.gameObject.AddComponent<SettingsPanel>();
            Instance.Build(rt);
            rt.gameObject.SetActive(false);
        }

        public static void Open(bool keys, Action closed)
        {
            if (Instance == null) return;
            Instance._closed = closed;
            Instance._settings.gameObject.SetActive(!keys);
            Instance._keys.gameObject.SetActive(keys);
            Instance._title.text = keys ? "按键" : "设置";
            Instance._sel = 0;
            Instance._age = 0f;
            Instance._mouse = Input.mousePosition;
            Instance._readyFrame = Time.frameCount + 1;
            Instance.gameObject.SetActive(true);
        }

        private void Close()
        {
            SlashMenu.ClosedFrame = Time.frameCount;
            Keys.Eat();
            PlayerPrefs.Save();
            gameObject.SetActive(false);
            _closed?.Invoke();
        }

        private void Build(RectTransform rt)
        {
            rt.gameObject.AddComponent<Image>().color = new Color(0.030f, 0.022f, 0.050f, 0.94f);
            Sprite slash = Resources.Load<Sprite>("UI/boss_slash");
            _slash = CrucibleUIBuilder.CreateSpriteIcon("Slash", rt, slash, Mid, Mid, Mid, new Vector2(10f, 384f), new Vector2(900f, 190f), false);
            _slash.color = Gold;
            Image ink = CrucibleUIBuilder.CreateSpriteIcon("Ink", rt, slash, Mid, Mid, Mid, new Vector2(-4f, 398f), new Vector2(884f, 178f), false);
            ink.color = new Color(0.075f, 0.055f, 0.105f, 1f);
            _title = CrucibleUIBuilder.CreateText("Title", rt, "", 92, Cream, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(-20f, 400f), new Vector2(700f, 120f));
            _title.font = CrucibleUIBuilder.GetTitleFont();
            _title.lineSpacing = 1f;

            _settings = CrucibleUIBuilder.StretchRect("Settings", rt);
            AddRow("音乐", GameSettings.Max, () => GameSettings.Music, v => GameSettings.Music = v);
            AddRow("音效", GameSettings.Max, () => GameSettings.Sfx, v => { GameSettings.Sfx = v; ProceduralAudioManager.Instance?.PlaySfx("coin", 0.8f); });
            AddRow("震动", GameSettings.Max, () => GameSettings.Shake, v => { GameSettings.Shake = v; CameraRig2D.Instance?.AddShake(0.4f); });
            AddRow("全屏", 1, () => GameSettings.Fullscreen ? 1 : 0, v => GameSettings.Fullscreen = v == 1);
            AddRow("文字", 1, () => ScreenText.On ? 1 : 0, v => ScreenText.On = v == 1);
            AddRow("难度", Difficulty.Hard, () => Difficulty.Level, v => Difficulty.Level = v, Difficulty.Names);
            AddRow("返回", 0, null, null);

            _keys = CrucibleUIBuilder.StretchRect("Keys", rt);
            BuildKeys();
        }

        private void AddRow(string label, int max, Func<int> get, Action<int> set, string[] names = null)
        {
            float y = 250f - _rows.Count * 86f;
            var r = new Row { Max = max, Get = get, Set = set };
            r.Rt = CrucibleUIBuilder.CreateRect("Row", _settings, Mid, Mid, Mid, new Vector2(0f, y), new Vector2(860f, 80f));
            r.Bar = CrucibleUIBuilder.CreateSpriteIcon("Bar", r.Rt, Resources.Load<Sprite>("UI/boss_slash"), Mid, Mid, Mid, new Vector2(20f, 0f), new Vector2(940f, 86f), false);
            r.Label = CrucibleUIBuilder.CreateText("Label", r.Rt, label, 42, Cream, TextAnchor.MiddleLeft, FontStyle.Bold, Mid, Mid, Mid, new Vector2(-270f, 5f), new Vector2(260f, 70f));
            r.Label.font = CrucibleUIBuilder.GetTitleFont();
            int n = max == 1 ? 1 : max;
            r.Pips = new Image[max == 0 || names != null ? 0 : n];
            if (names != null)
            {
                r.Words = new Text[names.Length];
                for (int i = 0; i < names.Length; i++)
                    r.Words[i] = CrucibleUIBuilder.CreateText("Word", r.Rt, names[i], 32, Cream, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(-70f + i * 150f, 3f), new Vector2(150f, 60f));
            }
            for (int i = 0; i < r.Pips.Length; i++)
            {
                float w = max == 1 ? 92f : 38f;
                r.Pips[i] = CrucibleUIBuilder.CreateRect("Pip", r.Rt, Mid, Mid, new Vector2(0f, 0.5f), new Vector2(-120f + i * 47f, 0f), new Vector2(w, 26f)).gameObject.AddComponent<Image>();
                r.Pips[i].raycastTarget = false;
                if (max != 1) continue;
                // 开关：一格滑块
                Image knob = CrucibleUIBuilder.CreateRect("Knob", r.Pips[i].transform, Mid, Mid, Mid, Vector2.zero, new Vector2(38f, 38f)).gameObject.AddComponent<Image>();
                knob.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                knob.raycastTarget = false;
            }
            _rows.Add(r);
        }

        private void BuildKeys()
        {
            _keyboardPage = CrucibleUIBuilder.StretchRect("Keyboard", _keys);
            _padPage = CrucibleUIBuilder.StretchRect("Pad", _keys);
            KeyPage(_keyboardPage, 7,
                ("W A S D", "移动"), ("@l", "开火"), ("空格 @r", "翻滚"), ("R", "换弹，亮起时再按一次"), ("Shift", "主角技能"), ("Q @m 1–9", "换枪"), ("E", "交谈、打开、拾取"),
                ("X", "引爆残影"), ("F", "使用法器"), ("M", "展开地图，点房间传送"), ("Tab", "图鉴"), ("C", "在圣所换主角"), ("H", "显示或隐藏文字"), ("Esc", "暂停"));
            KeyPage(_padPage, 7,
                ("左摇杆", "移动"), ("右摇杆", "瞄准，松开自动瞄准"), ("RT", "开火"), ("LT #b", "翻滚"), ("#x", "换弹，亮起时再按一次"), ("#lb", "主角技能"), ("#a", "交谈、打开、拾取"),
                ("#rb", "引爆残影"), ("#y", "使用法器"), ("← →", "换枪"), ("↑", "展开地图"), ("按左摇杆", "在圣所换主角"), ("按右摇杆", "显示或隐藏文字"), ("视图键", "图鉴"), ("菜单键", "暂停"));
            CrucibleUIBuilder.CreateStyledButton("Back", _keys, "返回", 26, CrucibleUIBuilder.FrameBtnSlate, Mid, Mid, Mid, new Vector2(0f, -396f), new Vector2(260f, 68f), Close, out _);
            Keys.Changed += ShowPage;
            ShowPage();
        }

        private void OnDestroy() => Keys.Changed -= ShowPage;

        private void ShowPage()
        {
            _keyboardPage.gameObject.SetActive(!Keys.UsingPad);
            _padPage.gameObject.SetActive(Keys.UsingPad);
        }

        /// <summary>Caps 里 @ 开头是鼠标键，# 开头是手柄键，其余画成键帽。</summary>
        private static void KeyPage(RectTransform page, int split, params (string Caps, string Label)[] list)
        {
            for (int i = 0; i < list.Length; i++)
            {
                int col = i < split ? 0 : 1, row = i < split ? i : i - split;
                float x = col == 0 ? -640f : 130f, y = 250f - row * 78f, cx = x;
                foreach (string cap in list[i].Caps.Split(' '))
                {
                    if (cap[0] == '@')
                    {
                        CrucibleUIBuilder.CreateSpriteIcon("Mouse", page, Resources.Load<Sprite>("UI/ic_mouse_" + cap[1]), Mid, Mid, new Vector2(0f, 0.5f), new Vector2(cx, y), new Vector2(48f, 60f));
                        cx += 58f;
                        continue;
                    }
                    if (cap[0] == '#')
                    {
                        Image pad = CrucibleUIBuilder.CreateSpriteIcon("Pad", page, null, Mid, Mid, new Vector2(0f, 0.5f), new Vector2(cx, y), new Vector2(58f, 58f));
                        KeyGlyph.Bind(pad.gameObject, cap);
                        cx += 66f;
                        continue;
                    }
                    float w = 26f;
                    foreach (char c in cap) w += c > 0x2E80 ? 27f : 17f;
                    w = Mathf.Max(54f, w);
                    Image plate = CrucibleUIBuilder.CreateRect("Cap", page, Mid, Mid, new Vector2(0f, 0.5f), new Vector2(cx, y), new Vector2(w, 56f)).gameObject.AddComponent<Image>();
                    plate.sprite = Resources.Load<Sprite>("UI/ic_plate");
                    plate.type = Image.Type.Sliced;
                    plate.pixelsPerUnitMultiplier = 0.5f;
                    plate.raycastTarget = false;
                    CrucibleUIBuilder.CreateText("T", plate.transform, cap, 26, Cream, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(0f, 1f), new Vector2(w, 50f));
                    cx += w + 8f;
                }
                CrucibleUIBuilder.CreateText("Label", page, list[i].Label, 28, Cream, TextAnchor.MiddleLeft, FontStyle.Normal, Mid, Mid, new Vector2(0f, 0.5f), new Vector2(x + 290f, y), new Vector2(440f, 50f));
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(GameFeel.RealDt, 0.05f);
            _age += dt;
            float open = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / 0.25f), 3f);
            _slash.rectTransform.localScale = new Vector3(open, 1f, 1f);
            if (Time.frameCount > _readyFrame)
            {
                if (Keys.Down(KeyCode.Escape)) { Close(); return; }
                if (_settings.gameObject.activeSelf && !Navigate()) return;
                if (_keys.gameObject.activeSelf && (Keys.Down(KeyCode.Return) || Keys.Down(KeyCode.Space))) { Close(); return; }
            }
            Paint(dt);
        }

        private bool Navigate()
        {
            int step = 0;
            bool press = Keys.Down(KeyCode.Return) || Keys.Down(KeyCode.Space);
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(r.Rt, Input.mousePosition, null, out Vector2 at) || !r.Rt.rect.Contains(at)) continue;
                if ((Input.mousePosition - _mouse).sqrMagnitude > 1f) _sel = i;
                if (r.Words != null)
                {
                    if (Input.GetMouseButtonDown(0) && at.x > -150f) r.Set(Mathf.Clamp(Mathf.FloorToInt((at.x + 145f) / 150f), 0, r.Max));
                }
                else if (r.Max > 1 && Input.GetMouseButton(0) && at.x > -150f)
                {
                    int want = Mathf.Clamp(Mathf.CeilToInt((at.x + 120f) / 47f), 0, r.Max);
                    if (want != r.Get()) r.Set(want);
                }
                else if (Input.GetMouseButtonDown(0)) { _sel = i; press = true; }
            }
            _mouse = Input.mousePosition;
            if (Keys.Down(KeyCode.DownArrow) || Keys.Down(KeyCode.S)) _sel = (_sel + 1) % _rows.Count;
            if (Keys.Down(KeyCode.UpArrow) || Keys.Down(KeyCode.W)) _sel = (_sel + _rows.Count - 1) % _rows.Count;
            if (Keys.Down(KeyCode.LeftArrow) || Keys.Down(KeyCode.A)) step = -1;
            if (Keys.Down(KeyCode.RightArrow) || Keys.Down(KeyCode.D)) step = 1;
            Row sel = _rows[_sel];
            if (sel.Max == 0) { if (press) { Close(); return false; } return true; }
            if (sel.Max == 1) { if (press || step != 0) { sel.Set(1 - sel.Get()); ProceduralAudioManager.Instance?.PlaySfx("reload_ok", 0.5f); } }
            else if (step != 0) sel.Set(Mathf.Clamp(sel.Get() + step, 0, sel.Max));
            return true;
        }

        private void Paint(float dt)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                r.On = Mathf.MoveTowards(r.On, i == _sel ? 1f : 0f, dt * 9f);
                r.Bar.color = new Color(0.22f, 0.16f, 0.32f, 0.95f * r.On);
                r.Bar.rectTransform.localScale = new Vector3(Mathf.Max(0.001f, r.On), 1f, 1f);
                r.Label.color = Color.Lerp(Cream, CrucibleUIBuilder.GoldBright, r.On);
                if (r.Max == 0) continue;
                int v = r.Get();
                if (r.Words != null)
                {
                    for (int k = 0; k < r.Words.Length; k++)
                    {
                        r.Words[k].color = k == v ? CrucibleUIBuilder.GoldBright : new Color(0.55f, 0.50f, 0.64f);
                        r.Words[k].rectTransform.localScale = Vector3.one * (k == v ? 1.15f : 0.9f);
                    }
                    continue;
                }
                if (r.Max == 1)
                {
                    r.Pips[0].color = v == 1 ? new Color(0.62f, 0.34f, 0.10f) : Dull;
                    var knob = (RectTransform)r.Pips[0].transform.GetChild(0);
                    knob.anchoredPosition = new Vector2(Mathf.MoveTowards(knob.anchoredPosition.x, v == 1 ? 32f : -32f, dt * 700f), 0f);
                    knob.GetComponent<Image>().color = v == 1 ? Gold : new Color(0.55f, 0.50f, 0.64f);
                }
                else
                    for (int k = 0; k < r.Pips.Length; k++)
                    {
                        r.Pips[k].color = k < v ? Gold : Dull;
                        r.Pips[k].rectTransform.localScale = new Vector3(1f, k < v ? 1f : 0.6f, 1f);
                    }
            }
        }
    }
}
