using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 首领出招用的工具：计时、预警、光束、摆图、伤害判定。绝招、小招、最终首领都从这里来。
    /// 规矩统一：红色斜纹是预警，涨满或亮白的那一下才伤人。
    /// </summary>
    public abstract class BossAct : MonoBehaviour
    {
        protected const int FloorOrder = SortingOrders.Puddle - 6, OmenOrder = SortingOrders.Puddle + 2;
        protected static readonly Color Crimson = new Color(1f, 0.23f, 0.36f), Ink = new Color(0.086f, 0.067f, 0.122f), Hot = new Color(1f, 0.93f, 0.86f);

        protected BossController _b;
        protected Transform _box;
        protected Rect _in;
        protected int _live;
        protected bool _rage;

        /// <summary>所有摆在场上的图都挂在这个盒子下面，收招时一起清掉。</summary>
        protected void Open(BossController boss)
        {
            _b = boss;
            _rage = boss.IsEnragedFusion;
            _box = new GameObject("BossUltimate").transform;
            Vector2 o = boss.ArenaRoom.OriginBottomLeft;
            _in = new Rect(o.x + 1f, o.y + 1f, boss.ArenaRoom.WidthTiles - 2f, boss.ArenaRoom.HeightTiles - 2f);
        }

        // ---------------------------------------------------------------- 时间、位置、伤害
        protected static float Dt
        {
            get
            {
                if (GameManager.Instance != null && GameManager.Instance.IsPaused) return 0f;
                return Time.deltaTime * (ProjectileManager.Instance != null ? ProjectileManager.Instance.EnemyBulletTimeScale : 1f);
            }
        }

        protected static IEnumerator Wait(float s) { for (float t = 0f; t < s; t += Dt) yield return null; }

        /// <summary>并行的一段；全部结束后绝招才算放完。</summary>
        protected void Piece(IEnumerator e) { _live++; StartCoroutine(Track(e)); }
        protected IEnumerator Track(IEnumerator e) { yield return e; _live--; }
        protected IEnumerator AllDone() { while (_live > 0) yield return null; }

        protected static Vector2 Hero => PlayerController.Instance != null ? (Vector2)PlayerController.Instance.transform.position : Vector2.zero;
        protected Vector2 Mid => _in.center;
        protected Vector2 Inside(Vector2 p, float pad) => new Vector2(Mathf.Clamp(p.x, _in.xMin + pad, _in.xMax - pad), Mathf.Clamp(p.y, _in.yMin + pad, _in.yMax - pad));
        protected static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        protected static void Strike(bool hit)
        {
            if (!hit || PlayerController.Instance == null) return;
            foreach (BossController b in BossController.ActiveBosses) if (b != null && !b.IsDead) { RunMemory.Acting(b); break; }
            RunMemory.Hurt();
            PlayerController.Instance.TakeDamage(1);
        }

        protected static bool InCircle(Vector2 c, float r) => (Hero - c).sqrMagnitude < (r + 0.12f) * (r + 0.12f);
        protected static bool OnLine(Vector2 a, Vector2 b, float half) => BossController.DistancePointToSegment(Hero, a, b) < half + 0.14f;

        protected static void Sfx(string key, float vol, float pitch = 1f) => ProceduralAudioManager.Instance?.PlaySfx(key, vol, pitch);

        protected void Shoot(Vector2 at, Vector2 dir, float speed, float scale = 1f, float life = 5.5f, bool homing = false) =>
            ProjectileManager.Instance?.SpawnEnemyProjectile(at, dir, speed, _b.Definition.SecondaryColor, scale, life, homing, (int)_b.Definition.AffinityFamily);

        /// <summary>一圈弹，朝主角附近留一个口子。</summary>
        protected void Ring(Vector2 at, int n, float speed, float gapDeg, float scale = 1.05f)
        {
            float aim = Mathf.Atan2(Hero.y - at.y, Hero.x - at.x) * Mathf.Rad2Deg + Random.Range(-38f, 38f);
            for (int i = 0; i < n; i++)
            {
                float a = 360f / n * i;
                if (Mathf.Abs(Mathf.DeltaAngle(a, aim)) < gapDeg * 0.5f) continue;
                Shoot(at, Dir(a), speed, scale);
            }
        }

        /// <summary>过 p 点、方向 dir 的直线，截到四面墙为止。</summary>
        protected (Vector2 a, Vector2 b) Across(Vector2 p, Vector2 dir)
        {
            float lo = -99f, hi = 99f;
            for (int k = 0; k < 2; k++)
            {
                float d = dir[k];
                if (Mathf.Abs(d) < 0.0001f) continue;
                float t0 = (_in.min[k] - p[k]) / d, t1 = (_in.max[k] - p[k]) / d;
                lo = Mathf.Max(lo, Mathf.Min(t0, t1));
                hi = Mathf.Min(hi, Mathf.Max(t0, t1));
            }
            return (p + dir * lo, p + dir * hi);
        }

        protected IEnumerator Glide(Vector2 to, float time)
        {
            Vector2 from = transform.position;
            for (float t = 0f; t < 1f; t += Dt / time)
            {
                transform.position = Vector2.Lerp(from, to, t * t * (3f - 2f * t));
                yield return null;
            }
        }

        // ---------------------------------------------------------------- 画
        private static Sprite _ink;
        protected static Sprite InkStroke
        {
            get
            {
                if (_ink != null) return _ink;
                var tex = Resources.Load<Texture2D>("Rigs/u_ink");
                return _ink = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
            }
        }

        protected SpriteRenderer Put(Sprite s, Vector2 at, int order, float scale = 1f, float rot = 0f)
        {
            var go = new GameObject(s.name);
            go.transform.SetParent(_box, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(0f, 0f, rot);
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            if (AtmosphereController.Instance != null) sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
            return sr;
        }

        protected SpriteRenderer Put(string key, Vector2 at, int order, float scale = 1f, float rot = 0f) => Put(ShotArt.Get(key)[0], at, order, scale, rot);

        protected SpriteRenderer Tiled(string key, Vector2 at, Vector2 size, float rot, int order)
        {
            SpriteRenderer sr = Put(key, at, order, 1f, rot);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = size;
            return sr;
        }

        protected static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);
        protected static void Kill(Component c) { if (c != null) Destroy(c.gameObject); }

        protected IEnumerator Fade(SpriteRenderer sr, float time)
        {
            Color c = sr.color;
            for (float t = 0f; t < 1f; t += Dt / time) { sr.color = A(c, c.a * (1f - t)); yield return null; }
            Kill(sr);
        }

        /// <summary>圆形预警：外圈先弹出来，里面涨满就落招。</summary>
        protected IEnumerator Omen(Vector2 at, float r, float time)
        {
            SpriteRenderer ring = Put("t_ring", at, OmenOrder), fill = Put("t_fill", at, OmenOrder - 1);
            for (float t = 0f; t < 1f; t += Dt / time)
            {
                float pop = 1f + 0.35f * Mathf.Pow(1f - Mathf.Clamp01(t * 5f), 2f);
                ring.transform.localScale = Vector3.one * (r * 0.5f * pop);
                ring.color = A(Color.white, Mathf.Clamp01(t * 8f));
                fill.transform.localScale = Vector3.one * (r * 0.5f * t);
                yield return null;
            }
            Kill(ring);
            Kill(fill);
        }

        /// <summary>条形预警：细线先亮，宽度涨满就落招。</summary>
        protected IEnumerator OmenLine(Vector2 a, Vector2 b, float width, float time)
        {
            Vector2 d = b - a;
            float rot = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            SpriteRenderer wide = Tiled("t_strip", (a + b) * 0.5f, new Vector2(d.magnitude, width), rot, OmenOrder - 1);
            SpriteRenderer core = Tiled("t_strip", (a + b) * 0.5f, new Vector2(d.magnitude, 0.02f), rot, OmenOrder);
            for (float t = 0f; t < 1f; t += Dt / time)
            {
                wide.color = A(Color.white, Mathf.Clamp01(t * 6f) * 0.75f);
                core.size = new Vector2(d.magnitude, Mathf.Max(0.02f, width * t));
                yield return null;
            }
            Kill(wide);
            Kill(core);
        }

        /// <summary>墨边、红身、白芯三层的光束。</summary>
        protected class Ray
        {
            private readonly LineRenderer[] _l = new LineRenderer[3];
            public Ray(Transform box)
            {
                for (int i = 0; i < 3; i++)
                {
                    var go = new GameObject("Ray");
                    go.transform.SetParent(box, false);
                    LineRenderer lr = go.AddComponent<LineRenderer>();
                    lr.useWorldSpace = true;
                    lr.positionCount = 2;
                    lr.numCapVertices = 4;
                    if (VfxManager.Instance != null) lr.sharedMaterial = VfxManager.Instance.GetLineMaterial();
                    lr.sortingOrder = SortingOrders.Projectile - 4 + i;
                    lr.startColor = lr.endColor = i == 0 ? Ink : i == 1 ? Crimson : Hot;
                    _l[i] = lr;
                }
            }
            public void Set(Vector2 a, Vector2 b, float w)
            {
                for (int i = 0; i < 3; i++)
                {
                    _l[i].enabled = w > 0.005f;
                    _l[i].SetPosition(0, a);
                    _l[i].SetPosition(1, b);
                    _l[i].startWidth = _l[i].endWidth = w * (i == 0 ? 1.5f : i == 1 ? 1f : 0.42f);
                }
            }
            public void Kill() { foreach (LineRenderer l in _l) if (l != null) UnityEngine.Object.Destroy(l.gameObject); }
        }

        protected void Boom(Vector2 at, float r, float shake, string sound, float pitch)
        {
            Strike(InCircle(at, r));
            CameraRig2D.Instance?.AddShake(shake);
            Sfx(sound, 0.6f, pitch);
            VfxManager.Instance?.SpawnShockwave(at, r * 0.4f, r * 1.25f, Crimson, 0.3f, 0.2f);
            ParticleField.Dust(at, Vector2.up, 12, 180f, 4.5f, new Color(0.62f, 0.56f, 0.56f, 0.8f), 0.22f);
            AtmosphereController.Flash(at, _b.Definition.SecondaryColor, r * 2.2f, 1.6f, 0.25f);
        }
    }
}
