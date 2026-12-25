using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>读残页：一张烧过边的纸，背面画着两样东西，读完就点亮进图鉴。按任意确认键收起来。</summary>
    public class NotePage : MonoBehaviour
    {
        public static NotePage Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.gameObject.activeSelf;

        private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
        private static readonly Color Ink = new Color(0.12f, 0.085f, 0.145f), Brown = new Color(0.42f, 0.28f, 0.18f);

        private RectTransform _paper, _row;
        private CanvasGroup _group, _rowGroup;
        private Text _title, _text, _sign, _back;
        private Image _doodle;
        private readonly Image[] _found = new Image[2];
        private readonly Text[] _names = new Text[2];
        private float _age, _shut = -1f;
        private int _readyFrame;
        private bool _any;

        public static void Create(Transform canvas)
        {
            RectTransform rt = CrucibleUIBuilder.StretchRect("NotePage", canvas);
            Instance = rt.gameObject.AddComponent<NotePage>();
            Instance.Build(rt);
            rt.gameObject.SetActive(false);
        }

        private void Build(RectTransform rt)
        {
            _group = rt.gameObject.AddComponent<CanvasGroup>();
            rt.gameObject.AddComponent<Image>().color = new Color(0.030f, 0.020f, 0.045f, 0.78f);
            _paper = CrucibleUIBuilder.CreateRect("Paper", rt, Mid, Mid, Mid, new Vector2(0f, 6f), new Vector2(760f, 900f));
            CrucibleUIBuilder.CreateSpriteIcon("Sheet", _paper, Resources.Load<Sprite>("UI/note"), Mid, Mid, Mid, Vector2.zero, new Vector2(760f, 900f), false);
            _title = Word("Title", _paper, 62, Ink, TextAnchor.MiddleCenter, new Vector2(0f, 338f), new Vector2(620f, 86f));
            _title.font = CrucibleUIBuilder.GetTitleFont();
            _title.lineSpacing = 1f;
            _text = Word("Text", _paper, 30, Ink, TextAnchor.UpperLeft, new Vector2(4f, 84f), new Vector2(588f, 320f));
            _text.lineSpacing = 1.42f;
            _sign = Word("Sign", _paper, 27, Brown, TextAnchor.MiddleRight, new Vector2(4f, -132f), new Vector2(560f, 44f));
            _doodle = CrucibleUIBuilder.CreateSpriteIcon("Doodle", _paper, null, Mid, Mid, Mid, new Vector2(-196f, -78f), new Vector2(196f, 196f));
            _row = CrucibleUIBuilder.CreateRect("Found", _paper, Mid, Mid, Mid, new Vector2(0f, -272f), new Vector2(560f, 210f));
            _rowGroup = _row.gameObject.AddComponent<CanvasGroup>();
            _back = Word("Back", _row, 23, Brown, TextAnchor.MiddleCenter, new Vector2(0f, 88f), new Vector2(560f, 34f));
            _back.text = "—　背面画着　—";
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -120f : 120f;
                _found[i] = CrucibleUIBuilder.CreateSpriteIcon("Art", _row, null, Mid, Mid, Mid, new Vector2(x, 16f), new Vector2(112f, 104f));
                _names[i] = Word("Name", _row, 23, Ink, TextAnchor.MiddleCenter, new Vector2(x, -56f), new Vector2(236f, 34f));
            }
        }

        private static Text Word(string n, Transform p, int size, Color c, TextAnchor a, Vector2 at, Vector2 box)
        {
            Text t = CrucibleUIBuilder.CreateText(n, p, "", size, c, a, FontStyle.Normal, Mid, Mid, Mid, at, box);
            Shadow sh = t.GetComponent<Shadow>();
            if (sh != null) sh.enabled = false;
            return t;
        }

        public void Open(int page, List<(Shelf on, int id)> found)
        {
            OldPages.Page p = OldPages.All[page];
            _title.text = p.Title;
            _text.text = CrucibleUIBuilder.Kinsoku(_text, p.Text);
            _sign.text = "—— " + p.Sign;
            _doodle.sprite = Resources.Load<Sprite>("UI/page_" + page);
            _any = found.Count > 0;
            _row.gameObject.SetActive(_any);
            for (int i = 0; i < 2; i++)
            {
                bool on = i < found.Count;
                _found[i].gameObject.SetActive(on);
                _names[i].gameObject.SetActive(on);
                if (!on) continue;
                _found[i].sprite = Codex.Art(found[i].on, found[i].id);
                Codex.Describe(found[i].on, found[i].id, out string name, out _, out _);
                _names[i].text = name;
            }
            if (GameManager.Instance != null) GameManager.Instance.IsPaused = true;
            gameObject.SetActive(true);
            _age = 0f;
            _shut = -1f;
            _readyFrame = Time.frameCount + 1;
            ProceduralAudioManager.Instance?.PlaySfx("hit_leaf", 1f, 0.7f);
            Paint();
        }

        public void Close()
        {
            SlashMenu.ClosedFrame = Time.frameCount;
            Keys.Eat();
            if (GameManager.Instance != null) GameManager.Instance.IsPaused = false;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            _age += Mathf.Min(GameFeel.RealDt, 0.05f);
            if (_shut >= 0f)
            {
                _shut += Mathf.Min(GameFeel.RealDt, 0.05f);
                if (_shut > 0.16f) { Close(); return; }
            }
            else if (_age > 0.4f && Time.frameCount > _readyFrame && (Keys.Down(KeyCode.E) || Keys.Down(KeyCode.Return) || Keys.Down(KeyCode.Space) || Keys.Down(KeyCode.Escape) || Input.GetMouseButtonDown(0)))
            {
                _shut = 0f;
                ProceduralAudioManager.Instance?.PlaySfx("hit_leaf", 0.7f, 1f);
            }
            Paint();
        }

        private void Paint()
        {
            float a = Mathf.Clamp01(_age / 0.26f), e = 1f - Mathf.Pow(1f - a, 3f), out_ = _shut < 0f ? 0f : Mathf.Clamp01(_shut / 0.16f);
            _group.alpha = a * (1f - out_);
            _paper.anchoredPosition = new Vector2(0f, 6f - (1f - e) * 90f - out_ * 60f);
            _paper.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(5f, -0.8f, e) + Mathf.Sin(Time.unscaledTime * 0.9f) * 0.25f);
            float r = Mathf.Clamp01((_age - 0.55f) / 0.35f);
            _rowGroup.alpha = r;
            for (int i = 0; i < 2; i++)
            {
                float k = Mathf.Clamp01((_age - 0.55f - i * 0.12f) / 0.3f), b = k - 1f;
                _found[i].rectTransform.localScale = Vector3.one * (k <= 0f ? 0f : 1f + 2.7f * b * b * b + 1.7f * b * b);
                _found[i].color = Color.Lerp(Ink, Color.white, Mathf.Clamp01((_age - 0.95f - i * 0.12f) / 0.4f)); // 从黑影变成彩色
            }
        }
    }
}
