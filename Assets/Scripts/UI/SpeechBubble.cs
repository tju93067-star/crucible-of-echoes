using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>头顶的纸片对话泡：弹出、逐字、停留、收起。挂在说话的人身上，一人一个。</summary>
    public class SpeechBubble : MonoBehaviour
    {
        private static Sprite _paper, _tail;
        private const float LineH = 0.25f, RowH = 0.355f; // 苹方的行距比字高宽得多
        private const int Wrap = 13;

        private SpriteRenderer _box, _tip;
        private TextMesh _tm;
        private string _full = "";
        private float _chars, _hold, _pop;
        private bool _closing;

        public bool Showing => _pop > 0.01f || _hold > 0f;
        public bool Typing => _hold > 0f && _chars < _full.Length;

        public static SpeechBubble Create(Transform owner, float height, int order = SortingOrders.FloatingText + 1)
        {
            var go = new GameObject("SpeechBubble");
            go.transform.SetParent(owner, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            var b = go.AddComponent<SpeechBubble>();
            b.Build(order);
            return b;
        }

        private void Build(int order)
        {
            if (_paper == null) MakeSprites();
            _box = Child("Paper").AddComponent<SpriteRenderer>();
            _box.sprite = _paper;
            _box.drawMode = SpriteDrawMode.Sliced;
            _box.sortingOrder = order;
            _tip = Child("Tail").AddComponent<SpriteRenderer>();
            _tip.sprite = _tail;
            _tip.sortingOrder = order + 1;
            if (AtmosphereController.Instance != null) _box.sharedMaterial = _tip.sharedMaterial = AtmosphereController.Instance.UnlitSprite;

            GameObject t = Child("Text");
            _tm = t.AddComponent<TextMesh>();
            _tm.font = CrucibleUIBuilder.GetFont();
            _tm.anchor = TextAnchor.UpperLeft;
            _tm.color = new Color(0.10f, 0.07f, 0.13f);
            _tm.lineSpacing = 1f;
            _tm.fontStyle = FontStyle.Bold;
            var mr = t.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _tm.font.material;
            mr.sortingOrder = order + 2;
            WorldText.Fit(_tm, LineH);
            transform.localScale = Vector3.zero;
        }

        private GameObject Child(string n)
        {
            var g = new GameObject(n);
            g.transform.SetParent(transform, false);
            return g;
        }

        private bool _asked;

        /// <summary>asked：玩家自己走过去找人说话，关了文字也要说。</summary>
        public void Say(string line, float hold = 0f, bool asked = false)
        {
            if (string.IsNullOrEmpty(line) || (!ScreenText.On && !asked)) return;
            _asked = asked;
            line = line.Trim('「', '」');
            // 按宽度折行；标点不放在行首
            var sb = new System.Text.StringBuilder();
            int col = 0, widest = 0, rows = 1, want = Mathf.CeilToInt(line.Length / (float)Wrap);
            int wrap = Mathf.Min(Wrap, Mathf.CeilToInt(line.Length / (float)want)); // 每行差不多长，不甩单字
            foreach (char ch in line)
            {
                if (col >= wrap && "，。！？、…：”".IndexOf(ch) < 0) { sb.Append('\n'); rows++; col = 0; }
                sb.Append(ch);
                col++;
                widest = Mathf.Max(widest, col);
            }
            _full = sb.ToString();
            _chars = 0f;
            _hold = hold > 0f ? hold : 1.6f + line.Length * 0.11f;
            _closing = false;
            float w = widest * LineH * 1.02f + 0.36f, h = rows * RowH + 0.24f;
            _box.size = new Vector2(w, h);
            _box.transform.localPosition = new Vector3(0f, h * 0.5f + 0.12f, 0f);
            _tm.transform.localPosition = new Vector3(-w * 0.5f + 0.18f, h + 0.02f, 0f);
            _tm.text = "";
        }

        public void Dismiss() { _hold = 0f; _closing = true; }

        private void LateUpdate()
        {
            float dt = Mathf.Min(GameFeel.RealDt, 0.05f);
            if (_hold > 0f && !ScreenText.On && !_asked) Dismiss();
            if (_hold > 0f)
            {
                _pop = Mathf.Min(1f, _pop + dt * 6.5f);
                if (_chars < _full.Length)
                {
                    int was = (int)_chars;
                    _chars = Mathf.Min(_full.Length, _chars + dt * 26f);
                    if ((int)_chars != was) _tm.text = _full.Substring(0, (int)_chars);
                }
                else _hold -= dt;
                if (_hold <= 0f) _closing = true;
            }
            else if (_closing) _pop = Mathf.Max(0f, _pop - dt * 8f);

            float g = _pop - 1f, s = _hold > 0f && _pop < 1f ? 1f + 2.7f * g * g * g + 1.7f * g * g : _pop;
            transform.localScale = Vector3.one * Mathf.Max(0f, s);
        }

        private static void MakeSprites()
        {
            Color ink = new Color(0.086f, 0.067f, 0.122f), paper = new Color(0.955f, 0.905f, 0.80f), shade = new Color(0.86f, 0.78f, 0.65f), none = new Color(ink.r, ink.g, ink.b, 0f);
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    int e = Mathf.Min(Mathf.Min(x, 15 - x), Mathf.Min(y, 15 - y));
                    int corner = Mathf.Min(x, 15 - x) + Mathf.Min(y, 15 - y);
                    t.SetPixel(x, y, corner < 2 ? none : (e == 0 || corner == 2 ? ink : (y == 1 ? shade : paper)));
                }
            t.Apply();
            _paper = Sprite.Create(t, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect, new Vector4(5, 5, 5, 5));

            var u = new Texture2D(9, 6, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 6; y++)
                for (int x = 0; x < 9; x++)
                {
                    int d = Mathf.Abs(x - 4), half = y - 1;
                    u.SetPixel(x, y, d <= half - 1 ? (y == 5 ? paper : paper) : (d <= half + 0 && y > 0 || d == 0 && y == 0 ? ink : none));
                }
            u.Apply();
            _tail = Sprite.Create(u, new Rect(0, 0, 9, 6), new Vector2(0.5f, 0f), 32f);
        }
    }
}
