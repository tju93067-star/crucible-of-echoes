using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 轻量碎屑系统：所有火花、尘土、弹壳、碎片合成一张网格，一次绘制，不产生垃圾内存。
    /// 每个碎屑有离地高度，弹壳和碎片会落地弹跳。
    /// </summary>
    public class ParticleField : MonoBehaviour
    {
        private struct P
        {
            public Vector2 Pos, Vel;
            public float Height, VHeight, Gravity, Drag, Rot, Spin, Size, Stretch, Life, MaxLife, Grow;
            public Color32 Col;
            public bool Keep; // 落定后留在地上
        }

        private const int Max = 1500;
        private static ParticleField _air, _ground;

        private readonly P[] _ps = new P[Max];
        private readonly Vector3[] _v = new Vector3[Max * 4];
        private readonly Color32[] _c = new Color32[Max * 4];
        private int _count;
        private Mesh _mesh;
        private int _drawn;

        public static int LiveCount => (_air != null ? _air._count : 0) + (_ground != null ? _ground._count : 0);

        public static void Create(Transform parent, Material mat)
        {
            _air = Make("Sparks", parent, mat, SortingOrders.BeamAndVfx + 1);
            _ground = Make("Debris", parent, mat, SortingOrders.Shadow + 1);
        }

        private static ParticleField Make(string name, Transform parent, Material mat, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<ParticleField>();
            f._mesh = new Mesh { name = name };
            f._mesh.MarkDynamic();
            var tris = new int[Max * 6];
            for (int i = 0; i < Max; i++)
            {
                int q = i * 4, t = i * 6;
                tris[t] = q; tris[t + 1] = q + 1; tris[t + 2] = q + 2; tris[t + 3] = q; tris[t + 4] = q + 2; tris[t + 5] = q + 3;
            }
            f._mesh.vertices = f._v;
            f._mesh.colors32 = f._c;
            f._mesh.uv = new Vector2[Max * 4];
            f._mesh.triangles = tris;
            f._mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            go.AddComponent<MeshFilter>().sharedMesh = f._mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = order;
            return f;
        }

        private void Add(P p)
        {
            p.Col = ShotTrails.Lin(p.Col);
            if (_count < Max) _ps[_count++] = p;
            else _ps[Random.Range(0, Max)] = p;
        }

        private static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
        private static float Ang(Vector2 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

        /// <summary>沿方向喷出的细长火花。spread 为半角，180 表示四面八方。</summary>
        public static void Sparks(Vector2 pos, Vector2 dir, int n, float spread, float speed, Color col, float size = 0.055f, float life = 0.22f)
        {
            if (_air == null) return;
            float a = dir.sqrMagnitude > 0.001f ? Ang(dir) : 0f;
            for (int i = 0; i < n; i++)
            {
                float l = life * Random.Range(0.6f, 1.25f);
                _air.Add(new P
                {
                    Pos = pos, Vel = Dir(a + Random.Range(-spread, spread)) * speed * Random.Range(0.35f, 1.15f), Drag = 7f,
                    Size = size * Random.Range(0.7f, 1.2f), Stretch = 0.045f, Life = l, MaxLife = l,
                    Col = Color.Lerp(col, Color.white, Random.Range(0f, 0.65f))
                });
            }
        }

        /// <summary>脚下扬起的尘土，向外散开并缩小消失。</summary>
        public static void Dust(Vector2 pos, Vector2 dir, int n, float spread, float speed, Color col, float size = 0.12f)
        {
            if (_ground == null) return;
            float a = dir.sqrMagnitude > 0.001f ? Ang(dir) : 0f;
            for (int i = 0; i < n; i++)
            {
                float l = Random.Range(0.22f, 0.46f);
                Vector2 d = Dir(a + Random.Range(-spread, spread));
                _ground.Add(new P
                {
                    Pos = pos + d * Random.Range(0f, 0.14f), Vel = d * speed * Random.Range(0.3f, 1.1f), Drag = 5f, VHeight = Random.Range(0.2f, 0.7f),
                    Size = size * Random.Range(0.6f, 1.2f), Life = l, MaxLife = l, Col = Color.Lerp(col, Color.white, Random.Range(0f, 0.18f))
                });
            }
        }

        /// <summary>带重力的碎片：怪物碎块、弹壳、木屑。落地弹两下；keep 的会留在地上。</summary>
        public static void Chunks(Vector2 pos, Vector2 dir, int n, float spread, float speed, Color a, Color b, float size = 0.10f, float height = 0.4f, float life = 0.9f, float hop = 3.2f, bool keep = true)
        {
            if (_ground == null) return;
            float ang = dir.sqrMagnitude > 0.001f ? Ang(dir) : 0f;
            for (int i = 0; i < n; i++)
            {
                float l = life * Random.Range(0.7f, 1.3f);
                _ground.Add(new P
                {
                    Pos = pos + Vector2.down * height, Height = height, Vel = Dir(ang + Random.Range(-spread, spread)) * speed * Random.Range(0.3f, 1.1f), Drag = 2.2f,
                    VHeight = hop * Random.Range(0.5f, 1.2f), Gravity = 14f, Rot = Random.Range(0f, 360f), Spin = Random.Range(-720f, 720f),
                    Size = size * Random.Range(0.55f, 1.25f), Life = l, MaxLife = l, Keep = keep, Col = Color.Lerp(a, b, Random.value)
                });
            }
        }

        /// <summary>缓慢上升的余烬、星点、寒气。</summary>
        public static void Mote(Vector2 pos, Vector2 vel, Color col, float size, float life)
        {
            if (_air == null) return;
            _air.Add(new P { Pos = pos, Vel = vel, Drag = 0.8f, Size = size, Life = life, MaxLife = life, Rot = 45f, Col = col });
        }

        private static Color32 Worn(Color32 c, float k)
        {
            float d = 1f - 0.72f * k;
            return new Color32((byte)(c.r * d), (byte)(c.g * d), (byte)(c.b * d), (byte)(c.a * (1f - 0.22f * k)));
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            for (int i = _count - 1; i >= 0; i--)
            {
                ref P p = ref _ps[i];
                p.Life -= dt;
                if (p.Life <= 0f)
                {
                    if (p.Keep && p.Gravity == 0f) FloorScars.Bit(p.Pos, p.Rot, p.Size, Worn(p.Col, 1f));
                    _ps[i] = _ps[--_count];
                    continue;
                }
                p.Vel *= Mathf.Exp(-p.Drag * dt);
                p.Pos += p.Vel * dt;
                p.VHeight -= p.Gravity * dt;
                p.Height += p.VHeight * dt;
                if (p.Gravity > 0f && p.Height <= 0f)
                {
                    p.Height = 0f;
                    p.VHeight = p.VHeight < -1.2f ? -p.VHeight * 0.38f : 0f;
                    p.Vel *= 0.55f;
                    p.Spin *= 0.4f;
                    if (p.VHeight == 0f) { p.Spin = 0f; p.Gravity = 0f; p.Drag = 12f; }
                }
                p.Rot += p.Spin * dt;
            }

            for (int i = 0; i < _count; i++)
            {
                ref P p = ref _ps[i];
                float t = p.Life / p.MaxLife;
                bool stay = p.Keep && p.Gravity == 0f; // 不缩没，慢慢蒙上灰，最后交给地面
                float s = p.Size * 0.5f * (stay ? 1f : Mathf.Clamp01(t * 2.4f));
                float len = s, rot = p.Rot;
                if (p.Stretch > 0f) { len = s + p.Vel.magnitude * p.Stretch * 0.5f; rot = Ang(p.Vel); }
                Vector2 ax = Dir(rot) * len, ay = Dir(rot + 90f) * s, c = p.Pos + Vector2.up * p.Height;
                int q = i * 4;
                _v[q] = c - ax - ay; _v[q + 1] = c - ax + ay; _v[q + 2] = c + ax + ay; _v[q + 3] = c + ax - ay;
                _c[q] = _c[q + 1] = _c[q + 2] = _c[q + 3] = stay ? Worn(p.Col, Mathf.Clamp01(1.6f - t * 2f)) : p.Col;
            }
            for (int i = _count; i < _drawn; i++)
            {
                int q = i * 4;
                _v[q] = _v[q + 1] = _v[q + 2] = _v[q + 3] = Vector3.zero;
            }
            if (_count == 0 && _drawn == 0) return;
            _drawn = _count;
            _mesh.vertices = _v;
            _mesh.colors32 = _c;
        }
    }
}
