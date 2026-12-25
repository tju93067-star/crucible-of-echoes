using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 战斗留在地上的东西：弹壳、碎块、焦痕、泼溅、裂纹。压得很暗，永远盖不住子弹；一直留到离开这一层，回头路上看得见自己打过的仗。
    /// </summary>
    public class FloorScars : MonoBehaviour
    {
        private const int MaxBits = 1400, MaxStains = 90;
        private static FloorScars _now;

        private readonly Vector3[] _v = new Vector3[MaxBits * 4];
        private readonly Color32[] _c = new Color32[MaxBits * 4];
        private readonly List<SpriteRenderer> _stains = new List<SpriteRenderer>(MaxStains);
        private int _bit, _stain;
        private bool _dirty;
        private Mesh _mesh;

        public static int Bits => _now != null ? _now._bit : 0;
        public static int Stains => _now != null ? _now._stain : 0;

        public static void Create(Transform parent, Material mat)
        {
            var go = new GameObject("FloorScars");
            go.transform.SetParent(parent, false);
            _now = go.AddComponent<FloorScars>();
            Mesh m = _now._mesh = new Mesh { name = "FloorScars" };
            m.MarkDynamic();
            var tris = new int[MaxBits * 6];
            for (int i = 0; i < MaxBits; i++)
            {
                int q = i * 4, t = i * 6;
                tris[t] = q; tris[t + 1] = q + 1; tris[t + 2] = q + 2; tris[t + 3] = q; tris[t + 4] = q + 2; tris[t + 5] = q + 3;
            }
            m.vertices = _now._v;
            m.colors32 = _now._c;
            m.uv = new Vector2[MaxBits * 4];
            m.triangles = tris;
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = SortingOrders.FloorDecal + 4;
        }

        private static bool Solid(Vector2 at)
        {
            DungeonGenerator dg = DungeonGenerator.Instance;
            if (dg == null || dg.CurrentRoom == null || GameManager.Instance == null || !GameManager.Instance.IsInRun) return false;
            return !dg.CurrentRoom.HoleAt(at) && !dg.IsSolidAtWorld(at);
        }

        /// <summary>一块落定的碎屑。颜色是已经转好的。</summary>
        public static void Bit(Vector2 at, float rot, float size, Color32 col)
        {
            if (_now == null || !Solid(at)) return;
            int q = _now._bit++ % MaxBits * 4;
            Vector2 a = new Vector2(Mathf.Cos(rot * Mathf.Deg2Rad), Mathf.Sin(rot * Mathf.Deg2Rad)) * (size * 0.5f), b = new Vector2(-a.y, a.x);
            _now._v[q] = at - a - b; _now._v[q + 1] = at - a + b; _now._v[q + 2] = at + a + b; _now._v[q + 3] = at + a - b;
            _now._c[q] = _now._c[q + 1] = _now._c[q + 2] = _now._c[q + 3] = col;
            _now._dirty = true;
        }

        /// <summary>一片印子。kind：soot 焦痕、splat 泼溅、crack 裂纹、shard 冰渣。洞边和墙根放不下就不留。</summary>
        public static bool Stain(string kind, Vector2 at, float width, Color col)
        {
            if (_now == null) return false;
            float r = width * 0.42f;
            for (int i = 0; i < 8; i++)
                if (!Solid(at + new Vector2(Mathf.Cos(i * Mathf.PI / 4f) * r, Mathf.Sin(i * Mathf.PI / 4f) * r * 0.72f))) return false;
            Sprite[] art = ShotArt.Get("scar_" + kind);
            SpriteRenderer sr;
            int slot = _now._stain++ % MaxStains;
            if (slot < _now._stains.Count) sr = _now._stains[slot];
            else
            {
                sr = new GameObject("Stain").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(_now.transform, false);
                _now._stains.Add(sr);
            }
            sr.enabled = true;
            sr.sprite = art[Random.Range(0, art.Length)];
            sr.sortingOrder = SortingOrders.FloorDecal + 2;
            sr.flipX = Random.value < 0.5f;
            sr.flipY = Random.value < 0.5f;
            sr.transform.position = at;
            sr.transform.localScale = Vector3.one * (width / sr.sprite.bounds.size.x);
            sr.color = col;
            return true;
        }

        public static void Clear()
        {
            if (_now == null) return;
            System.Array.Clear(_now._v, 0, _now._v.Length);
            _now._bit = _now._stain = 0;
            _now._dirty = true;
            foreach (SpriteRenderer s in _now._stains) if (s != null) s.enabled = false;
        }

        private void LateUpdate()
        {
            if (!_dirty) return;
            _dirty = false;
            _mesh.vertices = _v;
            _mesh.colors32 = _c;
        }
    }
}
