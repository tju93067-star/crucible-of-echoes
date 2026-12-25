using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 怪物与首领的身体动态：走路一颠一颠，出招前压低蓄力，受击闪白、被打歪、弹回来，出场弹入。
    /// 贴图挂在子物体上，缩放和晃动不影响碰撞半径。
    /// </summary>
    public class CreatureMotion
    {
        public readonly SpriteRenderer Sr;
        public Transform Vis => _vis;
        public bool IsWhite => _isWhite;
        private readonly Transform _root, _vis;
        private readonly Material _mat;
        private readonly float _seed, _weight, _hop;

        private Spring _squash, _shoveX, _shoveY, _tilt;
        private Vector2 _prev, _vel;
        private float _walk, _white, _spawn, _time;
        private bool _isWhite;

        /// <summary>0~1，越接近出招越大。</summary>
        public float Windup;
        public bool Stunned;
        public Color Tint = Color.white;

        public CreatureMotion(Transform root, int order, float weight, bool floats)
        {
            _root = root;
            _weight = weight;
            _hop = floats ? 0f : 0.10f / Mathf.Max(1f, weight);
            _vis = new GameObject("Body").transform;
            _vis.SetParent(root, false);
            Sr = _vis.gameObject.AddComponent<SpriteRenderer>();
            Sr.sortingOrder = order;
            _mat = Sr.sharedMaterial;
            _seed = Random.value * 20f;
            _prev = root.position;
        }

        public void Hit(Vector2 dir, float strength)
        {
            if (_white < -0.10f) _white = 0.055f; // 隔一会儿才闪一次，连射时也看得清造型
            strength = Mathf.Min(strength, 2.2f) / _weight;
            _squash.V = Mathf.Clamp(_squash.V - 5.5f * strength, -11f, 11f);
            _shoveX.V += dir.x * 5.5f * strength;
            _shoveY.V += dir.y * 5.5f * strength;
            _tilt.V += -dir.x * 420f * strength;
        }

        /// <summary>出招瞬间：身体向前一弹。</summary>
        public void Release(Vector2 dir)
        {
            _squash.V += 4.6f / _weight;
            _shoveX.V -= dir.x * 2.6f / _weight;
            _shoveY.V -= dir.y * 2.6f / _weight;
        }

        public void Tick(float dt)
        {
            _white -= GameFeel.RealDt;
            bool white = _white > 0f;
            if (white != _isWhite) { _isWhite = white; Sr.sharedMaterial = white ? GameFeel.Solid : _mat; }
            Sr.color = white ? Color.white : Tint;
            if (dt <= 0f) return;

            _time += dt;
            Vector2 pos = _root.position, v = (pos - _prev) / dt;
            _prev = pos;
            if (v.sqrMagnitude > 400f) v = Vector2.zero; // 瞬移不算速度
            _vel = Spring.Damp(_vel, v, 14f, dt);
            float move = Mathf.Clamp01(_vel.magnitude / 1.6f);
            _walk += dt * (4.5f + _vel.magnitude * 2.6f) * move;

            float idle = Mathf.Sin((_time + _seed) * 2.6f);
            float bounce = Mathf.Abs(Mathf.Sin(_walk));
            float q = _squash.Step(-0.17f * Windup * Windup, 380f, 17f, dt) + (bounce - 0.5f) * 0.075f * move + idle * 0.022f;
            q = Mathf.Clamp(q, -0.36f, 0.34f);
            float y = _hop > 0f ? bounce * _hop * move : Mathf.Sin((_time + _seed) * 2.1f) * 0.07f;
            float jitter = Stunned ? Mathf.Sin(_time * 70f) * 0.030f : (Windup > 0.55f ? Mathf.Sin(_time * 55f) * 0.012f * Windup : 0f);

            _spawn = Mathf.Min(1f, _spawn + dt * 3.6f);
            float g = _spawn - 1f, grow = _spawn < 1f ? 1f + 2.7f * g * g * g + 1.7f * g * g : 1f;
            _vis.localPosition = new Vector3(_shoveX.Step(0f, 340f, 21f, dt) + jitter, _shoveY.Step(0f, 340f, 21f, dt) + y + q * 0.42f, 0f);
            _vis.localRotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(_tilt.Step(-_vel.x * 2.1f + Mathf.Sin(_walk) * 4f * move, 300f, 17f, dt), -32f, 32f));
            _vis.localScale = new Vector3((1f - q * 0.8f) * grow, (1f + q) * grow, 1f);
        }
    }
}
