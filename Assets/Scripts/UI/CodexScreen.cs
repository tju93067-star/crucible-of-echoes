using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 图鉴：一本摊开的书。左页是格子，没点亮的只有黑影；右页是选中那一格的大图和说明；书签带在左边，写着点亮了多少。
    /// 方向键走格子，走到边上自动翻页；Q、E 换书签；Tab 或 Esc 合上。
    /// </summary>
    public class CodexScreen : MonoBehaviour
    {
        public static CodexScreen Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.gameObject.activeSelf;

        private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
        private static readonly Color Ink = new Color(0.12f, 0.085f, 0.145f), Brown = new Color(0.42f, 0.28f, 0.18f), Dim = new Color(0.12f, 0.085f, 0.145f, 0.90f), Red = new Color(0.78f, 0.20f, 0.18f);
        private const int Cols = 6, Rows = 6, Per = Cols * Rows;
        private const float K = 0.92f, Step = 106f;

        private class Tile { public RectTransform Rt; public Image Back, Art, Gem; public Text New; public float On; public int Id = -1; }
        private class Tab { public RectTransform Rt; public Image Back, Icon; public Text Name, Num, New; public float On; }

        private readonly List<Tile> _tiles = new List<Tile>();
        private readonly List<Tab> _tabs = new List<Tab>();
        private CanvasGroup _group, _rightGroup;
        private RectTransform _book, _left, _right;
        private Image _big, _bigB, _bar, _seal;
        private Text _head, _count, _page, _name, _meta, _text, _hint, _total;
        private int _shelf, _at, _shownPage = -1, _readyFrame;
        private float _age, _turn = 1f, _show = 1f;
        private int _turnDir = 1;
        private Vector3 _mouse;
        private readonly int[] _last = new int[Codex.Shelves];

        public static void Create(Transform canvas)
        {
            RectTransform rt = CrucibleUIBuilder.StretchRect("CodexScreen", canvas);
            Instance = rt.gameObject.AddComponent<CodexScreen>();
            Instance.Build(rt);
            rt.gameObject.SetActive(false);
        }

        private void Build(RectTransform rt)
        {
            _group = rt.gameObject.AddComponent<CanvasGroup>();
            rt.gameObject.AddComponent<Image>().color = new Color(0.030f, 0.020f, 0.045f, 0.90f);
            _book = CrucibleUIBuilder.CreateRect("Book", rt, Mid, Mid, Mid, new Vector2(84f, 14f), new Vector2(1760f, 980f) * K);
            Sprite ribbon = Resources.Load<Sprite>("UI/book_tab");
            for (int i = 0; i < Codex.Shelves; i++)
            {
                var t = new Tab { Rt = CrucibleUIBuilder.CreateRect("Tab", _book, Mid, Mid, Mid, new Vector2(-880f, 330f - i * 100f), new Vector2(214f, 82f)) };
                t.Back = CrucibleUIBuilder.CreateSpriteIcon("Ribbon", t.Rt, ribbon, Mid, Mid, Mid, Vector2.zero, new Vector2(214f, 82f), false);
                t.Icon = CrucibleUIBuilder.CreateSpriteIcon("Icon", t.Rt, ScreenText.Icon(Codex.Icons[i]), Mid, Mid, Mid, new Vector2(-56f, 0f), new Vector2(44f, 44f));
                t.Name = Word("Name", t.Rt, Codex.Names[i], 26, Color.white, TextAnchor.MiddleLeft, new Vector2(24f, 13f), new Vector2(110f, 36f), true);
                t.Num = Word("Num", t.Rt, "", 18, Color.white, TextAnchor.MiddleLeft, new Vector2(24f, -16f), new Vector2(110f, 26f), true);
                t.New = Word("New", t.Rt, "●", 22, Red, TextAnchor.MiddleCenter, new Vector2(-80f, 28f), new Vector2(30f, 30f), true);
                _tabs.Add(t);
            }
            CrucibleUIBuilder.CreateSpriteIcon("Paper", _book, Resources.Load<Sprite>("UI/book"), Mid, Mid, Mid, Vector2.zero, _book.sizeDelta, false);

            _left = CrucibleUIBuilder.CreateRect("Left", _book, Mid, Mid, Mid, new Vector2(-380f, 0f), new Vector2(700f, 780f));
            _head = Word("Head", _left, "", 52, Ink, TextAnchor.MiddleLeft, new Vector2(-190f, 338f), new Vector2(300f, 76f), false);
            _head.font = CrucibleUIBuilder.GetTitleFont();
            _head.lineSpacing = 1f;
            _count = Word("Count", _left, "", 26, Brown, TextAnchor.MiddleRight, new Vector2(190f, 344f), new Vector2(300f, 40f), true);
            Plain("BarBack", _left, new Vector2(212f, 318f), new Vector2(256f, 6f), new Color(Brown.r, Brown.g, Brown.b, 0.28f));
            _bar = Plain("Bar", _left, new Vector2(84f, 318f), new Vector2(0f, 6f), new Color(0.80f, 0.42f, 0.16f));
            _bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            for (int i = 0; i < Per; i++)
            {
                var t = new Tile { Rt = CrucibleUIBuilder.CreateRect("Tile", _left, Mid, Mid, Mid, new Vector2((i % Cols - (Cols - 1) * 0.5f) * Step, 240f - i / Cols * Step), new Vector2(98f, 98f)) };
                t.Back = CrucibleUIBuilder.CreateSpriteIcon("Back", t.Rt, Resources.Load<Sprite>("UI/book_tile"), Mid, Mid, Mid, Vector2.zero, new Vector2(104f, 104f), false);
                t.Gem = Plain("Gem", t.Rt, new Vector2(0f, -39f), new Vector2(76f, 5f), Color.white);
                t.Art = CrucibleUIBuilder.CreateSpriteIcon("Art", t.Rt, null, Mid, Mid, Mid, new Vector2(0f, 2f), new Vector2(78f, 70f));
                t.New = Word("New", t.Rt, "●", 22, Red, TextAnchor.MiddleCenter, new Vector2(38f, 38f), new Vector2(30f, 30f), true);
                _tiles.Add(t);
            }
            _page = Word("Page", _left, "", 26, Brown, TextAnchor.MiddleCenter, new Vector2(0f, -356f), new Vector2(400f, 40f), true);

            _right = CrucibleUIBuilder.CreateRect("Right", _book, Mid, Mid, Mid, new Vector2(386f, 0f), new Vector2(690f, 780f));
            _rightGroup = _right.gameObject.AddComponent<CanvasGroup>();
            _big = CrucibleUIBuilder.CreateSpriteIcon("Big", _right, null, Mid, Mid, Mid, new Vector2(0f, 158f), new Vector2(290f, 290f));
            _bigB = CrucibleUIBuilder.CreateSpriteIcon("BigB", _right, null, Mid, Mid, Mid, new Vector2(0f, 88f), new Vector2(260f, 130f));
            _name = Word("Name", _right, "", 54, Ink, TextAnchor.MiddleCenter, new Vector2(0f, -76f), new Vector2(660f, 76f), false);
            _name.font = CrucibleUIBuilder.GetTitleFont();
            _name.lineSpacing = 1f;
            _meta = Word("Meta", _right, "", 23, Brown, TextAnchor.UpperCenter, new Vector2(0f, -150f), new Vector2(640f, 70f), true);
            _seal = Plain("Line", _right, new Vector2(0f, -196f), new Vector2(420f, 2f), new Color(Brown.r, Brown.g, Brown.b, 0.45f));
            _text = Word("Text", _right, "", 26, Ink, TextAnchor.UpperCenter, new Vector2(0f, -290f), new Vector2(600f, 170f), false);
            _total = Word("Total", rt, "", 24, new Color(0.92f, 0.82f, 0.62f), TextAnchor.MiddleRight, new Vector2(690f, -478f), new Vector2(420f, 40f), true);
            _hint = Word("Hint", rt, "", 21, new Color(0.70f, 0.65f, 0.74f), TextAnchor.MiddleCenter, new Vector2(84f, -480f), new Vector2(1000f, 34f), false);
            KeyText.Bind(_hint, "{0}", "方向键 选　　Q E 换书签　　Tab 合上", "十字键 选　　LB RB 换书签　　B 合上", "十字键 选　　L1 R1 换书签　　○ 合上");
        }

        private static Text Word(string n, Transform p, string s, int size, Color c, TextAnchor a, Vector2 at, Vector2 box, bool bold)
        {
            Text t = CrucibleUIBuilder.CreateText(n, p, s, size, c, a, bold ? FontStyle.Bold : FontStyle.Normal, Mid, Mid, Mid, at, box);
            Shadow sh = t.GetComponent<Shadow>();
            if (sh != null && c.grayscale < 0.5f) sh.enabled = false; // 纸上的墨字不要影子
            return t;
        }

        private static Image Plain(string n, Transform p, Vector2 at, Vector2 size, Color c)
        {
            var img = CrucibleUIBuilder.CreateRect(n, p, Mid, Mid, Mid, at, size).gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        public void Open()
        {
            if (gameObject.activeSelf) return;
            gameObject.SetActive(true);
            _age = 0f;
            _readyFrame = Time.frameCount + 1;
            _mouse = Input.mousePosition;
            // 有新点亮的，就直接翻到那一架
            if (!Codex.AnyFresh((Shelf)_shelf)) for (int i = 0; i < Codex.Shelves; i++) if (Codex.AnyFresh((Shelf)i)) { _last[_shelf] = _at; _shelf = i; _at = _last[i]; break; }
            IReadOnlyList<int> all = Codex.All((Shelf)_shelf);
            for (int i = 0; i < all.Count; i++) if (Codex.IsFresh((Shelf)_shelf, all[i])) { _at = i; break; }
            for (int i = 0; i < _tabs.Count; i++) _tabs[i].On = i == _shelf ? 1f : 0f;
            _turn = 1f;
            _shownPage = -1;
            ProceduralAudioManager.Instance?.PlaySfx("hit_leaf", 0.9f, 0.75f);
            Refresh();
            Paint(0f);
        }

        public void Close()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            ProceduralAudioManager.Instance?.PlaySfx("hit_leaf", 0.6f, 0.6f);
            GameManager.Instance?.SaveProgress();
        }

        /// <summary>翻到某一架的某一格。</summary>
        public void Turn(int shelf, int at)
        {
            _last[_shelf] = _at;
            int was = _shelf;
            _shelf = (shelf + Codex.Shelves) % Codex.Shelves;
            _at = Mathf.Clamp(at < 0 ? _last[_shelf] : at, 0, Codex.Total((Shelf)_shelf) - 1);
            if (was != _shelf) { _turn = 0f; _turnDir = _shelf > was ? 1 : -1; _shownPage = -1; ProceduralAudioManager.Instance?.PlaySfx("hit_leaf", 0.7f, 0.95f); }
            Refresh();
        }

        private void Go(int to)
        {
            to = Mathf.Clamp(to, 0, Codex.Total((Shelf)_shelf) - 1);
            if (to == _at) return;
            int was = _at / Per;
            _at = to;
            if (_at / Per != was) { _turn = 0f; _turnDir = _at / Per > was ? 1 : -1; ProceduralAudioManager.Instance?.PlaySfx("hit_leaf", 0.6f, 1.05f); }
            else ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.16f, 1.5f);
            Refresh();
        }

        private void Refresh()
        {
            var shelf = (Shelf)_shelf;
            IReadOnlyList<int> all = Codex.All(shelf);
            int page = _at / Per, pages = Mathf.CeilToInt(all.Count / (float)Per), lit = Codex.Count(shelf);
            if (page != _shownPage)
            {
                _shownPage = page;
                _head.text = Codex.Names[_shelf];
                _count.text = $"点亮 {lit} / {all.Count}";
                _bar.rectTransform.sizeDelta = new Vector2(256f * lit / Mathf.Max(1, all.Count), 6f);
                _page.text = pages > 1 ? $"◂　{page + 1} / {pages}　▸" : "";
                for (int i = 0; i < Per; i++)
                {
                    Tile t = _tiles[i];
                    int n = page * Per + i;
                    t.Rt.gameObject.SetActive(n < all.Count);
                    if (n >= all.Count) { t.Id = -1; continue; }
                    t.Id = all[n];
                    bool on = Codex.Lit(shelf, t.Id);
                    t.Art.sprite = Codex.Art(shelf, t.Id);
                    t.Art.color = on || !Codex.Shadowed(shelf) ? Color.white : Dim;
                    t.Art.rectTransform.sizeDelta = shelf == Shelf.Gun || shelf == Shelf.Pair ? new Vector2(80f, 60f) : shelf == Shelf.Mark ? new Vector2(56f, 72f) : shelf == Shelf.Boss ? new Vector2(86f, 80f) : new Vector2(72f, 72f);
                    t.Gem.color = on ? Codex.Tone(shelf, t.Id) : new Color(Brown.r, Brown.g, Brown.b, 0.25f);
                    t.New.enabled = Codex.IsFresh(shelf, t.Id);
                }
                for (int i = 0; i < _tabs.Count; i++)
                {
                    _tabs[i].Num.text = $"{Codex.Count((Shelf)i)}/{Codex.Total((Shelf)i)}";
                    _tabs[i].New.enabled = i != _shelf && Codex.AnyFresh((Shelf)i);
                }
                _total.text = $"全书点亮 {Codex.CountAll} / {Codex.TotalAll}";
            }

            int id = all[_at];
            bool known = Codex.Lit(shelf, id);
            Codex.Look(shelf, id);
            foreach (Tile t in _tiles) if (t.Id == id) t.New.enabled = false;
            Codex.Describe(shelf, id, out string name, out string meta, out string text);
            _name.text = name;
            _name.fontSize = name.Length > 11 ? 42 : 54;
            _name.color = known ? Ink : new Color(Ink.r, Ink.g, Ink.b, 0.55f);
            _meta.text = meta;
            bool two = meta.IndexOf('\n') >= 0;
            _meta.rectTransform.anchoredPosition = new Vector2(0f, two ? -150f : -156f);
            _seal.rectTransform.anchoredPosition = new Vector2(0f, two ? -194f : -168f);
            _text.rectTransform.anchoredPosition = new Vector2(0f, two ? -294f : -268f);
            _text.color = known ? Ink : Brown;
            _text.text = CrucibleUIBuilder.Fit(_text, text, 26, 19);
            _big.sprite = Codex.Art(shelf, id);
            _big.color = known || !Codex.Shadowed(shelf) ? Color.white : Dim;
            _bigB.gameObject.SetActive(shelf == Shelf.Pair);
            if (shelf == Shelf.Pair)
            {
                GunPairs.Pair p = GunPairs.All[id];
                bool a = known || Codex.Lit(Shelf.Gun, p.A), b = known || Codex.Lit(Shelf.Gun, p.B);
                _big.color = a ? Color.white : Dim;
                _big.rectTransform.sizeDelta = new Vector2(260f, 130f);
                _big.rectTransform.anchoredPosition = new Vector2(-16f, 232f);
                _bigB.sprite = PixelArtFactory.GetWeaponSprite(WeaponCatalog.Get(p.B));
                _bigB.color = b ? Color.white : Dim;
                _bigB.rectTransform.anchoredPosition = new Vector2(16f, 88f);
            }
            else
            {
                _big.rectTransform.sizeDelta = shelf == Shelf.Gun ? new Vector2(300f, 200f) : shelf == Shelf.Relic ? new Vector2(190f, 190f) : shelf == Shelf.Page ? new Vector2(230f, 230f) : shelf == Shelf.Boss ? new Vector2(400f, 386f) : shelf == Shelf.Mark ? new Vector2(228f, 304f) : new Vector2(270f, 270f);
                _big.rectTransform.anchoredPosition = new Vector2(0f, 158f);
            }
            _show = 0f;
        }

        private void Update()
        {
            float dt = Mathf.Min(GameFeel.RealDt, 0.05f);
            _age += dt;
            if (Time.frameCount > _readyFrame) Navigate();
            Paint(dt);
        }

        private void Navigate()
        {
            if (Keys.Down(KeyCode.RightArrow) || Keys.Down(KeyCode.D)) Go(_at + 1);
            if (Keys.Down(KeyCode.LeftArrow) || Keys.Down(KeyCode.A)) Go(_at - 1);
            if (Keys.Down(KeyCode.DownArrow) || Keys.Down(KeyCode.S)) Go(_at + Cols);
            if (Keys.Down(KeyCode.UpArrow) || Keys.Down(KeyCode.W)) Go(_at - Cols);
            if (Keys.UsingPad ? Keys.Down(KeyCode.LeftShift) : Input.GetKeyDown(KeyCode.Q)) Turn(_shelf - 1, -1);
            if (Keys.UsingPad ? Keys.Down(KeyCode.X) : Input.GetKeyDown(KeyCode.E)) Turn(_shelf + 1, -1);

            bool moved = (Input.mousePosition - _mouse).sqrMagnitude > 1f, click = Input.GetMouseButtonDown(0);
            _mouse = Input.mousePosition;
            if (Keys.UsingPad) return;
            if (Mathf.Abs(Input.mouseScrollDelta.y) > 0.1f) Go(_at + (Input.mouseScrollDelta.y > 0f ? -Per : Per));
            if (!moved && !click) return;
            if (click)
            {
                for (int i = 0; i < _tabs.Count; i++) if (Over(_tabs[i].Rt) && i != _shelf) { Turn(i, -1); return; }
                if (Over(_page.rectTransform) && RectTransformUtility.ScreenPointToLocalPointInRectangle(_page.rectTransform, Input.mousePosition, null, out Vector2 at)) { Go(_at + (at.x < 0f ? -Per : Per)); return; }
            }
            for (int i = 0; i < Per; i++) if (_tiles[i].Id >= 0 && Over(_tiles[i].Rt)) { Go(_shownPage * Per + i); return; }
        }

        private static bool Over(RectTransform rt) => rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, Input.mousePosition, null);

        private void Paint(float dt)
        {
            float a = Mathf.Clamp01(_age / 0.22f), e = 1f - Mathf.Pow(1f - a, 3f);
            _group.alpha = a;
            _book.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, e);
            _book.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-1.4f, 0f, e));
            _turn = Mathf.Min(1f, _turn + dt * 5.5f);
            _show = Mathf.Min(1f, _show + dt * 7f);
            float t = 1f - Mathf.Pow(1f - _turn, 3f), s = 1f - Mathf.Pow(1f - _show, 3f);
            _left.anchoredPosition = new Vector2(-380f + (1f - t) * 46f * _turnDir, 0f);
            _rightGroup.alpha = 0.35f + 0.65f * s;
            _big.rectTransform.localScale = Vector3.one * (0.93f + 0.07f * s + Mathf.Sin(Time.unscaledTime * 1.7f) * 0.008f);
            _big.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (1f - s) * -4f + Mathf.Sin(Time.unscaledTime * 1.1f) * 0.8f);
            int sel = _at - _shownPage * Per;
            Sprite off = Resources.Load<Sprite>("UI/book_tile"), on = Resources.Load<Sprite>("UI/book_tile_on");
            for (int i = 0; i < Per; i++)
            {
                Tile q = _tiles[i];
                if (q.Id < 0) continue;
                q.On = Mathf.MoveTowards(q.On, i == sel ? 1f : 0f, dt * 9f);
                q.Back.sprite = i == sel ? on : off;
                q.Rt.localScale = Vector3.one * (1f + 0.09f * q.On);
                if (i == sel) q.Rt.SetAsLastSibling();
                q.New.rectTransform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.unscaledTime * 5f));
            }
            for (int i = 0; i < _tabs.Count; i++)
            {
                Tab b = _tabs[i];
                b.On = Mathf.MoveTowards(b.On, i == _shelf ? 1f : 0f, dt * 7f);
                b.Rt.anchoredPosition = new Vector2(-880f - 14f * b.On, 330f - i * 100f);
                b.Back.color = Color.Lerp(new Color(0.40f, 0.30f, 0.36f), new Color(0.86f, 0.36f, 0.22f), b.On);
                Color w = Color.Lerp(new Color(0.86f, 0.80f, 0.78f), Color.white, b.On);
                b.Name.color = b.Num.color = w;
                b.Icon.color = w;
            }
        }
    }
}
