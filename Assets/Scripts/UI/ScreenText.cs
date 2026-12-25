using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 画面文字的总开关。默认关：只有角色对话框会出字，其余一律用图标。按 H 或点右下角的眼睛才显示文字。
    /// </summary>
    public static class ScreenText
    {
        private const string Pref = "cos.screen_text";
        private static int _on = -1;
        private static readonly List<(GameObject go, bool whenOn)> Bound = new List<(GameObject, bool)>();
        private static readonly Dictionary<string, Sprite> Icons = new Dictionary<string, Sprite>();

        public static event Action Changed;

        public static bool On
        {
            get { if (_on < 0) _on = PlayerPrefs.GetInt(Pref, 0); return _on == 1; }
            set
            {
                if (On == value) return;
                _on = value ? 1 : 0;
                PlayerPrefs.SetInt(Pref, _on);
                Bound.RemoveAll(b => b.go == null);
                foreach (var (go, whenOn) in Bound) go.SetActive(whenOn == value);
                Changed?.Invoke();
            }
        }

        /// <summary>这个物体只在“显示文字”（或相反）时出现。</summary>
        public static void Bind(GameObject go, bool whenOn = true)
        {
            if (Bound.Count > 400) Bound.RemoveAll(b => b.go == null);
            Bound.Add((go, whenOn));
            go.SetActive(whenOn == On);
        }

        public static Sprite Icon(string name)
        {
            if (Icons.TryGetValue(name, out Sprite s) && s != null) return s;
            s = Resources.Load<Sprite>($"UI/ic_{name}");
            return Icons[name] = s != null ? s : PixelArtFactory.GetHudIconSprite(name);
        }
    }

    /// <summary>一排图标代替一句话，例如 "key_e coin12 arrow gun+25%"：按 E，花 12 铸币，换武器加强。</summary>
    public class IconStrip : MonoBehaviour
    {
        private const float Size = 0.44f;
        private string _spec;

        public static IconStrip Create(Transform parent, Vector3 at, string spec)
        {
            var go = new GameObject("IconStrip");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            Vector3 k = parent.lossyScale;
            go.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, k.x), 1f / Mathf.Max(0.01f, k.y), 1f);
            var s = go.AddComponent<IconStrip>();
            s.Set(spec);
            Keys.Changed += s.Redraw;
            return s;
        }

        private void OnDestroy() => Keys.Changed -= Redraw;

        /// <summary>换成手柄或换回键盘时，按键图标重画一遍。</summary>
        private void Redraw()
        {
            if (_spec == null || !_spec.Contains("key_")) return;
            string spec = _spec;
            _spec = null;
            Set(spec);
        }

        public void Set(string spec)
        {
            if (_spec == spec) return;
            _spec = spec;
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            string[] parts = spec.Split(' ');
            var widths = new float[parts.Length];
            var cut = new int[parts.Length];
            float total = 0f;
            for (int i = 0; i < parts.Length; i++)
            {
                cut[i] = parts[i].IndexOfAny("0123456789+-".ToCharArray());
                if (cut[i] < 0) cut[i] = parts[i].Length;
                widths[i] = Size + (parts[i].Length - cut[i]) * 0.17f;
                total += widths[i] + 0.06f;
            }
            float x = -total * 0.5f + 0.03f;
            if (parts.Length > 1)
            {
                SpriteRenderer plate = Put("Plate", ScreenText.Icon("plate"), Vector2.zero, 0);
                plate.drawMode = SpriteDrawMode.Sliced;
                plate.size = new Vector2(total + 0.16f, Size + 0.20f);
            }
            for (int i = 0; i < parts.Length; i++)
            {
                string icon = parts[i].Substring(0, cut[i]), num = parts[i].Substring(cut[i]);
                SpriteRenderer sr = Put(icon, ScreenText.Icon(Keys.IconFor(icon)), new Vector2(x + Size * 0.5f, 0f), 1);
                sr.transform.localScale = Vector3.one * (Size / Mathf.Max(0.01f, sr.sprite.bounds.size.y));
                if (num.Length > 0) Number(num, new Vector2(x + Size, 0f), num[0] == '-' ? new Color(1f, 0.50f, 0.50f) : new Color(1f, 0.90f, 0.62f));
                x += widths[i] + 0.06f;
            }
        }

        private SpriteRenderer Put(string n, Sprite s, Vector2 at, int order)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = SortingOrders.FloatingText - 3 + order;
            if (AtmosphereController.Instance != null) sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
            return sr;
        }

        private void Number(string s, Vector2 at, Color c)
        {
            var go = new GameObject("Num");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            var tm = go.AddComponent<TextMesh>();
            tm.font = CrucibleUIBuilder.GetFont();
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleLeft;
            tm.color = c;
            tm.text = s;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = tm.font.material;
            mr.sortingOrder = SortingOrders.FloatingText - 1;
            WorldText.Fit(tm, 0.27f);
        }

        private void LateUpdate() // 轻轻上下浮
        {
            transform.localRotation = Quaternion.identity;
            foreach (Transform t in transform)
                if (t.name.StartsWith("key_")) t.localPosition = new Vector3(t.localPosition.x, Mathf.Max(0f, Mathf.Sin(Time.time * 5f)) * 0.05f, 0f);
        }
    }
}
