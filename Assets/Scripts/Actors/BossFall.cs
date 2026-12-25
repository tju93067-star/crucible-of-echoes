using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>最后一位首领倒下：四声连爆，一声比一声大，收在一圈推到墙边的光里，地上留下焦痕。</summary>
    public class BossFall : MonoBehaviour
    {
        private static readonly float[] At = { 0.10f, 0.24f, 0.36f, 0.56f };
        public const float Length = 1.5f;

        /// <summary>正在演：这段时间主角不会受伤，赢了就是赢了。</summary>
        public static bool On { get; private set; }

        private Color _a, _b;
        private float _t;
        private int _next;

        public static void Play(Vector2 pos, Color a, Color b)
        {
            On = true;
            var f = new GameObject("BossFall").AddComponent<BossFall>();
            f.transform.position = pos;
            f._a = a;
            f._b = b;
            ProceduralAudioManager.Instance?.PlaySfx("boss_fall", 1f);
            FloorScars.Stain("soot", pos + Vector2.down * 0.4f, 6.2f, new Color(0.10f, 0.06f, 0.12f, 0.62f));
            FloorScars.Stain("crack", pos + Vector2.down * 0.4f, 5.4f, new Color(0.08f, 0.05f, 0.10f, 0.60f));
        }

        private void OnDestroy() => On = false;

        private void Update()
        {
            _t += GameFeel.RealDt;
            if (_next >= At.Length) { if (_t > Length + 0.15f) Destroy(gameObject); return; }
            if (_t < At[_next]) return;
            bool last = _next == At.Length - 1;
            Vector2 p = (Vector2)transform.position + (last ? Vector2.zero : Random.insideUnitCircle.normalized * Random.Range(0.7f, 1.3f));
            float k = 1f + _next * 0.35f;
            ParticleField.Sparks(p, Vector2.up, last ? 46 : 16, 180f, last ? 17f : 9f * k, last ? new Color(1f, 0.92f, 0.7f) : _b, last ? 0.12f : 0.08f, last ? 0.6f : 0.35f);
            ParticleField.Chunks(p, Vector2.up, last ? 14 : 7, 180f, 5f * k, _a, Color.Lerp(_a, Color.black, 0.6f), 0.16f, 0.5f, 1.7f, 5f);
            VfxManager.Instance?.SpawnShockwave(p, 0.2f, last ? 8.5f : 1.5f * k, last ? new Color(1f, 0.9f, 0.66f) : _b, last ? 0.55f : 0.24f, last ? 0.16f : 0.09f);
            AtmosphereController.Flash(p, Color.Lerp(_b, Color.white, 0.5f), last ? 13f : 5f, last ? 2.2f : 1.2f, last ? 0.5f : 0.2f);
            CameraRig2D.Instance?.AddShake(last ? 0.42f : 0.16f);
            if (!last) ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.42f, 1.25f - _next * 0.12f);
            _next++;
        }
    }
}
