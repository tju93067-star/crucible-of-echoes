using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>拿到新东西：举过头顶亮一下，再收进身上。画在敌弹下面，不拦操作。</summary>
    public class PickupShow : MonoBehaviour
    {
        private static PickupShow _now;
        private Transform _who;
        private SpriteRenderer _item, _star;
        private Color _tone;
        private float _t, _fit;

        public static bool On => _now != null;

        public static void Play(PlayerController p, Sprite art, RarityTier tier)
        {
            if (p == null || art == null) return;
            if (_now != null) Destroy(_now.gameObject);
            var s = _now = new GameObject("PickupShow").AddComponent<PickupShow>();
            s._who = p.transform;
            s._tone = PixelArtFactory.GetRarityColor(tier);
            s._star = s.Layer("Star", Resources.Load<Sprite>("UI/clash_star"), SortingOrders.BeamAndVfx + 2);
            s._item = s.Layer("Item", art, SortingOrders.BeamAndVfx + 3);
            s._fit = 1.15f / Mathf.Max(0.1f, Mathf.Max(art.bounds.size.x, art.bounds.size.y * 1.25f));
            ParticleField.Sparks(p.transform.position + Vector3.up * 1.3f, Vector2.up, 10 + (int)tier * 4, 180f, 6f, s._tone, 0.07f, 0.4f);
            s.LateUpdate();
        }

        private SpriteRenderer Layer(string name, Sprite art, int order)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sprite = art;
            sr.sortingOrder = order;
            if (AtmosphereController.Instance != null) sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
            return sr;
        }

        private void LateUpdate()
        {
            if (_who == null) { Destroy(gameObject); return; }
            _t += Time.deltaTime;
            const float inT = 0.2f, hold = 0.72f, outT = 0.18f;
            if (_t >= inT + hold + outT)
            {
                ParticleField.Sparks(_who.position, Vector2.up, 8, 180f, 4f, _tone, 0.06f, 0.25f);
                Destroy(gameObject);
                return;
            }
            float up = Mathf.Clamp01(_t / inT), b = up - 1f, k = 1f + 2.7f * b * b * b + 1.7f * b * b, gone = Mathf.Clamp01((_t - inT - hold) / outT);
            k *= 1f - gone * gone;
            transform.position = _who.position + Vector3.up * (Mathf.Lerp(0.5f, 1.42f, up) * (1f - gone) + 0.05f * Mathf.Sin(_t * 6f));
            _item.transform.localScale = Vector3.one * (_fit * k);
            _item.transform.localRotation = Quaternion.Euler(0f, 0f, 9f * (1f - up) + 3f * Mathf.Sin(_t * 5f));
            float size = _star.sprite != null ? 1.75f / Mathf.Max(0.1f, _star.sprite.bounds.size.x) : 1f;
            _star.transform.localScale = Vector3.one * (size * k * (1f + 0.06f * Mathf.Sin(_t * 11f)));
            _star.transform.localRotation = Quaternion.Euler(0f, 0f, -_t * 40f);
            Color glow = Color.Lerp(_tone, Color.white, 0.45f);
            _star.color = new Color(glow.r, glow.g, glow.b, 0.9f * (1f - gone));
        }

        private void OnDestroy() { if (_now == this) _now = null; }
    }
}
