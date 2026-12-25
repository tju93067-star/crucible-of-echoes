using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>标题和暂停共用的竖排菜单：选中的一项底下刷出一道墨痕。鼠标、方向键都能用。</summary>
    public class SlashMenu : MonoBehaviour
    {
        private class Item { public RectTransform Rt, Slash; public Image SlashImg; public Text Label; public CanvasGroup Extra; public Action Act; public float On, In; }

        /// <summary>这一帧刚有菜单关闭：同一次按键不再触发别的界面。</summary>
        public static int ClosedFrame = -1;

        public Color Accent = new Color(0.98f, 0.62f, 0.20f);
        public bool Active = true;
        private readonly List<Item> _items = new List<Item>();
        private int _sel;
        private Vector3 _mouse;
        private float _age;
        private int _readyFrame;

        private static readonly Vector2 Left = new Vector2(0f, 0.5f);

        public static SlashMenu Create(Transform parent, Vector2 at, float gap, int size, params (string, Action)[] items)
        {
            RectTransform rt = CrucibleUIBuilder.CreateRect("SlashMenu", parent, Left, Left, Left, at, new Vector2(640f, gap * items.Length));
            var m = rt.gameObject.AddComponent<SlashMenu>();
            Sprite slash = Resources.Load<Sprite>("UI/boss_slash");
            for (int i = 0; i < items.Length; i++)
            {
                var it = new Item { Act = items[i].Item2 };
                it.Rt = CrucibleUIBuilder.CreateRect("Item", rt, new Vector2(0f, 1f), new Vector2(0f, 1f), Left, new Vector2(0f, -gap * (i + 0.5f)), new Vector2(520f, gap));
                it.SlashImg = CrucibleUIBuilder.CreateSpriteIcon("Slash", it.Rt, slash, Left, Left, Left, new Vector2(-34f, -2f), new Vector2(560f, gap * 1.12f), false);
                it.Slash = it.SlashImg.rectTransform;
                it.Label = CrucibleUIBuilder.CreateText("Label", it.Rt, items[i].Item1, size, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, Left, Left, Left, new Vector2(16f, 0f), new Vector2(480f, gap));
                it.Label.font = CrucibleUIBuilder.GetTitleFont();
                it.Label.lineSpacing = 1f;
                m._items.Add(it);
            }
            m.Restart(0f);
            return m;
        }

        /// <summary>从头播放入场；delay 秒后逐项滑入。</summary>
        public void Restart(float delay)
        {
            _age = -delay;
            _sel = 0;
            _mouse = Input.mousePosition;
            _readyFrame = Time.frameCount + 1;
            foreach (Item it in _items) { it.On = 0f; it.In = 0f; }
            Paint(0f);
        }

        /// <summary>现在停在第几项。</summary>
        public int Selected => _sel;

        /// <summary>在某一项上挂点别的东西（图标之类），跟着它一起滑入。</summary>
        public RectTransform Attach(int i, Vector2 at, Vector2 size)
        {
            RectTransform rt = CrucibleUIBuilder.CreateRect("Extra", _items[i].Rt, Left, Left, Left, at, size);
            _items[i].Extra = rt.gameObject.AddComponent<CanvasGroup>();
            _items[i].Extra.alpha = 0f;
            _items[i].Extra.blocksRaycasts = false;
            return rt;
        }

        public void Rename(int i, string label) => _items[i].Label.text = label;
        public void ShowNow() => _age = 9f;

        private void Update()
        {
            float dt = Mathf.Min(GameFeel.RealDt, 0.05f);
            _age += dt;
            if (Active && _age > 0.1f && Time.frameCount > _readyFrame) Navigate();
            Paint(dt);
        }

        private void Navigate()
        {
            int before = _sel;
            bool over = false;
            for (int i = 0; i < _items.Count; i++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(_items[i].Rt, Input.mousePosition, null)) continue;
                over = true;
                if ((Input.mousePosition - _mouse).sqrMagnitude > 1f || Input.GetMouseButtonDown(0)) _sel = i;
            }
            _mouse = Input.mousePosition;
            if (Keys.Down(KeyCode.DownArrow) || Keys.Down(KeyCode.S)) _sel = (_sel + 1) % _items.Count;
            if (Keys.Down(KeyCode.UpArrow) || Keys.Down(KeyCode.W)) _sel = (_sel + _items.Count - 1) % _items.Count;
            if (_sel != before) ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.3f, 1.35f);
            if ((over && Input.GetMouseButtonDown(0)) || Keys.Down(KeyCode.Return) || Keys.Down(KeyCode.KeypadEnter) || Keys.Down(KeyCode.Space)) Press(_sel);
        }

        public void Press(int i)
        {
            Keys.Eat();
            ProceduralAudioManager.Instance?.PlaySfx("reload_ok", 0.6f, 0.9f);
            _items[i].On = 1.25f;
            _items[i].Act?.Invoke();
        }

        private void Paint(float dt)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                Item it = _items[i];
                float k = Mathf.Clamp01((_age - i * 0.06f) / 0.28f);
                it.In = 1f - Mathf.Pow(1f - k, 3f);
                it.On = Mathf.MoveTowards(it.On, i == _sel ? 1f : 0f, dt * 9f);
                float on = 1f - (1f - Mathf.Clamp01(it.On)) * (1f - Mathf.Clamp01(it.On));
                Vector2 at = it.Rt.anchoredPosition;
                it.Rt.anchoredPosition = new Vector2(-160f * (1f - it.In) + 22f * on, at.y);
                it.Slash.localScale = new Vector3(Mathf.Max(0.001f, on), 0.55f + 0.45f * on, 1f);
                it.SlashImg.color = new Color(Accent.r, Accent.g, Accent.b, it.In * Mathf.Clamp01(on * 2f));
                Color c = Color.Lerp(new Color(0.93f, 0.88f, 0.80f), new Color(0.09f, 0.055f, 0.10f), on);
                it.Label.color = new Color(c.r, c.g, c.b, it.In);
                it.Label.rectTransform.localScale = Vector3.one * (1f + 0.07f * on);
                if (it.Extra != null) it.Extra.alpha = it.In;
            }
        }
    }
}
