using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 圣所记得你最近一次在炉门前选了什么。
    /// 重燃：篝火更高更亮，火星不断。开门：篝火只剩一小簇蓝火，孔明灯从院子里一盏一盏升上去。
    /// </summary>
    public class HubMood : MonoBehaviour
    {
        private class Lamp { public SpriteRenderer Sr; public Light2D Light; public Vector2 At; public float Rise, Seed, Size, Age, Fade; }

        private const float Left = -15f, Right = 15f, Low = -11f, High = 13.5f;
        private const int Lamps = 18, Lit = 7;

        private readonly List<Lamp> _lamps = new List<Lamp>();
        private Sprite[] _art;
        private Ending.Way _way;
        private Vector2 _fire;
        private float _spark;

        public static Ending.Way Now => GameManager.Instance != null ? (Ending.Way)GameManager.Instance.SaveData.World : Ending.Way.None;

        public static void Kindle(SpriteRenderer fire, Transform root)
        {
            Ending.Way way = Now;
            Vector3 at = fire.transform.position;
            Color glow = way == Ending.Way.Door ? new Color(0.46f, 0.74f, 1f) : new Color(1f, 0.62f, 0.28f);
            float size = way == Ending.Way.Door ? 0.72f : way == Ending.Way.Fire ? 1.3f : 1f;
            fire.transform.localScale = Vector3.one * size;
            // 放大缩小以后，火盆底边还在原来的地方
            fire.transform.position = at + Vector3.up * (fire.sprite != null ? fire.sprite.bounds.extents.y * (size - 1f) * 0.8f : 0f);
            AtmosphereController.AddFire(fire.transform, new Vector3(0f, 1.0f, 0f), glow, way == Ending.Way.Fire ? 11.5f : way == Ending.Way.Door ? 6.5f : 9f, way == Ending.Way.Fire ? 1.05f : 0.8f);
            if (way == Ending.Way.None) return;
            var m = new GameObject("HubMood").AddComponent<HubMood>();
            m.transform.SetParent(root);
            m._way = way;
            m._fire = at;
        }

        private void Start()
        {
            if (_way != Ending.Way.Door) return;
            _art = ShotArt.Get("sky_lamp");
            for (int i = 0; i < Lamps; i++)
            {
                var l = new Lamp { Sr = new GameObject("SkyLamp").AddComponent<SpriteRenderer>(), Seed = Random.value * 50f, Size = Random.Range(0.72f, 1.12f), Rise = Random.Range(0.32f, 0.62f), Age = 9f };
                l.Sr.transform.SetParent(transform);
                l.Sr.sprite = _art[0];
                l.Sr.sortingOrder = SortingOrders.Projectile;
                if (AtmosphereController.Instance != null) l.Sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
                l.At = new Vector2(Mathf.Lerp(Left, Right, (i + Random.value * 0.8f) / Lamps), Random.Range(Low, High));
                if (i < Lit) l.Light = AtmosphereController.CreateCarried(l.Sr.transform, 3.6f);
                if (l.Light != null) l.Light.color = new Color(1f, 0.74f, 0.40f);
                _lamps.Add(l);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime, t = Time.time;
            if (_way == Ending.Way.Fire)
            {
                if ((_spark -= dt) > 0f) return;
                _spark = 0.11f;
                ParticleField.Sparks(_fire + new Vector2(Random.Range(-0.5f, 0.5f), 0.5f), Vector2.up, 1, 22f, 3.4f, new Color(1f, 0.62f, 0.24f), 0.07f, 1.1f);
                return;
            }
            foreach (Lamp l in _lamps)
            {
                l.Age += dt;
                l.At.y += l.Rise * dt;
                if (l.At.y > High) { l.At = new Vector2(Random.Range(Left, Right), Low + Random.value * 2f); l.Age = 0f; }
                float seen = Mathf.Min(Mathf.Clamp01(l.Age / 1.6f), Mathf.Clamp01((High - l.At.y) / 3f)), sway = Mathf.Sin(t * 0.55f + l.Seed);
                l.Sr.transform.position = new Vector3(l.At.x + sway * 0.55f, l.At.y, 0f);
                l.Sr.transform.rotation = Quaternion.Euler(0f, 0f, -Mathf.Cos(t * 0.55f + l.Seed) * 5f);
                l.Sr.transform.localScale = Vector3.one * (l.Size / Mathf.Max(0.01f, _art[0].bounds.size.y) * 1.18f);
                l.Sr.sprite = _art[Mathf.Repeat(t * 5f + l.Seed, 1f) < 0.5f ? 0 : 1];
                // 飘到主角面前时让开，变得半透明
                PlayerController p = PlayerController.Instance;
                float near = p != null ? Mathf.Clamp01(1.9f - ((Vector2)p.transform.position - (Vector2)l.Sr.transform.position).magnitude) : 0f;
                l.Fade = Mathf.MoveTowards(l.Fade, near, dt * 3f);
                l.Sr.color = new Color(1f, 1f, 1f, seen * (1f - 0.72f * l.Fade));
                if (l.Light != null) l.Light.intensity = seen * (0.55f + 0.08f * Mathf.Sin(t * 9f + l.Seed));
            }
        }
    }
}
