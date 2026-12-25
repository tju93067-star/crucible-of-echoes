using System.Collections;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 小怪出手前的预兆，让每一发都躲得开：枪口闪星、迫击炮的落点圈和抛物线炮弹、刺客闪现的落点。
    /// 首领的预兆在 BossUltimate 里，这里只管小怪。
    /// </summary>
    public class MobCue : MonoBehaviour
    {
        public const float GlintLead = 0.40f, LobTime = 0.85f, BlinkTime = 0.42f;

        private static readonly System.Collections.Generic.List<MobCue> InFlight = new System.Collections.Generic.List<MobCue>();
        private SpriteRenderer _star, _arc;
        private float _seen;

        private static SpriteRenderer Make(Transform parent, string key, int order)
        {
            var go = new GameObject(key);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ShotArt.Get(key)[0];
            sr.sortingOrder = order;
            if (AtmosphereController.Instance != null) sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
            return sr;
        }

        // ---------------------------------------------------------------- 枪口闪星
        public static MobCue Create(Transform owner)
        {
            var go = new GameObject("Cue");
            go.transform.SetParent(owner, false);
            MobCue c = go.AddComponent<MobCue>();
            c._star = Make(go.transform, "q_glint", SortingOrders.Projectile - 2);
            c._arc = Make(go.transform, "q_arc", SortingOrders.Projectile - 3);
            c.Hide();
            return c;
        }

        public void Hide()
        {
            if (_star != null) _star.enabled = _arc.enabled = false;
            _seen = 0f;
        }

        /// <summary>left 是离出手还剩几秒：外弧收拢，星芒越转越大，收到底就开火。</summary>
        public void Charge(Vector2 at, float left, bool elite)
        {
            if (left > GlintLead || left <= 0f) { if (_star.enabled) Hide(); return; }
            float k = 1f - left / GlintLead, size = (elite ? 1.15f : 1f) / Mathf.Max(0.4f, transform.parent.lossyScale.x);
            _seen += Time.deltaTime;
            _star.enabled = _arc.enabled = true;
            transform.position = at;
            float pulse = k < 0.8f ? k / 0.8f : 1f + (k - 0.8f) * 1.6f; // 最后一下猛地一胀
            _star.transform.localScale = Vector3.one * (0.34f * size * pulse);
            _star.transform.localRotation = Quaternion.Euler(0f, 0f, _seen * 260f);
            _arc.transform.localScale = Vector3.one * (size * Mathf.Lerp(0.72f, 0.16f, k * k));
            _arc.transform.localRotation = Quaternion.Euler(0f, 0f, -_seen * 340f);
            _arc.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k * 4f));
        }

        // ---------------------------------------------------------------- 迫击炮：落点先亮，炮弹飞过来，砸下才着火
        public static void Lob(Vector2 from, Vector2 to, float radius, float burn, Color glow)
        {
            var go = new GameObject("MobLob");
            if (ProjectileManager.Instance != null) go.transform.SetParent(ProjectileManager.Instance.transform, false);
            MobCue c = go.AddComponent<MobCue>();
            InFlight.Add(c);
            c.StartCoroutine(c.Fly(from, to, radius, burn, glow));
        }

        /// <summary>清场时把还在天上的炮弹一起收走。</summary>
        public static void ClearAll()
        {
            foreach (MobCue c in InFlight) if (c != null) Destroy(c.gameObject);
            InFlight.Clear();
        }

        private void OnDestroy() => InFlight.Remove(this);

        private static float Dt => Time.deltaTime * (ProjectileManager.Instance != null ? ProjectileManager.Instance.EnemyBulletTimeScale : 1f);

        private IEnumerator Fly(Vector2 from, Vector2 to, float radius, float burn, Color glow)
        {
            SpriteRenderer ring = Make(transform, "t_ring", SortingOrders.Puddle + 3), fill = Make(transform, "t_fill", SortingOrders.Puddle + 2);
            SpriteRenderer shell = Make(transform, "q_shell", SortingOrders.Projectile + 2);
            Sprite[] frames = ShotArt.Get("q_shell");
            ring.transform.position = fill.transform.position = to;
            float high = 2.2f + Vector2.Distance(from, to) * 0.18f;
            Vector2 last = from;
            for (float t = 0f; t < 1f; t += Dt / LobTime)
            {
                float pop = 1f + 0.35f * Mathf.Pow(1f - Mathf.Clamp01(t * 5f), 2f);
                ring.transform.localScale = Vector3.one * (radius * 0.5f * pop);
                ring.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 8f));
                fill.transform.localScale = Vector3.one * (radius * 0.5f * t);
                Vector2 p = Vector2.Lerp(from, to, t) + Vector2.up * (high * 4f * t * (1f - t));
                shell.transform.position = p;
                Vector2 v = p - last;
                if (v.sqrMagnitude > 0.00001f) shell.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg + 90f); // 火尾拖在后面
                shell.sprite = frames[(int)(t * 24f) % frames.Length];
                last = p;
                yield return null;
            }
            ProjectileManager.Instance?.SpawnHazardZone(to, radius, burn, 1f, PayloadEffect.IgniteBurn, glow, false);
            VfxManager.Instance?.SpawnShockwave(to, radius * 0.4f, radius * 1.15f, new Color(1f, 0.23f, 0.36f), 0.26f);
            ParticleField.Sparks(to, Vector2.up, 12, 180f, 6.5f, new Color(1f, 0.62f, 0.3f), 0.07f, 0.35f);
            ParticleField.Dust(to, Vector2.up, 7, 180f, 2.6f, new Color(0.5f, 0.44f, 0.44f, 0.8f), 0.16f);
            CameraRig2D.Instance?.AddShake(0.07f);
            ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.22f, 1.35f);
            Destroy(gameObject);
        }

        // ---------------------------------------------------------------- 刺客：落点先亮，再现身
        public static void Blink(Vector2 at)
        {
            var go = new GameObject("MobBlink");
            if (ProjectileManager.Instance != null) go.transform.SetParent(ProjectileManager.Instance.transform, false);
            go.transform.position = at;
            MobCue c = go.AddComponent<MobCue>();
            InFlight.Add(c);
            c.StartCoroutine(c.Mark());
        }

        private IEnumerator Mark()
        {
            SpriteRenderer x = Make(transform, "q_blink", SortingOrders.Shadow + 3);
            for (float t = 0f; t < 1f; t += Dt / BlinkTime)
            {
                float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t * 2.4f), 3f);
                x.transform.localScale = Vector3.one * Mathf.Lerp(1.0f, 0.46f, e);
                x.transform.localRotation = Quaternion.Euler(0f, 0f, (1f - e) * 90f);
                x.color = new Color(1f, 1f, 1f, t > 0.75f ? (Mathf.Repeat(t * 24f, 1f) < 0.5f ? 1f : 0.45f) : Mathf.Clamp01(t * 6f));
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
