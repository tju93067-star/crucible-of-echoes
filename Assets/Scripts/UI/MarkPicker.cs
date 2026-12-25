using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>三选一：器灵之火里浮出三张版画，挑一枚炉印烙在身上。Esc 可以先不选，火会一直留着。</summary>
    public class MarkPicker : MonoBehaviour
    {
        public static MarkPicker Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.gameObject.activeSelf;

        private class Card
        {
            public RectTransform Rt, Edge;
            public RawImage Art;
            public Image Trim, Shade, Flash;
            public Text Name, Line, Key;
            public CanvasGroup Group;
            public MarkDefinition Def;
            public float On;
            public float Tilt;
        }

        private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
        private static readonly Color Cream = new Color(0.98f, 0.94f, 0.86f);
        private const float Gap = 460f, CardW = 351f, CardH = 468f;

        private readonly List<Card> _cards = new List<Card>();
        private Image _back, _slashA, _slashB, _reCoin;
        private Text _title, _reroll;
        private RectTransform _reRt;
        private CanvasGroup _group;
        private InteractableProp _from;
        private int _sel = -1, _chosen = -1, _readyFrame, _count;
        private float _age, _pickAge;
        private Vector3 _mouse;

        public static Color SuitColor(MarkSuit s) => s switch
        {
            MarkSuit.Echo => new Color(0.36f, 0.78f, 0.92f),
            MarkSuit.Gun => new Color(0.93f, 0.58f, 0.22f),
            MarkSuit.Element => new Color(0.36f, 0.78f, 0.56f),
            _ => new Color(0.72f, 0.48f, 0.86f)
        };

        public static Texture2D Picture(MarkDefinition d) => Resources.Load<Texture2D>("Marks/mark_" + d.Art);
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> Faces = new System.Collections.Generic.Dictionary<string, Sprite>();
        public static Sprite Face(MarkDefinition d)
        {
            if (Faces.TryGetValue(d.Art, out Sprite s) && s != null) return s;
            Texture2D t = Picture(d);
            return Faces[d.Art] = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        public static void Create(Transform canvas)
        {
            RectTransform rt = CrucibleUIBuilder.StretchRect("MarkPicker", canvas);
            Instance = rt.gameObject.AddComponent<MarkPicker>();
            Instance.Build(rt);
            rt.gameObject.SetActive(false);
        }

        private void Build(RectTransform rt)
        {
            _group = rt.gameObject.AddComponent<CanvasGroup>();
            _back = rt.gameObject.AddComponent<Image>();
            _back.color = new Color(0.030f, 0.022f, 0.050f, 0.88f);
            Sprite slash = Resources.Load<Sprite>("UI/boss_slash");
            _slashB = CrucibleUIBuilder.CreateSpriteIcon("SlashColor", rt, slash, Mid, Mid, Mid, new Vector2(12f, 420f), new Vector2(760f, 168f), false);
            _slashB.color = new Color(0.86f, 0.30f, 0.16f);
            _slashA = CrucibleUIBuilder.CreateSpriteIcon("SlashInk", rt, slash, Mid, Mid, Mid, new Vector2(0f, 430f), new Vector2(740f, 156f), false);
            _slashA.color = new Color(0.075f, 0.055f, 0.105f, 1f);
            _title = CrucibleUIBuilder.CreateText("Title", rt, "选一枚炉印", 72, Cream, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(0f, 432f), new Vector2(800f, 110f));
            _title.font = CrucibleUIBuilder.GetTitleFont();
            _title.lineSpacing = 1f;

            for (int i = 0; i < 3; i++)
            {
                var c = new Card { Rt = CrucibleUIBuilder.CreateRect("Card", rt, Mid, Mid, Mid, Vector2.zero, new Vector2(CardW + 40f, 720f)) };
                c.Group = c.Rt.gameObject.AddComponent<CanvasGroup>();
                c.Edge = CrucibleUIBuilder.CreateRect("Edge", c.Rt, Mid, Mid, Mid, new Vector2(0f, 96f), new Vector2(CardW, CardH));
                c.Shade = Plain("Shade", c.Edge, new Vector2(10f, -12f), new Vector2(CardW + 6f, CardH + 6f), new Color(0f, 0f, 0f, 0.55f));
                c.Trim = Plain("Trim", c.Edge, Vector2.zero, new Vector2(CardW + 12f, CardH + 12f), Color.white);
                RectTransform art = CrucibleUIBuilder.CreateRect("Art", c.Edge, Mid, Mid, Mid, Vector2.zero, new Vector2(CardW, CardH));
                c.Art = art.gameObject.AddComponent<RawImage>();
                c.Art.raycastTarget = false;
                c.Flash = Plain("Flash", c.Edge, Vector2.zero, new Vector2(CardW + 12f, CardH + 12f), Color.clear);
                c.Name = CrucibleUIBuilder.CreateText("Name", c.Rt, "", 50, Cream, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(0f, -196f), new Vector2(CardW + 40f, 66f));
                c.Name.font = CrucibleUIBuilder.GetTitleFont();
                c.Name.lineSpacing = 1f;
                c.Line = CrucibleUIBuilder.CreateText("Line", c.Rt, "", 28, new Color(0.88f, 0.84f, 0.80f), TextAnchor.UpperCenter, FontStyle.Normal, Mid, Mid, new Vector2(0.5f, 1f), new Vector2(0f, -238f), new Vector2(CardW + 24f, 120f));
                c.Key = CrucibleUIBuilder.CreateText("Key", c.Rt, (i + 1).ToString(), 26, new Color(0.70f, 0.66f, 0.72f), TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, new Vector2(-CardW * 0.5f + 14f, -196f), new Vector2(60f, 40f));
                _cards.Add(c);
            }

            _reRt = CrucibleUIBuilder.CreateRect("Reroll", rt, Mid, Mid, Mid, new Vector2(0f, -446f), new Vector2(360f, 64f));
            _reCoin = CrucibleUIBuilder.CreateSpriteIcon("Coin", _reRt, PixelArtFactory.GetHudIconSprite("coin"), Mid, Mid, Mid, new Vector2(58f, 0f), new Vector2(44f, 44f));
            _reroll = CrucibleUIBuilder.CreateText("Text", _reRt, "", 30, Cream, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, Vector2.zero, new Vector2(360f, 60f));
        }

        private static Image Plain(string name, Transform parent, Vector2 at, Vector2 size, Color c)
        {
            var img = CrucibleUIBuilder.CreateRect(name, parent, Mid, Mid, Mid, at, size).gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>同一团火每次打开都是同样的三张，不能靠反复开关来换。</summary>
        public void Open(InteractableProp from)
        {
            if (from.Offer == null || from.Offer.Count == 0) from.Offer = Marks.Roll(Vows.On(Vow.Blind) ? 2 : 3);
            _from = from;
            if (GameManager.Instance != null) GameManager.Instance.IsPaused = true;
            gameObject.SetActive(true);
            _group.alpha = 1f;
            _readyFrame = Time.frameCount + 1;
            _mouse = Input.mousePosition;
            ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.6f, 0.8f);
            Deal();
        }

        private int Price => 12 + 12 * _from.Rerolls;

        private void Deal()
        {
            _age = 0f;
            _chosen = -1;
            _sel = -1;
            _count = _from.Offer.Count;
            for (int i = 0; i < _cards.Count; i++)
            {
                Card c = _cards[i];
                bool live = i < _count;
                c.Rt.gameObject.SetActive(live);
                if (!live) continue;
                c.Def = _from.Offer[i];
                c.Art.texture = Picture(c.Def);
                c.Name.text = c.Def.NameCn;
                c.Line.text = CrucibleUIBuilder.Kinsoku(c.Line, c.Def.Text);
                c.On = 0f;
                c.Tilt = Random.Range(-1.6f, 1.6f) + (i - (_count - 1) * 0.5f) * -1.2f;
                c.Flash.color = Color.clear;
                c.Group.alpha = 0f;
            }
            _reroll.text = $"R  换一批　　 {Price}";
            _reRt.gameObject.SetActive(!Vows.On(Vow.Blind));
            Paint(0f);
        }

        private void Close()
        {
            SlashMenu.ClosedFrame = Time.frameCount;
            Keys.Eat();
            if (GameManager.Instance != null) GameManager.Instance.IsPaused = false;
            gameObject.SetActive(false);
        }

        /// <summary>选定第几张。</summary>
        public void Pick(int i)
        {
            if (_chosen >= 0 || i < 0 || i >= _count) return;
            Keys.Eat();
            _chosen = _sel = i;
            _pickAge = 0f;
            Marks.Take(_cards[i].Def);
            ProceduralAudioManager.Instance?.PlaySfx("crit_hit", 0.7f, 0.7f);
            ProceduralAudioManager.Instance?.PlaySfx("reload_ok", 0.8f, 0.7f);
        }

        private void Reroll()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || Vows.On(Vow.Blind) || gm.CrucibleShards < Price) { ProceduralAudioManager.Instance?.PlaySfx("deny", 0.5f); return; }
            gm.SpendShards(Price);
            _from.Rerolls++;
            _from.Offer = Marks.Roll(Vows.On(Vow.Blind) ? 2 : 3);
            ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.7f, 0.9f);
            Deal();
            _age = 0.12f;
        }

        private void Update()
        {
            float dt = Mathf.Min(GameFeel.RealDt, 0.05f);
            _age += dt;
            if (_chosen >= 0)
            {
                _pickAge += dt;
                Paint(dt);
                if (_pickAge < 0.62f) return;
                InteractableProp used = _from;
                Close();
                if (used != null) used.MarkTaken();
                return;
            }
            if (_age > 0.22f && Time.frameCount > _readyFrame) Navigate();
            if (gameObject.activeSelf) Paint(dt);
        }

        private void Navigate()
        {
            if (SlashMenu.ClosedFrame == Time.frameCount) return;
            int before = _sel, over = -1;
            for (int i = 0; i < _count; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(_cards[i].Rt, Input.mousePosition, null)) over = i;
            bool moved = (Input.mousePosition - _mouse).sqrMagnitude > 1f;
            _mouse = Input.mousePosition;
            if (over >= 0 && (moved || Input.GetMouseButtonDown(0)) && !Keys.UsingPad) _sel = over;
            if (Keys.Down(KeyCode.LeftArrow) || Keys.Down(KeyCode.A)) _sel = _sel < 0 ? 0 : (_sel + _count - 1) % _count;
            if (Keys.Down(KeyCode.RightArrow) || Keys.Down(KeyCode.D)) _sel = _sel < 0 ? _count - 1 : (_sel + 1) % _count;
            if (Keys.UsingPad && _sel < 0) _sel = 0;
            if (_sel != before && _sel >= 0) ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.3f, 1.35f);

            for (int i = 0; i < _count; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) { Pick(i); return; }
            if (_sel >= 0 && (Keys.Down(KeyCode.Return) || Keys.Down(KeyCode.KeypadEnter) || Keys.Down(KeyCode.Space) || Keys.Down(KeyCode.E))) { Pick(_sel); return; }
            if (over >= 0 && Input.GetMouseButtonDown(0)) { Pick(over); return; }
            if (Keys.Down(KeyCode.R) || (Input.GetMouseButtonDown(0) && RectTransformUtility.RectangleContainsScreenPoint(_reRt, Input.mousePosition, null))) { Reroll(); return; }
            if (Keys.Down(KeyCode.Escape)) Close();
        }

        private static float Out(float k) => 1f - Mathf.Pow(1f - Mathf.Clamp01(k), 3f);

        /// <summary>发牌带一点过冲，落下来有分量。</summary>
        private static float Back(float k)
        {
            k = Mathf.Clamp01(k) - 1f;
            return 1f + 2.3f * k * k * k + 1.3f * k * k;
        }

        private void Paint(float dt)
        {
            float t = Out(_age / 0.3f), leave = _chosen >= 0 ? Mathf.Clamp01((_pickAge - 0.34f) / 0.28f) : 0f;
            _slashA.rectTransform.anchoredPosition = new Vector2(-900f * (1f - t), 430f);
            _slashB.rectTransform.anchoredPosition = new Vector2(12f + 1100f * (1f - t), 420f);
            _title.color = new Color(Cream.r, Cream.g, Cream.b, t);
            _group.alpha = 1f - leave * leave;
            bool rich = GameManager.Instance != null && GameManager.Instance.CrucibleShards >= Price;
            float re = _chosen >= 0 ? 0f : Out((_age - 0.4f) / 0.3f) * (rich ? 0.9f : 0.32f);
            _reroll.color = new Color(Cream.r, Cream.g, Cream.b, re);
            _reCoin.color = new Color(1f, 1f, 1f, re);

            for (int i = 0; i < _count; i++)
            {
                Card c = _cards[i];
                float deal = Back((_age - 0.05f - i * 0.075f) / 0.36f), seen = Out((_age - 0.05f - i * 0.075f) / 0.2f);
                bool me = i == _sel;
                c.On = Mathf.MoveTowards(c.On, me ? 1f : 0f, dt * 8f);
                float on = Mathf.SmoothStep(0f, 1f, c.On), x = (i - (_count - 1) * 0.5f) * Gap;
                Vector2 at = new Vector2(x, -44f - 620f * (1f - deal) + 20f * on);
                float size = 1f + 0.055f * on, alpha = seen * (_sel < 0 || me ? 1f : 0.72f), tilt = c.Tilt * (1f - on) + Mathf.Sin((_age + i * 1.7f) * 1.5f) * 0.45f;
                Color suit = SuitColor(c.Def.Suit);
                if (_chosen >= 0)
                {
                    float k = Out(_pickAge / 0.34f);
                    if (me)
                    {
                        // 烙上去：先缩一下再胀开，白光一闪
                        size *= 1f + 0.16f * k - 0.12f * Mathf.Sin(Mathf.Clamp01(_pickAge / 0.12f) * Mathf.PI);
                        at.x = Mathf.Lerp(x, 0f, k);
                        c.Flash.color = new Color(1f, 0.93f, 0.78f, 0.85f * Mathf.Clamp01(1f - Mathf.Abs(_pickAge - 0.09f) / 0.11f));
                        alpha = 1f;
                    }
                    else { at.y -= 560f * k * k; alpha *= 1f - k; tilt += (i < _chosen ? 14f : -14f) * k; }
                }
                c.Rt.anchoredPosition = at;
                c.Edge.localRotation = Quaternion.Euler(0f, 0f, tilt);
                c.Edge.localScale = Vector3.one * size;
                c.Name.rectTransform.anchoredPosition = new Vector2(0f, -196f - (size - 1f) * CardH * 0.42f);
                c.Line.rectTransform.anchoredPosition = new Vector2(0f, -238f - (size - 1f) * CardH * 0.42f);
                c.Key.color = new Color(0.70f, 0.66f, 0.72f, _chosen >= 0 ? 0f : 0.8f);
                c.Trim.color = Color.Lerp(new Color(0.16f, 0.12f, 0.18f), suit, 0.25f + 0.75f * on);
                c.Name.color = Color.Lerp(Cream, Color.Lerp(suit, Color.white, 0.45f), on);
                c.Group.alpha = alpha;
            }
        }
    }
}
