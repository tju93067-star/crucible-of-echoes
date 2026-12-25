using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 会动的立绘：一张版画拆成十来层，呼吸、摆头、飘发、眨眼、说话张嘴，背景里有各自的火星、雪、星光或铜钱。
    /// 图层与动作参数来自 Resources/Portraits/pt_{key}.json，坐标是 800×910 的原画坐标（左上为原点）。
    /// </summary>
    public class LivingPortrait : MonoBehaviour
    {
        [Serializable] public class LayerData { public string file, name, kind, parent; public float px, py, amp, freq, phase, x, y, w, h, depth; }
        [Serializable] private class PortraitData { public string key, motes, moteColor; public int scene; public float artW, artH; public LayerData[] layers; }

        private static readonly Dictionary<string, PortraitData> Cache = new Dictionary<string, PortraitData>();

        public const float ArtW = 800f, ArtH = 910f;
        /// <summary>画面中心对准原画的哪一点，以及原画一像素等于多少界面像素。</summary>
        public Vector2 Focus = new Vector2(400f, 455f);
        public float Zoom = 1f;
        public bool Talking;
        /// <summary>视线偏移，-1~1：前景跟着走，背景反着走。</summary>
        public Vector2 Look;
        public float Alpha = 1f;

        public string Key { get; private set; }
        private int _ink;
        public bool Ready => _data != null;
        /// <summary>整幅场景（标题画面）：各层按 depth 错动，不套用人物的呼吸和点头。</summary>
        public bool Scene => _data != null && _data.scene != 0;
        public float SceneW => Scene ? _data.artW : ArtW;
        public float SceneH => Scene ? _data.artH : ArtH;
        public float LogoAlpha = 1f, LogoScale = 1f;
        public void Replay() => _shown = 0f;

        private PortraitData _data;
        private readonly List<PortraitLayer> _layers = new List<PortraitLayer>();
        private PortraitMotes _motes;
        private float _t, _shown, _blink = 1.6f, _mouth;
        private bool _mouthOpen;
        private Vector2 _look, _headPivot;
        private float _headAng, _breath, _breathLag;

        public static LivingPortrait Create(RectTransform host)
        {
            var go = new GameObject("LivingPortrait", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(host, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.AddComponent<Canvas>();       // 独立画布：每帧变形时不牵连整个界面重建
            go.AddComponent<RectMask2D>();
            return go.AddComponent<LivingPortrait>();
        }

        public static bool Has(string key) => LoadData(key) != null;

        private static PortraitData LoadData(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (Cache.TryGetValue(key, out PortraitData d)) return d;
            var json = Resources.Load<TextAsset>("Portraits/pt_" + key);
            d = json != null ? JsonUtility.FromJson<PortraitData>(json.text) : null;
            Cache[key] = d;
            return d;
        }

        /// <summary>换人。同一个人重复打开时不重播入场。</summary>
        public bool Show(string key)
        {
            gameObject.SetActive(true);
            int hero = Inks.HeroOf(key), ink = hero >= 0 ? HeroArt.InkOf(hero) : 0;
            if (key == Key && ink == _ink && _data != null) return true;
            bool recolor = key == Key;
            Key = key;
            _ink = ink;
            _data = LoadData(key);
            foreach (PortraitLayer l in _layers) l.gameObject.SetActive(false);
            if (_motes != null) _motes.gameObject.SetActive(false);
            if (_data == null) { gameObject.SetActive(false); return false; }

            _headPivot = new Vector2(400f, 620f);
            foreach (LayerData d in _data.layers) if (d.kind == "head" || d.kind == "servo") { _headPivot = new Vector2(d.px, d.py); break; }
            int body = Array.FindIndex(_data.layers, d => d.kind == "body");
            for (int i = 0; i < _data.layers.Length; i++)
            {
                if (i == _layers.Count) _layers.Add(NewGraphic<PortraitLayer>("Layer"));
                PortraitLayer l = _layers[i];
                l.transform.SetSiblingIndex(i);
                l.gameObject.SetActive(true);
                l.Bind(this, _data.layers[i], i < body, hero, ink);
            }
            if (_motes == null) _motes = NewGraphic<PortraitMotes>("Motes");
            _motes.transform.SetAsLastSibling();
            _motes.gameObject.SetActive(!string.IsNullOrEmpty(_data.motes));
            ColorUtility.TryParseHtmlString(_data.moteColor, out Color mc);
            _motes.Bind(this, _data.motes, mc);
            _shown = recolor ? 0.55f : 0f;
            _blink = 1.2f;
            Step(0f);
            return true;
        }

        private T NewGraphic<T>(string n) where T : MaskableGraphic
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(CanvasRenderer));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(4000f, 3000f);
            var g = go.AddComponent<T>();
            g.raycastTarget = false;
            return g;
        }

        private void Update()
        {
            if (_data != null) Step(Mathf.Min(GameFeel.RealDt, 0.05f));
        }

        private void Step(float dt)
        {
            _t += dt;
            _shown = Mathf.Min(1f, _shown + dt * (Scene ? 0.7f : 3.2f));
            _look = Spring.Damp(_look, Vector2.ClampMagnitude(Look, 1f), 5f, dt);
            _breath = Mathf.Sin(_t * 1.75f);
            _breathLag = Mathf.Sin(_t * 1.75f - 0.55f);
            _headAng = Mathf.Sin(_t * 0.71f) * 0.75f + Mathf.Sin(_t * 0.43f + 1f) * 0.55f - _look.x * 1.1f;
            if (Talking) _headAng += Mathf.Sin(_t * 7.3f) * 0.45f + Mathf.Sin(_t * 4.1f) * 0.55f;

            _blink -= dt;
            if (_blink <= 0f) _blink = UnityEngine.Random.value < 0.2f ? 0.32f : UnityEngine.Random.Range(2f, 5f);
            _mouth -= dt;
            if (_mouth <= 0f) { _mouth = UnityEngine.Random.Range(0.07f, 0.15f); _mouthOpen = Talking && !_mouthOpen; }

            for (int i = 0; i < _data.layers.Length; i++)
            {
                LayerData d = _data.layers[i];
                PortraitLayer l = _layers[i];
                float a = Scene ? Alpha : Alpha * _shown;
                if (d.kind == "logo") a *= LogoAlpha;
                if (d.kind == "lid") a *= _blink < 0.13f ? 1f : 0f;
                else if (d.kind == "talk") a *= _mouthOpen ? 1f : 0f;
                else if (d.kind == "glow") a *= 1f - d.amp * (0.5f + 0.32f * Mathf.Sin(_t * d.freq * 1.7f) + 0.18f * Mathf.Sin(_t * d.freq * 4.3f + 1f));
                l.SetAlpha(a);
                if (a > 0f) l.SetVerticesDirty();
            }
            if (_motes.gameObject.activeSelf) { _motes.T = _t; _motes.Master = Alpha * _shown; _motes.SetVerticesDirty(); }
        }

        private static Vector2 Turn(Vector2 p, Vector2 pivot, float deg)
        {
            float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            p -= pivot;
            return pivot + new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }

        /// <summary>原画上的一点此刻应该在哪：先做图层自己的动作，再跟着头和身体走，最后换算成界面坐标。</summary>
        public Vector2 Map(LayerData d, bool behind, float reach, float x, float y)
        {
            Vector2 p = new Vector2(x, y), pivot = new Vector2(d.px, d.py);
            float t = _t * d.freq + d.phase * 3f;
            switch (d.kind)
            {
                case "cloth":
                {
                    Vector2 v = p - pivot;
                    float dist = v.magnitude;
                    if (dist > 1f)
                    {
                        float w = Mathf.Pow(dist / reach, 1.35f) * d.amp;
                        Vector2 n = new Vector2(-v.y, v.x) / dist;
                        p += n * (w * (Mathf.Sin(t * 1.5f - dist * 0.011f) + 0.35f * Mathf.Sin(t * 2.7f - dist * 0.021f + 1.3f)));
                    }
                    break;
                }
                case "spin": p = Turn(p, pivot, _t * d.amp); break;
                case "swing": p = Turn(p, pivot, Mathf.Sin(t * 0.5f) * d.amp); break;
                case "pulse": p = pivot + (p - pivot) * (1.004f + d.amp * (0.5f + 0.5f * Mathf.Sin(t * 1.5f))); break;
                case "prop":
                    p = Turn(p, pivot, Mathf.Sin(t * 1.1f) * d.amp + (Talking ? Mathf.Sin(_t * 5.1f) * 0.5f : 0f));
                    p.y -= Mathf.Sin(t * 0.8f + 1f) * 3f - 3f;
                    break;
                case "heave": p.y -= 5f * Mathf.Sin(_t * 1.75f - d.phase); break;
                case "hop":
                {
                    float c = Mathf.Repeat(_t, 5.5f);
                    if (c < 0.9f) p.y -= Mathf.Abs(Mathf.Sin(c / 0.45f * Mathf.PI)) * 16f;
                    else p = Turn(p, pivot, Mathf.Sin(_t * 1.3f) > 0.4f ? 5f : 0f);
                    break;
                }
            }

            if (Scene)
            {
                if (d.kind == "logo") p = new Vector2(560f, 230f) + (p - new Vector2(560f, 230f)) * LogoScale + new Vector2(0f, Mathf.Sin(_t * 0.9f) * 3f);
                float late = (1f - _shown) * (1f - _shown);
                p.x -= (_look.x + Mathf.Sin(_t * 0.23f) * 0.35f) * d.depth;
                p.y += (_look.y * 0.6f + late * 5f) * d.depth;
                return new Vector2((p.x - Focus.x) * Zoom, (Focus.y - p.y) * Zoom);
            }

            bool head = d.parent == "head" || d.kind == "head" || d.kind == "servo" || d.kind == "lid" || d.kind == "talk";
            if (head)
            {
                float ang = d.kind == "servo" ? Mathf.Round(_headAng * 2.2f) / 2.2f : _headAng;
                p = Turn(p, _headPivot, ang);
                p.x += Mathf.Sin(_t * 0.5f) * 2.5f + _look.x * 9f;
                p.y -= _breathLag * 4.5f + _look.y * 6f;
            }
            else if (behind)
            {
                if (d.kind != "still" || d.name == "bg") p.x -= Mathf.Sin(_t * 0.37f) * 3f;
                p.x -= _look.x * 8f;
                p.y += _look.y * 6f;
            }
            else
            {
                float k = Mathf.Clamp01((ArtH - p.y) / 330f);
                p.y -= k * 4.5f * Mathf.Sin(_t * 1.75f - d.phase * 0.5f);
                p.x = 400f + (p.x - 400f) * (1f + _breath * 0.005f) + _look.x * 4f;
            }

            float enter = 1f - _shown;
            float z = Zoom * (1f + enter * enter * 0.05f);
            if (!behind) p.x -= enter * enter * 60f; // 人物从侧面滑入，背景先到
            return new Vector2((p.x - Focus.x) * z, (Focus.y - p.y) * z);
        }

        public Vector2 ToLocal(float x, float y) => new Vector2((x - Focus.x) * Zoom, (Focus.y - y) * Zoom);
    }

    /// <summary>立绘的一层。软的图层用细网格弯曲，硬的图层只有一个矩形。</summary>
    public class PortraitLayer : MaskableGraphic
    {
        private LivingPortrait _owner;
        private LivingPortrait.LayerData _d;
        private Texture2D _tex;
        private bool _behind;
        private float _reach;

        public override Texture mainTexture => _tex != null ? _tex : s_WhiteTexture;

        public void Bind(LivingPortrait owner, LivingPortrait.LayerData d, bool behind, int hero, int ink)
        {
            _owner = owner;
            _d = d;
            _behind = behind;
            _tex = Inks.Print(Resources.Load<Texture2D>("Portraits/" + d.file), hero, ink);
            _reach = 1f;
            for (int i = 0; i < 4; i++)
                _reach = Mathf.Max(_reach, Vector2.Distance(new Vector2(d.px, d.py), new Vector2(d.x + (i & 1) * d.w, d.y + (i >> 1) * d.h)));
            SetMaterialDirty();
            SetVerticesDirty();
        }

        public void SetAlpha(float a)
        {
            Color c = new Color(1f, 1f, 1f, a);
            if (color != c) color = c;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_owner == null || _d == null || _tex == null || color.a <= 0f) return;
            bool soft = _d.kind == "cloth";
            int nx = soft ? Mathf.Clamp(Mathf.CeilToInt(_d.w / 55f), 3, 12) : 1, ny = soft ? Mathf.Clamp(Mathf.CeilToInt(_d.h / 45f), 3, 18) : 1;
            Color32 c = color;
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float u = i / (float)nx, v = j / (float)ny;
                    vh.AddVert(_owner.Map(_d, _behind, _reach, _d.x + u * _d.w, _d.y + v * _d.h), c, new Vector2(u, 1f - v));
                }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + nx + 1;
                    vh.AddTriangle(a, a + 1, b + 1);
                    vh.AddTriangle(a, b + 1, b);
                }
        }
    }

    /// <summary>立绘前后飘动的小东西，每个人物一种。</summary>
    public class PortraitMotes : MaskableGraphic
    {
        private LivingPortrait _owner;
        private string _kind;
        private Color _c;
        public float T, Master = 1f;

        public void Bind(LivingPortrait owner, string kind, Color c) { _owner = owner; _kind = kind; _c = c; }

        private static float Hash(int i, int k) => Mathf.Repeat(Mathf.Sin(i * 127.1f + k * 311.7f) * 43758.5453f, 1f);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_owner == null || string.IsNullOrEmpty(_kind)) return;
            int n = _owner.Scene ? 60 : (_kind == "sleet" ? 26 : 18);
            float high = _owner.SceneH / LivingPortrait.ArtH;
            for (int i = 0; i < n; i++)
            {
                float a = Hash(i, 0), b = Hash(i, 1), s = Hash(i, 2);
                float x = a * _owner.SceneW, y, size = 3f + s * 4f, ang = 0f, stretch = 1f, alpha = 1f;
                switch (_kind)
                {
                    case "ember": // 向上飘的火星
                    {
                        float u = Mathf.Repeat(T * (0.10f + s * 0.12f) + b, 1f);
                        y = (940f - u * 980f) * high; x += Mathf.Sin(T * 1.6f + b * 20f) * 26f; alpha = Mathf.Sin(u * Mathf.PI) * (0.6f + 0.4f * Mathf.Sin(T * 13f + a * 30f)); ang = T * 90f + a * 360f;
                        break;
                    }
                    case "snow":
                    case "petal":
                    {
                        float u = Mathf.Repeat(T * (0.05f + s * 0.06f) + b, 1f);
                        y = -30f + u * 970f; x += Mathf.Sin(T * 0.9f + b * 20f) * 40f; ang = T * (_kind == "petal" ? 70f : 25f) * (a > 0.5f ? 1f : -1f) + a * 360f; stretch = _kind == "petal" ? 2.1f : 1f; size *= _kind == "petal" ? 1.25f : 0.9f; alpha = 0.85f;
                        break;
                    }
                    case "star":
                        y = b * 700f; alpha = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(T * (0.8f + s * 1.6f) + a * 30f), 3f); size *= 1.7f;
                        Quad(vh, x, y, size, 0.18f, 0f, alpha); Quad(vh, x, y, size, 0.18f, 90f, alpha);
                        continue;
                    case "note": // 音符：一个点带一根杆
                    {
                        float u = Mathf.Repeat(T * (0.06f + s * 0.05f) + b, 1f);
                        y = 900f - u * 900f; x += Mathf.Sin(T * 1.2f + b * 20f) * 34f; alpha = Mathf.Sin(u * Mathf.PI) * 0.85f; size = 6f + s * 3f;
                        Quad(vh, x, y, size, 1f, 20f, alpha); Quad(vh, x + size * 0.9f, y - size * 1.9f, size * 2f, 0.12f, 90f, alpha);
                        continue;
                    }
                    case "coin":
                    {
                        float u = Mathf.Repeat(T * (0.09f + s * 0.07f) + b, 1f);
                        y = -40f + u * 990f; size = 8f + s * 5f; alpha = 0.9f;
                        Quad(vh, x, y, size, Mathf.Max(0.12f, Mathf.Abs(Mathf.Cos(T * 3f + a * 20f))), 90f, alpha);
                        continue;
                    }
                    case "glyph":
                    {
                        float u = Mathf.Repeat(T * (0.05f + s * 0.04f) + b, 1f);
                        y = 880f - u * 760f; alpha = Mathf.Sin(u * Mathf.PI) * 0.8f; size = 7f + s * 3f;
                        Quad(vh, x, y, size, 0.18f, 0f, alpha); Quad(vh, x, y + size * 0.6f, size * 0.7f, 0.2f, 0f, alpha); Quad(vh, x, y, size, 0.18f, 90f, alpha);
                        continue;
                    }
                    case "spark": // 齿轮间迸出的火花：短促、发亮
                    {
                        float u = Mathf.Repeat(T * (0.8f + s * 0.5f) + b, 3.2f);
                        if (u > 1f) continue;
                        float r = (a - 0.5f) * 2.4f;
                        x = 640f + Mathf.Sin(r) * 210f * u; y = 470f - Mathf.Cos(r) * 190f * u + 260f * u * u; ang = r * 60f; stretch = 3f; size *= 0.8f; alpha = 1f - u;
                        break;
                    }
                    case "sleet":
                    {
                        float u = Mathf.Repeat(T * (0.7f + s * 0.5f) + b, 1f);
                        x = a * 1200f - u * 420f; y = -60f + u * 1040f; ang = 118f; stretch = 9f; size = 2f + s * 1.2f; alpha = 0.55f;
                        break;
                    }
                    default: // spore
                        y = 900f - Mathf.Repeat(T * (0.03f + s * 0.03f) + b, 1f) * 900f; x += Mathf.Sin(T * 0.7f + b * 20f) * 50f; alpha = 0.35f + 0.4f * Mathf.Sin(T * 1.5f + a * 20f);
                        break;
                }
                Quad(vh, x, y, size * stretch, 1f / stretch, ang, alpha);
            }
        }

        /// <summary>菱形：len 是半长，ratio 是宽与长之比。</summary>
        private void Quad(VertexHelper vh, float x, float y, float len, float ratio, float deg, float alpha)
        {
            Color c = _c;
            c.a = Mathf.Clamp01(alpha) * Master;
            if (c.a <= 0.01f) return;
            Vector2 o = _owner.ToLocal(x, y);
            float r = deg * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * (len * _owner.Zoom), w = new Vector2(-d.y, d.x) * ratio;
            int i = vh.currentVertCount;
            vh.AddVert(o + d, c, Vector2.zero);
            vh.AddVert(o + w, c, Vector2.zero);
            vh.AddVert(o - d, c, Vector2.zero);
            vh.AddVert(o - w, c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
