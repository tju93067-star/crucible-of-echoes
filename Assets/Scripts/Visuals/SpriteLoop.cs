using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>让场景里的小物件循环播放几帧：炉火、水流、灯焰、钟摆。</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteLoop : MonoBehaviour
    {
        private Sprite[] _frames;
        private SpriteRenderer _sr;
        private float _step, _t;
        private int _at = -1;

        public static SpriteRenderer Put(Transform parent, string key, Vector3 pos, int order, float fps = 7f)
        {
            var go = new GameObject(key);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            Play(sr, key, fps);
            return sr;
        }

        public static void Play(SpriteRenderer sr, string key, float fps = 7f)
        {
            Sprite[] f = ShotArt.Get(key);
            sr.sprite = f[0];
            if (f.Length < 2) return;
            var l = sr.gameObject.AddComponent<SpriteLoop>();
            l._frames = f;
            l._sr = sr;
            l._step = 1f / fps;
            l._t = Random.value * f.Length * l._step;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            int i = (int)(_t / _step) % _frames.Length;
            if (i != _at) _sr.sprite = _frames[_at = i];
        }
    }

    /// <summary>铁闸：封门时从上面砸下来弹一下，清场后升回去。</summary>
    public class GateDrop : MonoBehaviour
    {
        private Vector3 _home;
        private SpriteRenderer _sr;
        private float _t;
        private bool _up;

        public static GateDrop Create(Transform parent, Vector3 at, int order, float delay)
        {
            var sr = SpriteLoop.Put(parent, "gate", at, order);
            var g = sr.gameObject.AddComponent<GateDrop>();
            g._home = at;
            g._sr = sr;
            g._t = -delay;
            g.Pose(1.5f, 0f);
            return g;
        }

        public void Raise() { _up = true; _t = 0f; }
        /// <summary>挪到大家伙身后去画，别挡着它的脸。</summary>
        public void Behind(int order) => _sr.sortingOrder = order;

        private void Pose(float lift, float alpha)
        {
            transform.position = _home + new Vector3(0f, lift, 0f);
            _sr.color = new Color(0.78f, 0.76f, 0.82f, alpha);
        }

        private void Update()
        {
            _t += Time.deltaTime;
            if (_up)
            {
                float u = _t / 0.32f;
                if (u >= 1f) { Destroy(gameObject); return; }
                Pose(u * u * 1.5f, 1f - u * u);
                return;
            }
            if (_t < 0f) return;
            const float fall = 0.16f;
            if (_t < fall) { float u = _t / fall; Pose(1.5f * (1f - u * u), Mathf.Min(1f, u * 3f)); return; }
            float b = _t - fall;
            if (b - Time.deltaTime < 0f) ParticleField.Dust(_home + new Vector3(0f, -0.6f, 0f), Vector2.up, 3, 160f, 1.6f, new Color(0.6f, 0.54f, 0.5f, 0.7f), 0.13f);
            Pose(b < 0.2f ? Mathf.Sin(b / 0.2f * Mathf.PI) * 0.12f : 0f, 1f);
        }
    }
}
