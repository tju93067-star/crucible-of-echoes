using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>每把武器怎么拿：握把、护木（或弓弦）、枪口在贴图上的位置（0~1，左下为原点），以及前伸距离和后坐系数。</summary>
    public struct WeaponHold
    {
        public Vector2 Grip, Fore, Muzzle;
        public bool TwoHanded, Bow;
        public float Reach, Kick;

        public static WeaponHold For(WeaponDefinition def) => GunArt.Hold(def.Id);
    }

    /// <summary>翻滚留下的剪影，用完回收。</summary>
    public class RigGhost : MonoBehaviour
    {
        private static readonly Stack<RigGhost> Pool = new Stack<RigGhost>();
        private readonly List<Color> _cols = new List<Color>();
        private Mesh _mesh;
        private MeshRenderer _mr;
        private Color _color;
        private float _life, _max;
        private bool _hold;

        private void OnDestroy() { if (_mesh != null) Destroy(_mesh); }

        public static RigGhost Spawn(List<Vector3> v, List<Vector2> uv, List<int> tris, Material mat, Color color, float life, bool hold = false)
        {
            RigGhost g = null;
            while (Pool.Count > 0 && g == null) g = Pool.Pop();
            if (g == null)
            {
                var go = new GameObject("RigGhost");
                g = go.AddComponent<RigGhost>();
                g._mesh = new Mesh();
                g._mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = g._mesh;
                g._mr = go.AddComponent<MeshRenderer>();
                g._mr.sortingOrder = SortingOrders.ActorBase - 1;
            }
            g._mesh.Clear();
            g._mesh.SetVertices(v);
            g._mesh.SetUVs(0, uv);
            g._mesh.SetTriangles(tris, 0);
            g._mr.sharedMaterial = mat;
            g._color = ShotTrails.Lin(color); // 网格顶点色要先转成线性，不然发白
            g._life = g._max = life;
            g._hold = hold;
            g.gameObject.SetActive(true);
            g.Paint();
            return g;
        }

        /// <summary>提前散掉。</summary>
        public void Dismiss() => _life = Mathf.Min(_life, 0.12f);

        private void Paint()
        {
            Color c = _color;
            c.a *= _hold ? Mathf.Clamp01(_life * 4f) * (0.82f + 0.18f * Mathf.Sin(_life * 11f)) : _life / _max;
            _cols.Clear();
            for (int i = 0; i < _mesh.vertexCount; i++) _cols.Add(c);
            _mesh.SetColors(_cols);
        }

        private void Update()
        {
            _life -= Time.deltaTime;
            if (_life > 0f) { Paint(); return; }
            gameObject.SetActive(false);
            Pool.Push(this);
        }
    }
}
