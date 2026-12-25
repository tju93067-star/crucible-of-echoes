using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>神官的祭坛：十二枚火漆印，按一下盖上，再按一下揭掉。印盖得越多，底下的火越旺。</summary>
    public class VowPage : MonoBehaviour
    {
        public static VowPage Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.gameObject.activeSelf;

        private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
        private static readonly Color Cream = new Color(0.98f, 0.94f, 0.86f), Dim = new Color(0.66f, 0.61f, 0.70f), Ember = new Color(1f, 0.56f, 0.30f);
        private const int Cols = 6;

        private class Slot { public Vows.Def Def; public RectTransform Rt; public Image Art, Glow; public Image[] Pips; public float Stamp = 9f, On; public bool Sworn; }

        private readonly List<Slot> _slots = new List<Slot>();
        private CanvasGroup _group;
        private Image _slashA, _slashB, _flame, _aura;
        private Text _title, _name, _line, _degree, _gain, _best, _hint;
        private float _age, _heat;
        private int _sel, _readyFrame;
        private Vector3 _mouse;

        public static void Create(Transform canvas)
        {
            RectTransform rt = CrucibleUIBuilder.StretchRect("VowPage", canvas);
            Instance = rt.gameObject.AddComponent<VowPage>();
            Instance.Build(rt);
            rt.gameObject.SetActive(false);
        }

        private void Build(RectTransform rt)
        {
            _group = rt.gameObject.AddComponent<CanvasGroup>();
            rt.gameObject.AddComponent<Image>().color = new Color(0.035f, 0.016f, 0.040f, 0.94f);
            _aura = CrucibleUIBuilder.CreateSpriteIcon("Aura", rt, CrucibleUIBuilder.SoftGlow, Mid, Mid, Mid, new Vector2(0f, -470f), new Vector2(2300f, 1300f), false);
            Sprite slash = Resources.Load<Sprite>("UI/boss_slash");
            _slashB = CrucibleUIBuilder.CreateSpriteIcon("SlashColor", rt, slash, Mid, Mid, Mid, new Vector2(12f, 418f), new Vector2(620f, 168f), false);
            _slashB.color = new Color(0.78f, 0.16f, 0.17f);
            _slashA = CrucibleUIBuilder.CreateSpriteIcon("SlashInk", rt, slash, Mid, Mid, Mid, new Vector2(0f, 430f), new Vector2(600f, 156f), false);
            _slashA.color = new Color(0.075f, 0.045f, 0.085f, 1f);
            _title = Big(rt, "立誓", 78, new Vector2(0f, 432f), new Vector2(600f, 110f));

            for (int i = 0; i < Vows.All.Length; i++)
            {
                var s = new Slot { Def = Vows.All[i] };
                s.Rt = CrucibleUIBuilder.CreateRect("Seal", rt, Mid, Mid, Mid, new Vector2((i % Cols - (Cols - 1) * 0.5f) * 244f, 214f - i / Cols * 252f), new Vector2(214f, 214f));
                s.Glow = CrucibleUIBuilder.CreateSpriteIcon("Glow", s.Rt, CrucibleUIBuilder.SoftGlow, Mid, Mid, Mid, Vector2.zero, new Vector2(400f, 400f), false);
                s.Art = CrucibleUIBuilder.CreateSpriteIcon("Art", s.Rt, Vows.Seal(s.Def.Id, false), Mid, Mid, Mid, Vector2.zero, new Vector2(204f, 204f), false);
                s.Pips = new Image[s.Def.Weight];
                for (int k = 0; k < s.Pips.Length; k++)
                {
                    s.Pips[k] = CrucibleUIBuilder.CreateSpriteIcon("Pip", s.Rt, PixelArtFactory.GetWhitePixel(), Mid, Mid, Mid, new Vector2((k - (s.Pips.Length - 1) * 0.5f) * 24f, -118f), new Vector2(12f, 12f), false);
                    s.Pips[k].rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                }
                _slots.Add(s);
            }

            _name = Big(rt, "", 54, new Vector2(0f, -218f), new Vector2(700f, 74f));
            _line = CrucibleUIBuilder.CreateText("Line", rt, "", 32, new Color(0.90f, 0.86f, 0.82f), TextAnchor.MiddleCenter, FontStyle.Normal, Mid, Mid, Mid, new Vector2(0f, -276f), new Vector2(1200f, 46f));
            _flame = CrucibleUIBuilder.CreateSpriteIcon("Flame", rt, ShotArt.Get("kiln")[0], Mid, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(-128f, -450f), new Vector2(120f, 120f));
            _degree = Big(rt, "", 84, new Vector2(36f, -396f), new Vector2(260f, 110f));
            _gain = CrucibleUIBuilder.CreateText("Gain", rt, "", 30, Cream, TextAnchor.MiddleLeft, FontStyle.Bold, Mid, Mid, Mid, new Vector2(430f, -396f), new Vector2(420f, 44f));
            CrucibleUIBuilder.CreateSpriteIcon("GainIcon", rt, PixelArtFactory.GetHudIconSprite("cinder"), Mid, Mid, Mid, new Vector2(186f, -396f), new Vector2(50f, 50f));
            _best = CrucibleUIBuilder.CreateText("Best", rt, "", 30, Cream, TextAnchor.MiddleRight, FontStyle.Bold, Mid, Mid, Mid, new Vector2(-430f, -396f), new Vector2(460f, 44f));
            _hint = CrucibleUIBuilder.CreateText("Hint", rt, "", 20, Dim, TextAnchor.MiddleCenter, FontStyle.Normal, Mid, Mid, Mid, new Vector2(0f, -496f), new Vector2(1200f, 30f));
            KeyText.Bind(_hint, "{0}", "E 盖印 / 揭掉　　R 全部揭掉　　Esc 离开", "A 盖印 / 揭掉　　X 全部揭掉　　B 离开", "✕ 盖印 / 揭掉　　□ 全部揭掉　　○ 离开");
        }

        private static Text Big(Transform rt, string s, int size, Vector2 at, Vector2 box)
        {
            Text t = CrucibleUIBuilder.CreateText("Big", rt, s, size, Cream, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, at, box);
            t.font = CrucibleUIBuilder.GetTitleFont();
            t.lineSpacing = 1f;
            return t;
        }

        public void Open()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            gm.IsPaused = true;
            _age = 0f;
            _sel = 0;
            _heat = Vows.SwornDegree;
            _readyFrame = Time.frameCount + 1;
            _mouse = Input.mousePosition;
            foreach (Slot s in _slots) { s.Stamp = 9f; s.Sworn = Vows.Sworn(s.Def.Id); s.Art.sprite = Vows.Seal(s.Def.Id, s.Sworn); }
            gameObject.SetActive(true);
            Tell();
            ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.6f, 0.6f);
            Paint(0f);
        }

        private void Close()
        {
            SlashMenu.ClosedFrame = Time.frameCount;
            Keys.Eat();
            if (GameManager.Instance != null) { GameManager.Instance.IsPaused = false; GameManager.Instance.SaveProgress(); }
            gameObject.SetActive(false);
        }

        public void Press(int i)
        {
            if (i < 0 || i >= _slots.Count) return;
            Slot s = _slots[_sel = i];
            Vows.Toggle(s.Def.Id);
            s.Sworn = Vows.Sworn(s.Def.Id);
            s.Art.sprite = Vows.Seal(s.Def.Id, s.Sworn);
            s.Stamp = 0f;
            ProceduralAudioManager.Instance?.PlaySfx(s.Sworn ? "crit_hit" : "dash_phase", s.Sworn ? 0.7f : 0.5f, s.Sworn ? 0.62f : 1.3f);
            Tell();
        }

        private void Tell()
        {
            Vows.Def d = _slots[_sel].Def;
            _name.text = d.NameCn;
            _line.text = d.Text;
            int n = Vows.SwornDegree, best = Vows.Best(PlayerController.Instance != null ? PlayerController.Instance.ClassDef.Id : 0);
            _degree.text = n + " 度";
            _gain.text = $"带回的星烬 +{Mathf.RoundToInt((Vows.Bonus(n) - 1f) * 100f)}%";
            _best.text = best < 0 ? "还没有凯旋过" : $"凯旋最高 {best} 度";
        }

        private void Update()
        {
            float dt = Mathf.Min(GameFeel.RealDt, 0.05f);
            _age += dt;
            if (_age > 0.15f && Time.frameCount > _readyFrame) Navigate();
            if (gameObject.activeSelf) Paint(dt);
        }

        private void Navigate()
        {
            if (SlashMenu.ClosedFrame == Time.frameCount) return;
            int before = _sel, over = -1, n = _slots.Count;
            for (int i = 0; i < n; i++) if (RectTransformUtility.RectangleContainsScreenPoint(_slots[i].Rt, Input.mousePosition, null)) over = i;
            bool moved = (Input.mousePosition - _mouse).sqrMagnitude > 1f;
            _mouse = Input.mousePosition;
            if (over >= 0 && moved && !Keys.UsingPad) _sel = over;
            if (Keys.Down(KeyCode.LeftArrow) || Keys.Down(KeyCode.A)) _sel = _sel / Cols * Cols + (_sel % Cols + Cols - 1) % Cols;
            if (Keys.Down(KeyCode.RightArrow) || Keys.Down(KeyCode.D)) _sel = _sel / Cols * Cols + (_sel % Cols + 1) % Cols;
            if (Keys.Down(KeyCode.UpArrow) || Keys.Down(KeyCode.W) || Keys.Down(KeyCode.DownArrow) || Keys.Down(KeyCode.S)) _sel = (_sel + Cols) % n;
            if (_sel != before) { ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.3f, 1.35f); Tell(); }
            if (over >= 0 && Input.GetMouseButtonDown(0)) { Press(over); return; }
            if (Keys.Down(KeyCode.Return) || Keys.Down(KeyCode.KeypadEnter) || Keys.Down(KeyCode.Space) || Keys.Down(KeyCode.E)) { Press(_sel); return; }
            if (Keys.Down(KeyCode.R) && Vows.SwornDegree > 0)
            {
                Vows.Renounce();
                foreach (Slot s in _slots) if (s.Sworn) { s.Sworn = false; s.Stamp = 0f; s.Art.sprite = Vows.Seal(s.Def.Id, false); }
                ProceduralAudioManager.Instance?.PlaySfx("dash_phase", 0.6f, 0.9f);
                Tell();
                return;
            }
            if (Keys.Down(KeyCode.Escape)) Close();
        }

        private static float Out(float k) => 1f - Mathf.Pow(1f - Mathf.Clamp01(k), 3f);

        private void Paint(float dt)
        {
            float t = Out(_age / 0.28f);
            _group.alpha = t;
            _slashA.rectTransform.anchoredPosition = new Vector2(-900f * (1f - t), 430f);
            _slashB.rectTransform.anchoredPosition = new Vector2(12f + 1100f * (1f - t), 418f);
            _heat = Mathf.Lerp(_heat, Vows.SwornDegree, 1f - Mathf.Exp(-7f * dt));
            float hot = _heat / 17f;
            _aura.color = new Color(0.80f, 0.12f, 0.10f, 0.05f + 0.55f * hot + 0.03f * Mathf.Sin(_age * 3f));
            Sprite[] f = ShotArt.Get("kiln");
            _flame.sprite = f[(int)(_age * 11f) % f.Length];
            _flame.rectTransform.sizeDelta = Vector2.one * (84f + 62f * hot);
            _flame.color = _heat < 0.3f ? new Color(0.45f, 0.42f, 0.55f, 0.7f) : Color.white;
            _degree.color = Color.Lerp(Dim, Ember, Mathf.Clamp01(_heat));

            for (int i = 0; i < _slots.Count; i++)
            {
                Slot s = _slots[i];
                s.Stamp += dt;
                s.On = Mathf.MoveTowards(s.On, i == _sel ? 1f : 0f, dt * 9f);
                float come = Out((_age - 0.04f - (i % Cols) * 0.03f) / 0.25f), size = 1f + 0.08f * s.On, tilt = 0f;
                if (s.Sworn && s.Stamp < 0.4f)
                {
                    // 印从上面砸下来，蜡往外一胀
                    float k = Mathf.Clamp01(s.Stamp / 0.09f);
                    size *= s.Stamp < 0.09f ? Mathf.Lerp(1.7f, 0.9f, k * k) : 1f + 0.12f * Mathf.Exp(-(s.Stamp - 0.09f) * 14f) * Mathf.Cos((s.Stamp - 0.09f) * 34f);
                    tilt = 7f * (1f - k);
                }
                else if (!s.Sworn && s.Stamp < 0.25f) tilt = 10f * Mathf.Sin(s.Stamp * 40f) * Mathf.Exp(-s.Stamp * 14f);
                s.Art.rectTransform.localScale = Vector3.one * (size * (0.6f + 0.4f * come));
                s.Art.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilt + (s.Sworn ? (i * 37 % 13) - 6f : 0f));
                s.Art.color = s.Sworn || s.On > 0.01f ? Color.white : new Color(0.86f, 0.84f, 0.92f);
                s.Glow.color = s.Sworn ? new Color(1f, 0.26f, 0.14f, 0.24f + 0.10f * Mathf.Sin(_age * 2.4f + i)) : new Color(0.75f, 0.72f, 1f, 0.12f * s.On);
                foreach (Image p in s.Pips) p.color = s.Sworn ? Ember : new Color(0.42f, 0.38f, 0.48f, 0.9f);
            }
        }
    }
}
