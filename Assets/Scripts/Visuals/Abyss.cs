using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 房间底下的深渊：每层一张四方连续的暗色木刻，跟着镜头错位移动，看起来在很深的地方。
    /// 房间和走廊下面加崖壁和一圈投影，像一块块浮在上面的石台。
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class Abyss : MonoBehaviour
    {
        private const float TileW = 21.6f, TileH = 16.2f, Follow = 0.62f; // Follow 越大，看起来越深
        private static readonly float[] Bright = { 0.62f, 0.60f, 0.55f, 0.85f, 0.62f, 0.72f, 0.55f, 0.85f, 0.85f, 0.46f, 0.50f };
        private static readonly Vector2[] Drift =
        {
            Vector2.zero, new Vector2(0.22f, 0f), new Vector2(0.10f, 0.03f), Vector2.zero, new Vector2(0.12f, 0f),
            Vector2.zero, Vector2.zero, new Vector2(0.05f, 0.02f), new Vector2(-0.08f, 0.05f), Vector2.zero, new Vector2(0.14f, 0f)
        };

        private static Material _white;
        private static Material _tiles;

        private readonly Vector3[] _v = new Vector3[4];
        private readonly Vector2[] _uv = new Vector2[4];
        private readonly Color[] _c = new Color[4];
        private Mesh _mesh;
        private MeshRenderer _mr;
        private Material _mat;
        private Texture2D _tex;
        private int _shown = -1;

        private void Awake()
        {
            _mesh = new Mesh { name = "Abyss" };
            _mesh.MarkDynamic();
            _mesh.vertices = _v;
            _mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _mr = gameObject.AddComponent<MeshRenderer>();
            _mr.sortingOrder = SortingOrders.VoidBg;
            _mr.enabled = false;
        }

        private void LateUpdate()
        {
            GameManager gm = GameManager.Instance;
            Camera cam = Camera.main;
            if (gm == null || cam == null || AtmosphereController.Instance == null) return;

            int want = gm.IsInRun ? (int)gm.CurrentChamber % 10 : 10;
            if (want != _shown || _tex == null)
            {
                Texture2D old = _tex;
                _tex = Resources.Load<Texture2D>("Abyss/ab_" + want);
                _shown = want;
                if (_mat == null) _mat = NewMat();
                _mat.mainTexture = _tex;
                _mr.sharedMaterial = _mat;
                _mr.enabled = _tex != null;
                if (old != null && old != _tex) Resources.UnloadAsset(old);
            }
            if (_tex == null) return;

            Vector2 at = cam.transform.position;
            float hh = cam.orthographicSize + 1f, hw = cam.orthographicSize * cam.aspect + 1.5f, t = Time.time;
            Vector2 sway = Drift[want] * t + new Vector2(Mathf.Sin(t * 0.13f), Mathf.Cos(t * 0.11f)) * 0.35f;
            float b = Bright[want] * (1f + 0.07f * Mathf.Sin(t * 0.9f));
            Color c = new Color(b, b, b, 1f);
            for (int i = 0; i < 4; i++)
            {
                var p = new Vector2(at.x + (i == 0 || i == 3 ? -hw : hw), at.y + (i < 2 ? -hh : hh));
                _v[i] = p;
                Vector2 q = p - at * Follow + sway;
                _uv[i] = new Vector2(q.x / TileW, q.y / TileH);
                _c[i] = c;
            }
            transform.position = Vector3.zero;
            _mesh.vertices = _v;
            _mesh.uv = _uv;
            _mesh.colors = _c;
        }

        /// <summary>网格用的不受光材质，和火花、弹道同一种。</summary>
        private static Material NewMat()
        {
            Shader sh = Shader.Find("Sprites/Default");
            return new Material(sh != null ? sh : Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
        }

        // ------------------------------------------------------------------ 石台的厚度
        /// <summary>给一块矩形地面加崖壁（只在下沿）和四周的投影。跟着 parent 一起隐藏，密室不会露馅。</summary>
        public static void AddLedge(Transform parent, Rect r, ChamberId chamber, bool cliff = true, bool shade = true)
        {
            if (AtmosphereController.Instance == null) return;
            if (_white == null) _white = NewMat();
            _white.mainTexture = Texture2D.whiteTexture;
            var v = new List<Vector3>();
            var u = new List<Vector2>();
            var c = new List<Color>();
            var t = new List<int>();

            // 投影：几圈由浓到淡，整体往下偏一点
            float[] grow = { -0.6f, 0.35f, 0.9f, 1.7f, 2.9f }, alpha = { 0.86f, 0.70f, 0.42f, 0.15f, 0f };
            for (int i = 0; i < grow.Length; i++)
                for (int k = 0; k < 16; k++)
                {
                    float a = (k + 0.5f) * Mathf.PI / 8f, g = grow[i], cx = Mathf.Cos(a), cy = Mathf.Sin(a);
                    float round = Mathf.Max(0f, g) + 0.6f; // 圆角
                    var p = new Vector2((cx > 0f ? r.xMax : r.xMin) + cx * round - Mathf.Sign(cx) * 0.6f * Mathf.Abs(cx), (cy > 0f ? r.yMax : r.yMin) + cy * round - Mathf.Sign(cy) * 0.6f * Mathf.Abs(cy));
                    v.Add(p + Vector2.down * 0.9f);
                    u.Add(new Vector2(0.5f, 0.5f));
                    c.Add(new Color(0.004f, 0.002f, 0.008f, alpha[i]));
                    if (i == 0) continue;
                    int n = i * 16 + k, m = i * 16 + (k + 1) % 16;
                    t.Add(n); t.Add(m); t.Add(n - 16); t.Add(m); t.Add(m - 16); t.Add(n - 16);
                }
            if (shade) Make(parent, "Shade", v, u, c, t, _white, SortingOrders.VoidBg + 4);
            if (!cliff) return;

            // 崖壁：墙砖往下再砌两排，越深越暗，最后化进黑里
            v.Clear(); u.Clear(); c.Clear(); t.Clear();
            int w = Mathf.RoundToInt(r.width);
            Sprite s0 = TileArt.Wall(chamber, new Vector2(r.xMin + 0.5f, 0f));
            if (_tiles == null) _tiles = NewMat();
            _tiles.mainTexture = s0.texture;
            float[] lum = { 0.20f, 0.085f, 0.03f, 0f }, fade = { 1f, 1f, 0.85f, 0f };
            for (int x = 0; x < w; x++)
            {
                Sprite s = TileArt.Wall(chamber, new Vector2(r.xMin + x + 0.5f, 0f));
                float tw = s.texture.width, th = s.texture.height;
                Rect q = s.textureRect;
                for (int row = 0; row < 3; row++)
                    {
                        int n = v.Count;
                        float y1 = r.yMin - row * 0.9f, y0 = y1 - 0.9f;
                        v.Add(new Vector3(r.xMin + x, y0)); v.Add(new Vector3(r.xMin + x + 1f, y0)); v.Add(new Vector3(r.xMin + x + 1f, y1)); v.Add(new Vector3(r.xMin + x, y1));
                        u.Add(new Vector2(q.xMin / tw, q.yMin / th)); u.Add(new Vector2(q.xMax / tw, q.yMin / th)); u.Add(new Vector2(q.xMax / tw, q.yMax / th)); u.Add(new Vector2(q.xMin / tw, q.yMax / th));
                        Color lo = new Color(lum[row + 1], lum[row + 1], lum[row + 1] * 1.2f, fade[row + 1]), hi = new Color(lum[row], lum[row], lum[row] * 1.2f, fade[row]);
                        c.Add(lo); c.Add(lo); c.Add(hi); c.Add(hi);
                        t.Add(n); t.Add(n + 1); t.Add(n + 2); t.Add(n); t.Add(n + 2); t.Add(n + 3);
                    }
            }
            Make(parent, "Cliff", v, u, c, t, _tiles, SortingOrders.VoidBg + 6);
        }

        /// <summary>破洞上沿往下垂的断面：上亮下暗，很快没进黑里。x 是左边，y 是洞的上沿。</summary>
        public static void AddDrop(Transform parent, float x, float y, int w, ChamberId chamber)
        {
            var v = new List<Vector3>();
            var u = new List<Vector2>();
            var c = new List<Color>();
            var t = new List<int>();
            float[] lum = { 0.40f, 0.17f, 0.05f, 0f }, fade = { 1f, 0.95f, 0.55f, 0f }, deep = { 0f, 0.56f, 0.98f, 1.5f };
            if (_tiles == null) _tiles = NewMat();
            for (int i = 0; i < w; i++)
            {
                Sprite s = TileArt.Wall(chamber, new Vector2(x + i + 0.5f, 0f));
                _tiles.mainTexture = s.texture;
                float tw = s.texture.width, th = s.texture.height;
                Rect q = s.textureRect;
                for (int row = 0; row < 3; row++)
                {
                    int n = v.Count;
                    float y1 = y - deep[row], y0 = y - deep[row + 1], brick = q.yMin + q.height * 0.64f; // 只取砖，不要檐口
                    v.Add(new Vector3(x + i, y0)); v.Add(new Vector3(x + i + 1f, y0)); v.Add(new Vector3(x + i + 1f, y1)); v.Add(new Vector3(x + i, y1));
                    u.Add(new Vector2(q.xMin / tw, q.yMin / th)); u.Add(new Vector2(q.xMax / tw, q.yMin / th)); u.Add(new Vector2(q.xMax / tw, brick / th)); u.Add(new Vector2(q.xMin / tw, brick / th));
                    Color lo = new Color(lum[row + 1], lum[row + 1], lum[row + 1] * 1.2f, fade[row + 1]), hi = new Color(lum[row], lum[row], lum[row] * 1.2f, fade[row]);
                    c.Add(lo); c.Add(lo); c.Add(hi); c.Add(hi);
                    t.Add(n); t.Add(n + 1); t.Add(n + 2); t.Add(n); t.Add(n + 2); t.Add(n + 3);
                }
            }
            Make(parent, "Drop", v, u, c, t, _tiles, SortingOrders.VoidBg + 7);
        }

        private static void Make(Transform parent, string name, List<Vector3> v, List<Vector2> u, List<Color> c, List<int> t, Material mat, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetUVs(0, u);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.GetComponent<MeshRenderer>().sortingOrder = order;
            go.AddComponent<OwnedMesh>().Mesh = m;
        }

        /// <summary>网格不归场景管，跟着物体一起销毁，换层时不漏内存。</summary>
        private class OwnedMesh : MonoBehaviour
        {
            public Mesh Mesh;
            private void OnDestroy() { if (Mesh != null) Destroy(Mesh); }
        }
    }
}
