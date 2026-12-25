using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 让满是按钮的界面不用鼠标也能操作：方向键或摇杆在按钮之间走，确认键按下去。
    /// 选中的按钮套一圈金框；一动鼠标金框就收起来。
    /// </summary>
    public class PadFocus : MonoBehaviour
    {
        /// <summary>还不能选的时候返回 false，比如对话还没说完。</summary>
        public Func<bool> Ready;
        /// <summary>键盘的方向键和 Enter 也管用。有输入框的界面要关掉。</summary>
        public bool Keyboard = true;

        private readonly List<Button> _all = new List<Button>();
        private Button _sel;
        private RectTransform _mark;
        private bool _live;
        private int _since;
        private Vector3 _mouse;
        private float _t;

        public static PadFocus Attach(GameObject root, bool keyboard, Func<bool> ready = null)
        {
            PadFocus f = root.AddComponent<PadFocus>();
            f.Keyboard = keyboard;
            f.Ready = ready;
            return f;
        }

        private void OnEnable()
        {
            _sel = null;
            _since = Time.frameCount;
            _mouse = Input.mousePosition;
            _live = false;
        }

        private void OnDisable() { if (_mark != null) _mark.gameObject.SetActive(false); }

        private void Update()
        {
            if (ScriptedInput.On && !Keys.UsingPad) return;
            if ((Input.mousePosition - _mouse).sqrMagnitude > 4f && !Keys.UsingPad) _live = false;
            _mouse = Input.mousePosition;
            if (Time.frameCount <= _since + 1 || (Ready != null && !Ready())) { Mark(false); return; }

            Vector2Int go = Keys.PadNav;
            if (Keyboard && go == Vector2Int.zero)
            {
                if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) go.y = 1;
                else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) go.y = -1;
                else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) go.x = -1;
                else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) go.x = 1;
            }

            _all.Clear();
            GetComponentsInChildren(false, _all);
            _all.RemoveAll(b => !b.IsInteractable());
            if (_all.Count == 0) { Mark(false); return; }
            if (_sel == null || !_all.Contains(_sel)) _sel = First();
            bool woke = !_live && (go != Vector2Int.zero || Keys.UsingPad);
            if (go != Vector2Int.zero || Keys.UsingPad) _live = true;
            if (go != Vector2Int.zero && !(woke && !Keys.UsingPad)) Step(go);

            bool press = Keys.UsingPad ? Keys.Down(KeyCode.Return) : Keyboard && _live && (Keys.Down(KeyCode.Return) || Keys.Down(KeyCode.E));
            Mark(_live);
            if (!press) return;
            Button hit = _sel;
            Keys.Eat();
            _since = Time.frameCount;
            hit.onClick.Invoke();
        }

        /// <summary>按钮中心，用这块界面自己的坐标，跟窗口大小无关。</summary>
        private Vector2 At(Button b) => transform.InverseTransformPoint(((RectTransform)b.transform).TransformPoint(((RectTransform)b.transform).rect.center));

        /// <summary>一上来先选最上面靠左的那个。</summary>
        private Button First()
        {
            Button best = null;
            float score = float.MaxValue;
            foreach (Button b in _all)
            {
                Vector2 p = At(b);
                float s = -p.y * 4f + p.x;
                if (s < score) { score = s; best = b; }
            }
            return best;
        }

        private void Step(Vector2Int dir)
        {
            Vector2 from = At(_sel), d = dir;
            Button best = null, far = null;
            float score = float.MaxValue, wrap = float.MaxValue;
            foreach (Button b in _all)
            {
                if (b == _sel) continue;
                Vector2 v = At(b) - from;
                float along = Vector2.Dot(v, d), side = Mathf.Abs(Vector2.Dot(v, new Vector2(-d.y, d.x)));
                if (along > 1f && side < along * 2.5f + 4f)
                {
                    float s = along + side * 2.2f;
                    if (s < score) { score = s; best = b; }
                }
                else if (along < -1f && side < 40f && along < wrap) { wrap = along; far = b; } // 走到头就绕回另一端
            }
            if (best == null) best = far;
            if (best == null) return;
            _sel = best;
            ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.3f, 1.35f);
        }

        private void Mark(bool on)
        {
            if (!on || _sel == null) { if (_mark != null && _mark.gameObject.activeSelf) _mark.gameObject.SetActive(false); return; }
            if (_mark == null)
            {
                _mark = CrucibleUIBuilder.CreateRect("PadMark", _sel.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                for (int i = 0; i < 4; i++)
                {
                    bool h = i < 2;
                    float e = i % 2;
                    RectTransform bar = CrucibleUIBuilder.CreateRect("Bar", _mark, h ? new Vector2(0f, e) : new Vector2(e, 0f), h ? new Vector2(1f, e) : new Vector2(e, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, h ? new Vector2(5f, 5f) : new Vector2(5f, 5f));
                    Image img = bar.gameObject.AddComponent<Image>();
                    img.color = new Color(1f, 0.84f, 0.38f);
                    img.raycastTarget = false;
                }
            }
            if (_mark.parent != _sel.transform) _mark.SetParent(_sel.transform, false);
            if (!_mark.gameObject.activeSelf) _mark.gameObject.SetActive(true);
            _t += GameFeel.RealDt;
            float grow = 8f + 3f * Mathf.Sin(_t * 6f);
            _mark.sizeDelta = new Vector2(grow, grow);
            _mark.anchoredPosition = Vector2.zero;
        }
    }

    /// <summary>界面上的按键图标，换设备时跟着换。</summary>
    public class KeyGlyph : MonoBehaviour
    {
        private string _key;

        public static void Bind(GameObject go, string key)
        {
            var g = go.AddComponent<KeyGlyph>();
            g._key = key;
            g.Paint();
            Keys.Changed += g.Paint;
        }

        private void OnDestroy() => Keys.Changed -= Paint;
        private void Paint() => GetComponent<Image>().sprite = ScreenText.Icon(Keys.IconFor(_key));
    }

    /// <summary>写着按键名的文字：换设备时跟着改。样板里的 {0} 是按键。</summary>
    public class KeyText : MonoBehaviour
    {
        private string _form, _kb, _xb, _ps;

        public static void Bind(Text t, string form, string kb, string xb, string ps)
        {
            var k = t.gameObject.AddComponent<KeyText>();
            (k._form, k._kb, k._xb, k._ps) = (form, kb, xb, ps);
            k.Paint();
            Keys.Changed += k.Paint;
        }

        private void OnDestroy() => Keys.Changed -= Paint;
        private void Paint() => GetComponent<Text>().text = string.Format(_form, Keys.Word(_kb, _xb, _ps));
    }
}
