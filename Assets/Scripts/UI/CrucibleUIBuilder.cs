using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 暗黑鎏金像素风 (Gilded Obsidian & Ember) uGUI 主题与组件构建器。
    /// 统一管理高清动态中文字体、9-Slice像素描边面板、悬停变色按钮、描边阴影文字与Canvas自适应缩放。
    /// </summary>
    public static class CrucibleUIBuilder
    {
        private static Font _cjkFont;

        // 核心配色规范
        public static readonly Color ObsidianBg = new Color(0.055f, 0.047f, 0.090f, 0.94f);
        public static readonly Color ObsidianGlass = new Color(0.070f, 0.062f, 0.115f, 0.86f);
        public static readonly Color CardDark = new Color(0.105f, 0.095f, 0.165f, 0.96f);
        public static readonly Color CardSelectedFill = new Color(0.20f, 0.145f, 0.16f, 0.98f);
        public static readonly Color GoldTrim = new Color(0.83f, 0.63f, 0.25f, 1f);
        public static readonly Color GoldBright = new Color(1.00f, 0.86f, 0.42f, 1f);
        public static readonly Color SlateTrim = new Color(0.28f, 0.26f, 0.42f, 1f);
        public static readonly Color TextPrimary = new Color(0.95f, 0.94f, 0.97f, 1f);
        public static readonly Color TextMuted = new Color(0.68f, 0.67f, 0.78f, 1f);
        public static readonly Color CyanGlow = new Color(0.32f, 0.90f, 1.00f, 1f);
        public static readonly Color EmeraldFill = new Color(0.12f, 0.50f, 0.32f, 1f);
        public static readonly Color EmberFill = new Color(0.72f, 0.24f, 0.18f, 1f);

        public static Font GetFont()
        {
            if (_cjkFont != null) return _cjkFont;
            string[] preferred =
            {
                "PingFang SC",
                "Hiragino Sans GB",
                "Heiti SC",
                "STHeiti",
                "Microsoft YaHei",
                "Microsoft YaHei UI",
                "DengXian",
                "SimHei",
                "Arial Unicode MS",
                "Arial"
            };
            _cjkFont = Font.CreateDynamicFontFromOSFont(preferred, 24);
            if (_cjkFont == null)
                _cjkFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _cjkFont;
        }

        private static Font _titleFont;
        public static Font GetTitleFont()
        {
            if (_titleFont == null)
                _titleFont = Font.CreateDynamicFontFromOSFont(new[] { "Songti SC", "STSong", "STZhongsong", "SimSun", "Microsoft YaHei", "PingFang SC" }, 48);
            return _titleFont != null ? _titleFont : GetFont();
        }

        private static Sprite _softGlow;
        public static Sprite SoftGlow
        {
            get
            {
                if (_softGlow != null) return _softGlow;
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f)) / 63.5f;
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 1.7f)));
                    }
                tex.Apply();
                _softGlow = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                return _softGlow;
            }
        }

        public static Sprite FrameObsidianGold =>
            PixelArtFactory.GetUiFrameSprite("obsidian_gold", ObsidianBg, new Color(0.03f, 0.02f, 0.05f, 0.98f), GoldTrim, GoldBright);

        public static Sprite FrameHudGlass =>
            PixelArtFactory.GetUiFrameSprite("hud_glass", ObsidianGlass, new Color(0.03f, 0.02f, 0.05f, 0.92f), new Color(0.56f, 0.44f, 0.24f, 0.92f), GoldBright);

        public static Sprite FrameCardIdle =>
            PixelArtFactory.GetUiFrameSprite("card_idle", CardDark, new Color(0.04f, 0.03f, 0.07f, 0.98f), SlateTrim, new Color(0.45f, 0.42f, 0.62f));

        public static Sprite FrameCardSelected =>
            PixelArtFactory.GetUiFrameSprite("card_sel", CardSelectedFill, new Color(0.06f, 0.04f, 0.05f, 1f), GoldBright, Color.white);

        public static Sprite FrameBtnEmerald =>
            PixelArtFactory.GetUiFrameSprite("btn_emerald", EmeraldFill, new Color(0.04f, 0.14f, 0.08f, 1f), new Color(0.36f, 0.92f, 0.58f), GoldBright);

        public static Sprite FrameBtnEmber =>
            PixelArtFactory.GetUiFrameSprite("btn_ember", EmberFill, new Color(0.18f, 0.05f, 0.04f, 1f), new Color(1f, 0.62f, 0.28f), GoldBright);

        public static Sprite FrameBtnSlate =>
            PixelArtFactory.GetUiFrameSprite("btn_slate", new Color(0.16f, 0.15f, 0.25f, 0.98f), new Color(0.05f, 0.04f, 0.08f, 1f), new Color(0.40f, 0.38f, 0.58f), GoldTrim);

        public static Canvas CreateRootCanvas(Transform parent)
        {
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>().sendNavigationEvents = false; // 键盘和手柄的选择由 PadFocus 管，免得空格又点一次上回点过的按钮
                es.AddComponent<StandaloneInputModule>();
                Object.DontDestroyOnLoad(es);
            }

            GameObject go = new GameObject("CrucibleUICanvas");
            go.transform.SetParent(parent, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            canvas.sortingOrder = 200;

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return rt;
        }

        public static RectTransform StretchRect(string name, Transform parent, float padLeft = 0f, float padBottom = 0f, float padRight = 0f, float padTop = 0f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padLeft, padBottom);
            rt.offsetMax = new Vector2(-padRight, -padTop);
            return rt;
        }

        public static Image CreateSlicedPanel(string name, Transform parent, Sprite frameSprite, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            RectTransform rt = CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = frameSprite;
            img.type = Image.Type.Sliced;
            return img;
        }

        public static Image CreateSpriteIcon(string name, Transform parent, Sprite sprite, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool preserveAspect = true)
        {
            RectTransform rt = CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = preserveAspect;
            img.raycastTarget = false;
            return img;
        }

        public static Text CreateText(string name, Transform parent, string content, int fontSize, Color color,
            TextAnchor align, FontStyle style, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool addOutline = false)
        {
            RectTransform rt = CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
            Text txt = rt.gameObject.AddComponent<Text>();
            txt.font = GetFont();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.fontStyle = style;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.lineSpacing = 1.18f;
            txt.raycastTarget = false;

            Shadow sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.82f);
            sh.effectDistance = new Vector2(1.4f, -1.4f);

            if (addOutline)
            {
                Outline ol = rt.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(0.03f, 0.02f, 0.05f, 0.92f);
                ol.effectDistance = new Vector2(1.2f, -1.2f);
            }
            return txt;
        }

        private const string NotAtStart = "，。！？、；：…—”’」』）》】,.!?;:)%";
        private const string NotAtEnd = "“‘「『（《【(";

        /// <summary>按中文排版规矩折行：标点不落在行首，左引号不留在行尾。文字框要先有尺寸。</summary>
        public static string Kinsoku(Text t, string s)
        {
            Vector2 box = t.rectTransform.rect.size;
            if (string.IsNullOrEmpty(s) || box.x < 40f) return s;
            var gen = new TextGenerator();
            TextGenerationSettings set = t.GetGenerationSettings(box);
            for (int guard = 0; guard < 16; guard++)
            {
                gen.Populate(s, set);
                int cut = -1;
                for (int i = 1; i < gen.lineCount && cut < 0; i++)
                {
                    int at = SkipTags(s, gen.lines[i].startCharIdx), prev = Before(s, at);
                    if (at >= s.Length || prev < 0 || s[prev] == '\n' || s[at] == '\n') continue;
                    if (NotAtStart.IndexOf(s[at]) < 0 && NotAtEnd.IndexOf(s[prev]) < 0) continue;
                    // 往回退，直到断点前后都合规
                    int floor = gen.lines[i - 1].startCharIdx;
                    cut = prev;
                    while (cut > floor)
                    {
                        int left = Before(s, cut);
                        if (left <= floor) break;
                        if (NotAtStart.IndexOf(s[cut]) < 0 && NotAtEnd.IndexOf(s[left]) < 0) break;
                        cut = left;
                    }
                    if (cut <= floor) cut = -1;
                }
                if (cut < 0) return s;
                s = s.Insert(cut, "\n");
            }
            return s;
        }

        /// <summary>在装得下的前提下用最大的字号，并按中文规矩折好行。</summary>
        public static string Fit(Text t, string s, int max, int min)
        {
            Vector2 box = t.rectTransform.rect.size;
            string done = s;
            var gen = new TextGenerator();
            for (int size = max; size >= min; size--)
            {
                t.fontSize = size;
                done = Kinsoku(t, s);
                if (gen.GetPreferredHeight(done, t.GetGenerationSettings(box)) / t.pixelsPerUnit <= box.y) break;
            }
            return Unwidow(gen, t.GetGenerationSettings(box), done, s);
        }

        /// <summary>
        /// 一段话最后只剩一两个字单独占一行时，把上一行的断点往前挪：优先挪到标点后面，否则多带三个字下来。
        /// src 是没插过换行的原文，用来分清哪些换行是作者写的、哪些是排版时插的。
        /// </summary>
        private static string Unwidow(TextGenerator gen, TextGenerationSettings set, string s, string src)
        {
            for (int guard = 0; guard < 8; guard++)
            {
                gen.Populate(s, set);
                var soft = new bool[s.Length + 1];
                for (int a = 0, b = 0; a < s.Length; a++)
                    if (s[a] == '\n' && (b >= src.Length || src[b] != '\n')) soft[a] = true; else b++;
                bool moved = false;
                for (int i = 1; i < gen.lineCount && !moved; i++)
                {
                    int from = gen.lines[i].startCharIdx, to = i + 1 < gen.lineCount ? gen.lines[i + 1].startCharIdx : s.Length, top = gen.lines[i - 1].startCharIdx;
                    if (from <= 0 || from >= s.Length || (s[from - 1] == '\n' && !soft[from - 1])) continue; // 作者自己另起的一段
                    if (to < s.Length && (s[to - 1] != '\n' || soft[to - 1])) continue;                        // 不是段尾
                    if (Glyphs(s, from, to) > 3) continue;
                    bool own = s[from - 1] == '\n';
                    int end = own ? from - 1 : from, at = end, best = -1, spare = -1;
                    for (int back = 1; back <= 10; back++)
                    {
                        int left = Before(s, at);
                        if (left <= top + 3) break;
                        at = left;
                        int prev = Before(s, at);
                        if (NotAtStart.IndexOf(s[at]) >= 0 || NotAtEnd.IndexOf(s[prev]) >= 0) continue;
                        if (back >= 2 && "，。！？；：、—…".IndexOf(s[prev]) >= 0) { best = at; break; }
                        if (back >= 3 && spare < 0) spare = at;
                    }
                    if (best < 0) best = spare;
                    if (best < 0) continue;
                    if (own) s = s.Remove(from - 1, 1);
                    s = s.Insert(best, "\n");
                    moved = true;
                }
                if (!moved) break;
            }
            return s;
        }

        private static int Glyphs(string s, int from, int to)
        {
            int n = 0;
            for (int i = SkipTags(s, from); i < to; i = SkipTags(s, i + 1)) if (!char.IsWhiteSpace(s[i])) n++;
            return n;
        }

        private static int SkipTags(string s, int i)
        {
            while (i < s.Length && s[i] == '<') { int e = s.IndexOf('>', i); if (e < 0) break; i = e + 1; }
            return i;
        }

        private static int Before(string s, int i)
        {
            i--;
            while (i >= 0 && s[i] == '>') { int o = s.LastIndexOf('<', i); if (o < 0) break; i = o - 1; }
            return i;
        }

        public static Button CreateStyledButton(string name, Transform parent, string label, int fontSize, Sprite bgSprite,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, out Text labelText)
        {
            Image bg = CreateSlicedPanel(name, parent, bgSprite, anchorMin, anchorMax, pivot, pos, size);
            Button btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.16f, 1.14f, 1.08f, 1f);
            cb.pressedColor = new Color(0.80f, 0.78f, 0.75f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            RectTransform lblRt = StretchRect("Label", bg.transform, 10f, 4f, 10f, 4f);
            labelText = lblRt.gameObject.AddComponent<Text>();
            labelText.font = GetFont();
            labelText.text = label;
            labelText.fontSize = fontSize;
            labelText.fontStyle = FontStyle.Bold;
            labelText.alignment = TextAnchor.MiddleCenter;
            labelText.color = TextPrimary;
            labelText.raycastTarget = false;
            labelText.verticalOverflow = VerticalWrapMode.Overflow;

            Shadow sh = lblRt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(1.3f, -1.3f);

            if (onClick != null)
            {
                btn.onClick.AddListener(() =>
                {
                    ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.35f, 1.15f);
                    onClick.Invoke();
                });
            }
            return btn;
        }
    }
}
