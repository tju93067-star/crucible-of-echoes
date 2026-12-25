using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>子弹身后拖的线。</summary>
    public enum Rib { None, Taper, Brush, Bolt, Dash, Staff, Beam, Prism, Vine, Silk, Twin, Rings }

    /// <summary>
    /// 所有拖尾合成一张网格一次画完。每条拖尾记住最近走过的点，越老越细；子弹没了，尾巴自己收完再消失。
    /// </summary>
    public class ShotTrails : MonoBehaviour
    {
        public class Trail
        {
            internal readonly Vector2[] P = new Vector2[Cap];
            internal readonly float[] T = new float[Cap];
            internal readonly int[] N = new int[Cap];
            internal int Head, Count, Serial;
            internal Rib Kind;
            internal Color32 A, B;
            internal float Width, Life, Seed;
            internal bool Ended;
        }

        private const int Cap = 26;
        private const int MaxQuads = 7000;
        /// <summary>自己拼的网格不会自动换算颜色：工程用线性空间，直接填进去会发白，要先转。</summary>
        internal static Color32 Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? (Color32)c.linear : (Color32)c;
        private static readonly Color32 Ink = Lin(new Color32(22, 17, 31, 255));
        private static readonly Color32 Straw = Lin(new Color32(255, 230, 168, 255)), Mint = Lin(new Color32(168, 240, 216, 255));
        private static readonly Color32 White = new Color32(255, 255, 255, 255);
        private static ShotTrails _i;

        private readonly List<Trail> _live = new List<Trail>(256);
        private readonly Stack<Trail> _pool = new Stack<Trail>(256);
        private Mesh _mesh, _shadowMesh;
        private Vector3[] _v = new Vector3[MaxQuads * 4];
        private Color32[] _c = new Color32[MaxQuads * 4];
        private int[] _tri = new int[MaxQuads * 6];
        private int _q;
        private struct Spot { public Vector2 At; public float R; }
        private readonly List<Spot> _spots = new List<Spot>(64);
        private struct Arc { public Vector2 A, B; public Color32 C; public float W; }
        private readonly List<Arc> _arcs = new List<Arc>(32);
        private readonly Vector2[] _pt = new Vector2[Cap + 1];
        private readonly Vector2[] _nm = new Vector2[Cap + 1];
        private readonly float[] _u = new float[Cap + 1];
        private readonly int[] _n = new int[Cap + 1];
        private readonly float[] _s = new float[Cap + 1], _w = new float[Cap + 1];
        private readonly Color32[] _cl = new Color32[Cap + 1];

        public static int LiveCount => _i != null ? _i._live.Count : 0;

        public static void Create(Transform parent, Material mat)
        {
            var go = new GameObject("ShotTrails");
            go.transform.SetParent(parent, false);
            _i = go.AddComponent<ShotTrails>();
            for (int i = 0; i < MaxQuads; i++)
            {
                int q = i * 4, t = i * 6;
                _i._tri[t] = q; _i._tri[t + 1] = q + 1; _i._tri[t + 2] = q + 2; _i._tri[t + 3] = q; _i._tri[t + 4] = q + 2; _i._tri[t + 5] = q + 3;
            }
            _i._mesh = _i.Layer("Ribbons", go.transform, mat, SortingOrders.Projectile - 1);
            _i._shadowMesh = _i.Layer("ShotShadows", go.transform, mat, SortingOrders.Shadow + 2);
        }

        private Mesh Layer(string n, Transform parent, Material mat, int order)
        {
            var go = new GameObject(n);
            go.transform.SetParent(parent, false);
            var m = new Mesh { name = n };
            m.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.sortingOrder = order;
            return m;
        }

        public static Trail Begin(Rib kind, Vector2 at, Color a, Color b, float width, float life)
        {
            if (_i == null || kind == Rib.None || _i._live.Count > 420) return null;
            Trail t = _i._pool.Count > 0 ? _i._pool.Pop() : new Trail();
            t.Kind = kind; t.A = Lin(a); t.B = Lin(b); t.Width = width; t.Life = life; t.Ended = false;
            t.Head = 0; t.Count = 0; t.Serial = 0; t.Seed = Random.value * 10f;
            _i._live.Add(t);
            Push(t, at);
            return t;
        }

        /// <summary>每帧把子弹现在的位置交进来；离上一点太近时只挪动最新点。</summary>
        public static void Push(Trail t, Vector2 at)
        {
            if (t == null || t.Ended) return;
            float step = t.Life > 0.4f ? 0.30f : 0.19f;
            if (t.Count >= 2)
            {
                int prev = (t.Head + Cap - 1) % Cap;
                if ((t.P[prev] - at).sqrMagnitude < step * step) { t.P[t.Head] = at; t.T[t.Head] = Time.time; return; }
            }
            if (t.Count > 0) t.Head = (t.Head + 1) % Cap;
            t.P[t.Head] = at;
            t.T[t.Head] = Time.time;
            t.N[t.Head] = t.Serial++;
            if (t.Count < Cap) t.Count++;
        }

        public static void End(Trail t) { if (t != null) t.Ended = true; }

        public static void Clear()
        {
            if (_i == null) return;
            foreach (Trail t in _i._live) { t.Ended = true; t.Count = 0; }
        }

        /// <summary>画一帧落在地上的影子（抛物线弹丸）。</summary>
        public static void Shadow(Vector2 at, float r) { if (_i != null && _i._spots.Count < 120) _i._spots.Add(new Spot { At = at, R = r }); }

        /// <summary>画一帧两点之间的电弧（互相牵着电的子弹）。</summary>
        public static void Link(Vector2 a, Vector2 b, Color c, float w) { if (_i != null && _i._arcs.Count < 60) _i._arcs.Add(new Arc { A = a, B = b, C = Lin(c), W = w }); }

        // ------------------------------------------------------------------ 画
        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col)
        {
            if (_q >= MaxQuads) return;
            int i = _q++ * 4;
            _v[i] = a; _v[i + 1] = b; _v[i + 2] = c; _v[i + 3] = d;
            _c[i] = _c[i + 1] = _c[i + 2] = _c[i + 3] = col;
        }

        private void Line(Vector2 a, Vector2 b, float wa, float wb, Color32 col)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            d.Normalize();
            var n = new Vector2(-d.y, d.x);
            Quad(a + n * wa, b + n * wb, b - n * wb, a - n * wa, col);
        }

        /// <summary>沿整条尾巴画一根带子：_s 是横向偏移，_w 是半宽，_cl 是颜色，画之前逐点填好。</summary>
        private void Strip(int count)
        {
            for (int k = 0; k < count - 1; k++)
            {
                float wa = _w[k], wb = _w[k + 1];
                if (wa <= 0.002f && wb <= 0.002f) continue;
                Vector2 a = _pt[k] + _nm[k] * _s[k], b = _pt[k + 1] + _nm[k + 1] * _s[k + 1];
                Quad(a + _nm[k] * wa, b + _nm[k + 1] * wb, b - _nm[k + 1] * wb, a - _nm[k] * wa, _cl[k]);
            }
        }

        private static float Hash(float x) { x = Mathf.Sin(x * 127.1f) * 43758.5453f; return (x - Mathf.Floor(x)) * 2f - 1f; }

        private void LateUpdate()
        {
            float now = Time.time;
            _q = 0;
            int flick = (int)(now * 22f);
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                Trail t = _live[i];
                while (t.Count > 0 && now - t.T[(t.Head + Cap - t.Count + 1) % Cap] > t.Life) t.Count--;
                if (t.Count == 0)
                {
                    if (!t.Ended) continue;
                    _pool.Push(t);
                    _live[i] = _live[_live.Count - 1];
                    _live.RemoveAt(_live.Count - 1);
                    continue;
                }
                if (t.Count < 2) continue;
                int c = t.Count;
                for (int k = 0; k < c; k++)
                {
                    int id = (t.Head + Cap - k) % Cap;
                    _pt[k] = t.P[id];
                    _u[k] = Mathf.Clamp01((now - t.T[id]) / t.Life);
                    _n[k] = t.N[id];
                }
                _u[c - 1] = 1f;
                for (int k = 0; k < c; k++)
                {
                    Vector2 d = _pt[Mathf.Max(0, k - 1)] - _pt[Mathf.Min(c - 1, k + 1)];
                    float m = d.magnitude;
                    _nm[k] = m > 1e-4f ? new Vector2(-d.y, d.x) / m : Vector2.up;
                }
                Draw(t, c, now, flick);
            }
            foreach (Arc a in _arcs) Bolt(a.A, a.B, a.C, a.W, flick);
            _arcs.Clear();
            Upload(_mesh);

            _q = 0;
            var dark = new Color32(10, 6, 16, 120);
            foreach (Spot s in _spots)
            {
                float r = s.R, h = s.R * 0.45f;
                Quad(s.At + new Vector2(-r, -h * 0.5f), s.At + new Vector2(-r, h * 0.5f), s.At + new Vector2(r, h * 0.5f), s.At + new Vector2(r, -h * 0.5f), dark);
                Quad(s.At + new Vector2(-r * 0.7f, h * 0.5f), s.At + new Vector2(-r * 0.7f, h), s.At + new Vector2(r * 0.7f, h), s.At + new Vector2(r * 0.7f, h * 0.5f), dark);
                Quad(s.At + new Vector2(-r * 0.7f, -h), s.At + new Vector2(-r * 0.7f, -h * 0.5f), s.At + new Vector2(r * 0.7f, -h * 0.5f), s.At + new Vector2(r * 0.7f, -h), dark);
            }
            _spots.Clear();
            Upload(_shadowMesh);
        }

        private void Upload(Mesh m)
        {
            m.Clear();
            if (_q == 0) return;
            m.SetVertices(_v, 0, _q * 4);
            m.SetColors(_c, 0, _q * 4);
            m.SetTriangles(_tri, 0, _q * 6, 0, false);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        }

        private void Bolt(Vector2 a, Vector2 b, Color32 col, float w, int flick)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.1f) return;
            Vector2 n = new Vector2(-d.y, d.x) / len;
            int seg = Mathf.Clamp((int)(len / 0.28f), 2, 12);
            for (int pass = 0; pass < 3; pass++)
            {
                float pw = pass == 0 ? w + 0.035f : (pass == 1 ? w : w * 0.4f);
                Vector2 last = a;
                for (int k = 1; k <= seg; k++)
                {
                    Vector2 p = Vector2.Lerp(a, b, k / (float)seg);
                    if (k < seg) p += n * (Hash(k * 3.7f + flick * 1.3f + a.x) * 0.17f);
                    Line(last, p, pw, pw, pass == 0 ? Ink : (pass == 1 ? col : White));
                    last = p;
                }
            }
        }

        private void Draw(Trail t, int c, float now, int flick)
        {
            float w = t.Width;
            Color32 A = t.A, B = t.B;
            switch (t.Kind)
            {
                case Rib.Taper:
                    { for (int k = 0; k < c; k++) { _s[k] = 0f; _w[k] = (w + 0.045f) * (1f - _u[k]); _cl[k] = Ink; } Strip(c); }
                    { for (int k = 0; k < c; k++) { _s[k] = 0f; _w[k] = w * (1f - _u[k]); _cl[k] = Color32.Lerp(A, B, _u[k] * 1.3f); } Strip(c); }
                    { for (int k = 0; k < c; k++) { _s[k] = w * 0.2f; _w[k] = w * 0.28f * Mathf.Max(0f, 1f - _u[k] * 1.8f); _cl[k] = White; } Strip(c); }
                    break;

                case Rib.Beam: // 光束：粗细几乎不变，最后一起变细熄灭
                    float Bw(int k) => _u[k] < 0.35f ? 1f : 1f - (_u[k] - 0.35f) / 0.65f;
                    { for (int k = 0; k < c; k++) { _s[k] = 0f; _w[k] = (w + 0.05f) * Bw(k); _cl[k] = B; } Strip(c); }
                    { for (int k = 0; k < c; k++) { _s[k] = 0f; _w[k] = w * 0.72f * Bw(k); _cl[k] = A; } Strip(c); }
                    { for (int k = 0; k < c; k++) { _s[k] = 0f; _w[k] = w * 0.34f * Bw(k); _cl[k] = White; } Strip(c); }
                    break;

                case Rib.Brush: // 毛笔：粗细不匀，收笔时飞白成几缕
                    float Bn(int k) => 0.72f + 0.34f * Hash(_n[k] * 0.37f + t.Seed);
                    { for (int k = 0; k < c; k++) { _s[k] = 0f; _w[k] = (w * Mathf.Pow(1f - _u[k], 0.55f) + 0.03f) * Bn(k) * (_u[k] < 0.55f ? 1f : 0f); _cl[k] = B; } Strip(c); }
                    { for (int k = 0; k < c; k++) { _s[k] = 0f; _w[k] = w * Mathf.Pow(1f - _u[k], 0.55f) * Bn(k) * (_u[k] < 0.55f ? 1f : 0f); _cl[k] = A; } Strip(c); }
                    for (int s = -1; s <= 1; s++) { int j = s; { for (int k = 0; k < c; k++) { _s[k] = j * w * 0.55f; _w[k] = _u[k] < 0.42f ? 0f : w * 0.17f * (1f - _u[k]) * 2f * (Hash(_n[k] * 1.9f + j) > -0.45f ? 1f : 0f); _cl[k] = A; } Strip(c); } }
                    { for (int k = 0; k < c; k++) { _s[k] = w * 0.34f; _w[k] = w * 0.09f * Mathf.Max(0f, 1f - _u[k] * 1.6f); _cl[k] = B; } Strip(c); }
                    break;

                case Rib.Bolt:
                    float Bj(int k) => k == 0 ? 0f : Hash(_n[k] * 2.3f + flick + t.Seed) * w * 2.6f;
                    { for (int k = 0; k < c; k++) { _s[k] = Bj(k); _w[k] = (w + 0.03f) * (1f - _u[k] * 0.8f); _cl[k] = B; } Strip(c); }
                    { for (int k = 0; k < c; k++) { _s[k] = Bj(k); _w[k] = w * 0.55f * (1f - _u[k]); _cl[k] = A; } Strip(c); }
                    { for (int k = 0; k < c; k++) { _s[k] = Bj(k); _w[k] = w * 0.24f * (1f - _u[k]); _cl[k] = White; } Strip(c); }
                    break;

                case Rib.Dash:
                    { for (int k = 0; k < c; k++) { _s[k] = 0f; _w[k] = _n[k] % 3 == 0 ? 0f : (w + 0.03f) * (1f - _u[k]); _cl[k] = Ink; } Strip(c); }
                    { for (int k = 0; k < c; k++) { _s[k] = 0f; _w[k] = _n[k] % 3 == 0 ? 0f : w * (1f - _u[k]); _cl[k] = _n[k] % 2 == 0 ? A : B; } Strip(c); }
                    break;

                case Rib.Staff: // 五线谱，音符挂在线上
                    for (int s = -2; s <= 2; s++) { int j = s; { for (int k = 0; k < c; k++) { _s[k] = j * w * (1f - _u[k] * 0.55f) + Mathf.Sin(_n[k] * 0.9f + now * 6f) * 0.035f; _w[k] = 0.016f * (1f - _u[k] * 0.6f); _cl[k] = Color32.Lerp(A, B, _u[k]); } Strip(c); } }
                    for (int k = 1; k < c; k++)
                    {
                        if (_n[k] % 4 != 0) continue;
                        Vector2 p = _pt[k] + _nm[k] * ((_n[k] / 4 * 3 % 5 - 2) * w * (1f - _u[k] * 0.55f));
                        float r = 0.07f * (1f - _u[k]) + 0.015f;
                        Quad(p + new Vector2(-r * 1.2f, 0f), p + new Vector2(0f, r), p + new Vector2(r * 1.2f, 0f), p + new Vector2(0f, -r), A);
                        Line(p + new Vector2(r, 0f), p + new Vector2(r, r * 3.6f), 0.014f, 0.014f, A);
                    }
                    break;

                case Rib.Prism:
                    { for (int k = 0; k < c; k++) { _s[k] = 0f; _w[k] = (w + 0.035f) * (1f - _u[k]); _cl[k] = Ink; } Strip(c); }
                    for (int s = 0; s < 4; s++)
                    {
                        int j = s;
                        Color32 pc = s == 0 ? A : (s == 1 ? Straw : (s == 2 ? Mint : B));
                        { for (int k = 0; k < c; k++) { _s[k] = (j - 1.5f) * w * 0.5f * (1f - _u[k]); _w[k] = w * 0.25f * (1f - _u[k]); _cl[k] = pc; } Strip(c); }
                    }
                    break;

                case Rib.Vine: // 藤蔓：粗茎，左右交替长叶和刺
                    { for (int k = 0; k < c; k++) { _s[k] = Mathf.Sin(_n[k] * 1.1f) * 0.05f; _w[k] = (w + 0.04f) * (1f - _u[k] * _u[k]); _cl[k] = Ink; } Strip(c); }
                    { for (int k = 0; k < c; k++) { _s[k] = Mathf.Sin(_n[k] * 1.1f) * 0.05f; _w[k] = w * (1f - _u[k] * _u[k]); _cl[k] = Color32.Lerp(A, B, _u[k]); } Strip(c); }
                    for (int k = 1; k < c; k++)
                    {
                        if (_n[k] % 2 != 0) continue;
                        float grow = Mathf.Clamp01(_u[k] * 4f) * Mathf.Clamp01((1f - _u[k]) * 3f), side = _n[k] % 4 == 0 ? 1f : -1f, L = 0.24f * grow;
                        Vector2 p = _pt[k] + _nm[k] * (Mathf.Sin(_n[k] * 1.1f) * 0.05f), f = new Vector2(_nm[k].y, -_nm[k].x), tip = p + (_nm[k] * side + f * 0.5f) * L, mid = Vector2.Lerp(p, tip, 0.45f);
                        Vector2 q = new Vector2(-(tip - p).y, (tip - p).x) * 0.34f;
                        Quad(p, mid + q * 1.35f, p + (tip - p) * 1.16f, mid - q * 1.35f, Ink);
                        Quad(p, mid + q, tip, mid - q, _n[k] % 8 < 4 ? A : B);
                    }
                    break;

                case Rib.Silk:
                    float Sw(int k) => Mathf.Sin(_n[k] * 0.8f - now * 9f + t.Seed) * w * 1.6f * _u[k];
                    { for (int k = 0; k < c; k++) { _s[k] = Sw(k); _w[k] = (w * 0.5f + 0.02f) * (1f - _u[k]); _cl[k] = B; } Strip(c); }
                    { for (int k = 0; k < c; k++) { _s[k] = Sw(k); _w[k] = w * 0.36f * (1f - _u[k]); _cl[k] = A; } Strip(c); }
                    { for (int k = 0; k < c; k++) { _s[k] = -Sw(k); _w[k] = w * 0.18f * (1f - _u[k]); _cl[k] = A; } Strip(c); }
                    break;

                case Rib.Twin:
                    for (int s = -1; s <= 1; s += 2) { int j = s; { for (int k = 0; k < c; k++) { _s[k] = j * w * (1f - _u[k] * 0.3f); _w[k] = w * 0.42f * (1f - _u[k]) + 0.012f; _cl[k] = Ink; } Strip(c); } { for (int k = 0; k < c; k++) { _s[k] = j * w * (1f - _u[k] * 0.3f); _w[k] = w * 0.34f * (1f - _u[k]); _cl[k] = j > 0 ? A : B; } Strip(c); } }
                    break;

                case Rib.Rings: // 声波：一道道弧线离开弹丸越张越大
                    for (int k = 1; k < c; k++)
                    {
                        if (_n[k] % 3 != 0) continue;
                        float r = w * (0.7f + _u[k] * 1.5f), th = 0.045f * (1f - _u[k]) + 0.008f;
                        Vector2 f = new Vector2(_nm[k].y, -_nm[k].x), last = Vector2.zero;
                        for (int s = -3; s <= 3; s++)
                        {
                            float a = s * 0.36f;
                            Vector2 p = _pt[k] + _nm[k] * (Mathf.Sin(a) * r) + f * ((Mathf.Cos(a) - 1f) * r * 0.9f);
                            if (s > -3) Line(last, p, th, th, Color32.Lerp(A, B, _u[k]));
                            last = p;
                        }
                    }
                    break;
            }
        }
    }
}
