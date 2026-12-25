using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 首领的招牌绝招，十二位各一套。规矩统一：红色斜纹是预警，涨满或亮白的那一下才伤人；
    /// 出招时首领站定，是玩家输出的机会；同一时间只有一位在放。
    /// </summary>
    public class BossUltimate : MonoBehaviour
    {
        public static BossUltimate Current { get; private set; }
        public static bool Running => Current != null;

        private const int FloorOrder = SortingOrders.Puddle - 6, OmenOrder = SortingOrders.Puddle + 2;
        private static readonly Color Crimson = new Color(1f, 0.23f, 0.36f), Ink = new Color(0.086f, 0.067f, 0.122f), Hot = new Color(1f, 0.93f, 0.86f);

        private BossController _b;
        private Transform _box;
        private Rect _in;
        private int _live;
        private bool _rage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;

        public static bool Begin(BossController boss)
        {
            if (Running || boss == null || boss.IsDead || boss.ArenaRoom == null) return false;
            var u = boss.gameObject.AddComponent<BossUltimate>();
            Current = u;
            u._b = boss;
            u._rage = boss.IsEnragedFusion;
            u._box = new GameObject("BossUltimate").transform;
            Vector2 o = boss.ArenaRoom.OriginBottomLeft;
            u._in = new Rect(o.x + 1f, o.y + 1f, boss.ArenaRoom.WidthTiles - 2f, boss.ArenaRoom.HeightTiles - 2f);
            u.StartCoroutine(u.Perform());
            return true;
        }

        private void OnDestroy()
        {
            if (_box != null) Destroy(_box.gameObject);
            if (Current == this) Current = null;
        }

        private IEnumerator Perform()
        {
            BossDefinition d = _b.Definition;
            UltCutIn.Show(d);
            ProceduralAudioManager.Instance?.PlaySfx("boss_roar", 0.75f, 0.8f + 0.08f * (d.Id % 5));
            VfxManager.Instance?.SpawnShockwave(transform.position, 3.2f, 0.4f, d.SecondaryColor, 0.45f, 0.12f);
            yield return Wait(0.5f);
            switch (d.Id)
            {
                case 0: yield return Hammer(_rage ? 6 : 5); break;
                case 1: yield return Strings(_rage ? 4 : 3); break;
                case 2: yield return Calligraphy(_rage ? 5 : 3); break;
                case 3: yield return Beats(_rage ? 5 : 4); break;
                case 4: yield return Rotor(); break;
                case 5: yield return Singularity(_rage ? 4.4f : 3.4f); break;
                case 6: yield return Mushrooms(_rage ? 15 : 12); break;
                case 7: yield return Hotpot(_rage ? 4 : 3); break;
                case 8: yield return CoinStorm(_rage ? 22 : 16); break;
                case 9: yield return Tribunal(3); break;
                case 10: yield return StoppedClock(_rage ? 12 : 9); break;
                default: yield return Mimicry(); break;
            }
            while (_live > 0) yield return null;
            Destroy(this);
        }

        // ---------------------------------------------------------------- 时间、位置、伤害
        private static float Dt
        {
            get
            {
                if (GameManager.Instance != null && GameManager.Instance.IsPaused) return 0f;
                return Time.deltaTime * (ProjectileManager.Instance != null ? ProjectileManager.Instance.EnemyBulletTimeScale : 1f);
            }
        }

        private static IEnumerator Wait(float s) { for (float t = 0f; t < s; t += Dt) yield return null; }

        /// <summary>并行的一段；全部结束后绝招才算放完。</summary>
        private void Piece(IEnumerator e) { _live++; StartCoroutine(Track(e)); }
        private IEnumerator Track(IEnumerator e) { yield return e; _live--; }
        private IEnumerator AllDone() { while (_live > 0) yield return null; }

        private static Vector2 Hero => PlayerController.Instance != null ? (Vector2)PlayerController.Instance.transform.position : Vector2.zero;
        private Vector2 Mid => _in.center;
        private Vector2 Inside(Vector2 p, float pad) => new Vector2(Mathf.Clamp(p.x, _in.xMin + pad, _in.xMax - pad), Mathf.Clamp(p.y, _in.yMin + pad, _in.yMax - pad));
        private static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        private static void Strike(bool hit)
        {
            if (!hit || PlayerController.Instance == null) return;
            foreach (BossController b in BossController.ActiveBosses) if (b != null && !b.IsDead) { RunMemory.Acting(b); break; }
            RunMemory.Hurt();
            PlayerController.Instance.TakeDamage(1);
        }

        private static bool InCircle(Vector2 c, float r) => (Hero - c).sqrMagnitude < (r + 0.12f) * (r + 0.12f);
        private static bool OnLine(Vector2 a, Vector2 b, float half) => BossController.DistancePointToSegment(Hero, a, b) < half + 0.14f;

        private static void Sfx(string key, float vol, float pitch = 1f) => ProceduralAudioManager.Instance?.PlaySfx(key, vol, pitch);

        private void Shoot(Vector2 at, Vector2 dir, float speed, float scale = 1f, float life = 5.5f, bool homing = false) =>
            ProjectileManager.Instance?.SpawnEnemyProjectile(at, dir, speed, _b.Definition.SecondaryColor, scale, life, homing, (int)_b.Definition.AffinityFamily);

        /// <summary>一圈弹，朝主角附近留一个口子。</summary>
        private void Ring(Vector2 at, int n, float speed, float gapDeg, float scale = 1.05f)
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
        private (Vector2 a, Vector2 b) Across(Vector2 p, Vector2 dir)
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

        private IEnumerator Glide(Vector2 to, float time)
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
        private static Sprite InkStroke
        {
            get
            {
                if (_ink != null) return _ink;
                var tex = Resources.Load<Texture2D>("Rigs/u_ink");
                return _ink = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
            }
        }

        private SpriteRenderer Put(Sprite s, Vector2 at, int order, float scale = 1f, float rot = 0f)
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

        private SpriteRenderer Put(string key, Vector2 at, int order, float scale = 1f, float rot = 0f) => Put(ShotArt.Get(key)[0], at, order, scale, rot);

        private SpriteRenderer Tiled(string key, Vector2 at, Vector2 size, float rot, int order)
        {
            SpriteRenderer sr = Put(key, at, order, 1f, rot);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = size;
            return sr;
        }

        private static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);
        private static void Kill(Component c) { if (c != null) Destroy(c.gameObject); }

        private IEnumerator Fade(SpriteRenderer sr, float time)
        {
            Color c = sr.color;
            for (float t = 0f; t < 1f; t += Dt / time) { sr.color = A(c, c.a * (1f - t)); yield return null; }
            Kill(sr);
        }

        /// <summary>圆形预警：外圈先弹出来，里面涨满就落招。</summary>
        private IEnumerator Omen(Vector2 at, float r, float time)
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
        private IEnumerator OmenLine(Vector2 a, Vector2 b, float width, float time)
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
        private class Ray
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

        private void Boom(Vector2 at, float r, float shake, string sound, float pitch)
        {
            Strike(InCircle(at, r));
            CameraRig2D.Instance?.AddShake(shake);
            Sfx(sound, 0.6f, pitch);
            VfxManager.Instance?.SpawnShockwave(at, r * 0.4f, r * 1.25f, Crimson, 0.3f, 0.2f);
            ParticleField.Dust(at, Vector2.up, 12, 180f, 4.5f, new Color(0.62f, 0.56f, 0.56f, 0.8f), 0.22f);
            AtmosphereController.Flash(at, _b.Definition.SecondaryColor, r * 2.2f, 1.6f, 0.25f);
        }

        // ---------------------------------------------------------------- 赫菲斯：锻打。追着主角一锤一锤砸，最后一锤最重。
        private IEnumerator Hammer(int n)
        {
            for (int i = 0; i < n; i++)
            {
                bool last = i == n - 1;
                Piece(HammerFall(Inside(Hero + Random.insideUnitCircle * 0.5f, 0.6f), last ? 3.4f : 2.1f, last));
                yield return Wait(last ? 0.2f : 0.66f);
            }
            yield return AllDone();
        }

        private IEnumerator HammerFall(Vector2 at, float r, bool heavy)
        {
            float warn = heavy ? 1.15f : 0.85f, fall = 0.24f;
            StartCoroutine(Omen(at, r, warn));
            yield return Wait(warn - fall);
            float size = r / 2.3f;
            Vector2 rest = at + Vector2.up * (1.75f * size);
            SpriteRenderer h = Put("u_hammer", rest, SortingOrders.Projectile - 6, size);
            for (float t = 0f; t < 1f; t += Dt / fall)
            {
                h.transform.position = rest + new Vector2(2.2f, 10f) * (1f - t * t);
                h.transform.rotation = Quaternion.Euler(0f, 0f, -34f * (1f - t));
                yield return null;
            }
            h.transform.SetPositionAndRotation(rest, Quaternion.identity);
            _b.Rig.Release(Vector2.down);
            Boom(at, r, heavy ? 0.5f : 0.26f, "explosion", heavy ? 0.6f : 0.85f);
            Sfx("crit_hit", 0.7f, heavy ? 0.5f : 0.7f);
            ParticleField.Sparks(at, Vector2.up, heavy ? 34 : 16, 180f, 11f, new Color(1f, 0.75f, 0.3f), 0.09f, 0.4f);
            Ring(at, heavy ? 22 : 8, heavy ? 6.2f : 5.4f, heavy ? 44f : 0f);
            ProjectileManager.Instance?.SpawnHazardZone(at, r * 0.6f, 2.2f, 1f, PayloadEffect.IgniteBurn, _b.Definition.PrimaryColor, false);
            for (float t = 0f; t < 1f; t += Dt / 0.2f) { h.transform.position = rest + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 0.35f); yield return null; }
            yield return Wait(0.12f);
            for (float t = 0f; t < 1f; t += Dt / 0.3f) { h.transform.position = rest + Vector2.up * (t * t * 9f); h.color = A(Color.white, 1f - t * t); yield return null; }
            Kill(h);
        }

        // ---------------------------------------------------------------- 凛音：断弦。冰弦横贯全场，绷紧、断开、碎成冰碴。
        private IEnumerator Strings(int waves)
        {
            for (int w = 0; w < waves; w++)
            {
                float ang = w % 3 == 0 ? 0f : w % 3 == 1 ? 90f : 32f;
                Vector2 dir = Dir(ang), side = Dir(ang + 90f);
                float gap = w % 3 == 1 ? 3.9f : 3.3f;
                for (int k = -3; k <= 3; k++)
                {
                    Vector2 p = Hero + side * (k * gap);
                    if (!_in.Contains(p) && w % 3 != 2) continue;
                    (Vector2 a, Vector2 b) = Across(p, dir);
                    if ((b - a).sqrMagnitude > 4f && Vector2.Dot(b - a, dir) > 0f) Piece(IceString(a, b));
                }
                if (w == waves - 1) // 最后一轮再叠一组反斜的
                {
                    Vector2 d2 = Dir(-32f), s2 = Dir(58f);
                    for (int k = -2; k <= 2; k++)
                    {
                        (Vector2 a, Vector2 b) = Across(Hero + s2 * (k * 4.6f), d2);
                        if ((b - a).sqrMagnitude > 4f && Vector2.Dot(b - a, d2) > 0f) Piece(IceString(a, b));
                    }
                }
                _b.Rig.Release(Vector2.up);
                yield return Wait(1.55f);
            }
            yield return AllDone();
        }

        private IEnumerator IceString(Vector2 a, Vector2 b)
        {
            yield return OmenLine(a, b, 0.55f, 0.85f);
            Vector2 d = b - a, n = new Vector2(-d.y, d.x).normalized;
            SpriteRenderer s = Tiled("u_string", (a + b) * 0.5f, new Vector2(d.magnitude, 0.7647f), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, SortingOrders.Projectile - 5);
            Sprite[] f = ShotArt.Get("u_string");
            Sfx("hit_star", 0.5f, Random.Range(0.55f, 0.8f));
            for (float t = 0f; t < 0.75f; t += Dt)
            {
                float hum = Mathf.Exp(-t * 6f) * Mathf.Sin(t * 70f) * 0.16f;
                s.transform.position = (a + b) * 0.5f + n * hum;
                s.sprite = f[(int)(t * 14f) % f.Length];
                s.color = t < 0.07f ? new Color(1f, 0.8f, 0.86f) : Color.white;
                Strike(OnLine(a, b, 0.24f));
                yield return null;
            }
            Kill(s);
            Sfx("hit_frost", 0.7f, 0.7f);
            int shards = Mathf.Clamp(Mathf.RoundToInt(d.magnitude / 4.5f), 1, 4);
            for (int i = 0; i < shards; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, (i + 0.5f) / shards);
                Shoot(p, i % 2 == 0 ? n : -n, 3.6f, 0.95f, 3.2f);
            }
            for (int i = 0; i < 7; i++) ParticleField.Sparks(Vector2.Lerp(a, b, Random.value), n, 2, 180f, 3f, new Color(0.8f, 0.95f, 1f), 0.07f, 0.4f);
        }

        // ---------------------------------------------------------------- 玄墨子：狂草。先写一个占满全场的“火”，再朝主角连划几笔。
        private static readonly Vector2[][] FireGlyph =
        {
            new[] { new Vector2(-6.0f, 2.2f), new Vector2(-4.0f, -0.6f) },
            new[] { new Vector2(6.2f, 2.6f), new Vector2(3.6f, -0.2f) },
            new[] { new Vector2(0.4f, 5.8f), new Vector2(-0.4f, 0.6f), new Vector2(-6.4f, -5.6f) },
            new[] { new Vector2(0.1f, 0.4f), new Vector2(6.8f, -5.6f) }
        };

        private IEnumerator Calligraphy(int slashes, bool glyph = true)
        {
            if (glyph)
            {
                foreach (Vector2[] s in FireGlyph)
                {
                    for (int i = 0; i + 1 < s.Length; i++) Piece(InkSlash(Mid + s[i], Mid + s[i + 1], 1.5f, 0.9f + i * 0.12f, false));
                    yield return Wait(0.36f);
                }
                yield return Wait(0.9f);
            }
            for (int i = 0; i < slashes; i++)
            {
                (Vector2 a, Vector2 b) = Across(Inside(Hero, 0.3f), Dir(Random.Range(0f, 180f)));
                if (i % 2 == 1) (a, b) = (b, a);
                Piece(InkSlash(a, b, 1.25f, 0.72f, true));
                yield return Wait(0.5f);
            }
            yield return AllDone();
        }

        private IEnumerator InkSlash(Vector2 a, Vector2 b, float w, float warn, bool drops)
        {
            yield return OmenLine(a, b, w, warn);
            Vector2 d = b - a;
            float len = d.magnitude / 8f * 1.06f, rot = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            SpriteRenderer red = Put(InkStroke, a, OmenOrder + 1, 1f, rot), ink = Put(InkStroke, a, OmenOrder + 2, 1f, rot);
            _b.Rig.Release(d.normalized);
            Sfx("hit_ink", 0.9f, Random.Range(0.55f, 0.75f));
            Sfx("dash_phase", 0.5f, 0.7f);
            CameraRig2D.Instance?.Kick(d.normalized, 0.10f);
            for (float t = 0f; t < 1f; t += Dt / 0.13f)
            {
                red.transform.localScale = new Vector3(len * t, w * 1.5f, 1f);
                ink.transform.localScale = new Vector3(len * t, w * 1.15f, 1f);
                red.color = Crimson;
                ink.color = Color.Lerp(Hot, Ink, t);
                Strike(OnLine(a, Vector2.Lerp(a, b, t), w * 0.5f));
                yield return null;
            }
            red.transform.localScale = new Vector3(len, w * 1.5f, 1f);
            ink.transform.localScale = new Vector3(len, w * 1.15f, 1f);
            ink.color = Ink;
            Strike(OnLine(a, b, w * 0.5f));
            Vector2 n = new Vector2(-d.y, d.x).normalized;
            int k = drops ? 4 : Mathf.Max(2, Mathf.RoundToInt(d.magnitude / 2.6f));
            for (int i = 0; i < k; i++) Shoot(Vector2.Lerp(a, b, (i + 0.5f) / k), i % 2 == 0 ? n : -n, 3.4f, 0.95f, 3.4f);
            for (float t = 0f; t < 1f; t += Dt / 0.22f) { red.color = A(Crimson, 1f - t); yield return null; }
            Kill(red);
            yield return Wait(0.7f);
            yield return Fade(ink, 0.7f);
        }

        // ---------------------------------------------------------------- 维奥：死亡四拍。棋盘格亮三拍，第四拍钟响。
        private IEnumerator Beats(int bars)
        {
            const int cols = 6, rows = 4;
            Vector2 cell = new Vector2(_in.width / cols, _in.height / rows);
            Vector2[] at = { new Vector2(_in.xMin + 1.1f, _in.yMax - 0.6f), new Vector2(_in.xMax - 1.1f, _in.yMax - 0.6f), new Vector2(_in.xMin + 1.1f, _in.yMin + 1.3f), new Vector2(_in.xMax - 1.1f, _in.yMin + 1.3f) };
            var bells = new List<SpriteRenderer>();
            foreach (Vector2 p in at) bells.Add(Put("u_bell", p, SortingOrders.Projectile - 6, 0.95f));
            for (float t = 0f; t < 1f; t += Dt / 0.35f)
            {
                float e = 1f - Mathf.Pow(1f - t, 3f);
                for (int i = 0; i < 4; i++) bells[i].transform.position = at[i] + Vector2.up * (6f * (1f - e));
                yield return null;
            }
            float ring = 0f, clock = 0f;
            void Swing()
            {
                clock += Dt;
                for (int i = 0; i < 4; i++) bells[i].transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(clock * 9f + i * 1.6f) * 16f * ring);
                ring = Mathf.MoveTowards(ring, 0.15f, Dt * 1.6f);
            }
            for (int bar = 0; bar < bars; bar++)
            {
                float beat = Mathf.Max(0.30f, 0.46f - bar * 0.045f);
                var hot = new List<SpriteRenderer>();
                for (int x = 0; x < cols; x++)
                    for (int y = 0; y < rows; y++)
                        if ((x + y + bar) % 2 == 0)
                            hot.Add(Tiled("t_strip", _in.min + new Vector2((x + 0.5f) * cell.x, (y + 0.5f) * cell.y), cell - Vector2.one * 0.10f, 0f, OmenOrder));
                for (int k = 0; k < 3; k++)
                {
                    Sfx("hit_sound", 0.75f, 0.9f + k * 0.2f);
                    ring = 0.5f;
                    for (float t = 0f; t < beat; t += Dt)
                    {
                        float a = 0.30f + k * 0.26f + 0.30f * Mathf.Exp(-t * 14f);
                        foreach (SpriteRenderer s in hot) { s.color = A(Color.white, a); s.size = cell * (0.80f + 0.07f * k + 0.05f * Mathf.Exp(-t * 14f)); }
                        Swing();
                        yield return null;
                    }
                }
                Sfx("hit_sound", 1f, 0.5f);
                Sfx("explosion", 0.4f, 1.1f);
                CameraRig2D.Instance?.AddShake(0.22f);
                ring = 1.6f;
                _b.Rig.Release(Vector2.up);
                int hx = Mathf.FloorToInt((Hero.x - _in.xMin) / cell.x), hy = Mathf.FloorToInt((Hero.y - _in.yMin) / cell.y);
                Strike(_in.Contains(Hero) && (hx + hy + bar) % 2 == 0);
                foreach (Vector2 p in at)
                {
                    Shoot(p, (Hero - p).normalized, 5.6f);
                    VfxManager.Instance?.SpawnShockwave(p, 0.3f, 1.8f, _b.Definition.PrimaryColor, 0.35f, 0.14f);
                }
                var blaze = new List<SpriteRenderer>();
                foreach (SpriteRenderer s in hot)
                {
                    blaze.Add(Tiled("u_soup", s.transform.position, cell - Vector2.one * 0.1f, 0f, OmenOrder + 1));
                    ParticleField.Sparks(s.transform.position, Vector2.up, 5, 180f, 6f, new Color(1f, 0.85f, 0.5f), 0.08f, 0.3f);
                    Kill(s);
                }
                for (float t = 0f; t < 1f; t += Dt / 0.26f)
                {
                    foreach (SpriteRenderer s in blaze) s.color = A(Color.Lerp(new Color(2f, 1.8f, 1.5f), Color.white, t * 3f), 1f - t * t);
                    Swing();
                    yield return null;
                }
                foreach (SpriteRenderer s in blaze) Kill(s);
            }
            for (float t = 0f; t < 1f; t += Dt / 0.35f)
            {
                for (int i = 0; i < 4; i++) bells[i].transform.position = at[i] + Vector2.up * (8f * t * t);
                yield return null;
            }
            foreach (SpriteRenderer s in bells) Kill(s);
        }

        // ---------------------------------------------------------------- 阿尔法：磁极转子。四道高压电绕场转，中途反向。
        private IEnumerator Rotor()
        {
            yield return Glide(Mid + Vector2.up * 0.4f, 0.55f);
            Vector2 c = transform.position;
            int arms = _rage ? 5 : 4;
            float ang = Mathf.Atan2(Hero.y - c.y, Hero.x - c.x) * Mathf.Rad2Deg + 180f / arms, arc = 0f;
            var rays = new Ray[arms];
            for (int i = 0; i < arms; i++)
            {
                rays[i] = new Ray(_box);
                StartCoroutine(OmenLine(c, Across(c, Dir(ang + i * 360f / arms)).b, 0.6f, 1f));
            }
            yield return Wait(1f);
            Sfx("hit_volt", 1f, 0.5f);
            CameraRig2D.Instance?.AddShake(0.2f);
            float sign = Random.value < 0.5f ? 1f : -1f, zap = 0f;
            foreach (float secs in new[] { 2.7f, -0.55f, 2.7f })
            {
                bool rest = secs < 0f;
                for (float t = 0f; t < Mathf.Abs(secs); t += Dt)
                {
                    float ease = Mathf.Clamp01(t / 0.6f) * Mathf.Clamp01((Mathf.Abs(secs) - t) / 0.25f);
                    if (!rest) ang += sign * (_rage ? 50f : 44f) * ease * Dt;
                    arc -= Dt;
                    zap -= Dt;
                    float w = rest ? 0.10f + 0.05f * Mathf.Sin(t * 40f) : 0.34f + 0.05f * Mathf.Sin(t * 50f);
                    for (int i = 0; i < arms; i++)
                    {
                        Vector2 dir = Dir(ang + i * 360f / arms), end = Across(c, dir).b;
                        rays[i].Set(c + dir * 0.9f, end, w);
                        if (!rest) Strike(OnLine(c + dir * 1.1f, end, 0.2f));
                        if (arc <= 0f)
                        {
                            VfxManager.Instance?.SpawnLightningArc(c + dir, end, _b.Definition.PrimaryColor, 0.09f);
                            ParticleField.Sparks(end, -dir, 3, 60f, 5f, new Color(1f, 0.8f, 0.85f), 0.07f, 0.25f);
                        }
                    }
                    if (arc <= 0f) arc = 0.08f;
                    if (zap <= 0f) { zap = 0.42f; Sfx("hit_volt", 0.35f, 0.7f); }
                    yield return null;
                }
                if (rest) { sign = -sign; Sfx("hit_volt", 1f, 0.6f); }
            }
            for (float t = 0f; t < 1f; t += Dt / 0.2f)
            {
                for (int i = 0; i < arms; i++) { Vector2 dir = Dir(ang + i * 360f / arms); rays[i].Set(c + dir * 0.9f, Across(c, dir).b, 0.34f * (1f - t)); }
                yield return null;
            }
            foreach (Ray r in rays) r.Kill();
        }

        // ---------------------------------------------------------------- 欧米伽：坍缩。黑洞把人往里拽，星屑从四面坠进来，最后炸开。
        private IEnumerator Singularity(float secs)
        {
            Vector2 c = Mid;
            if (((Vector2)transform.position - c).magnitude < 3f) StartCoroutine(Glide(c + Vector2.up * 4.2f, 0.6f));
            yield return Omen(c, 1.3f, 0.8f);
            SpriteRenderer hole = Put("u_hole", c, OmenOrder + 3, 0.1f);
            Sprite[] f = ShotArt.Get("u_hole");
            Sfx("hit_void", 1f, 0.5f);
            float drop = 0f, hum = 0f;
            for (float t = 0f; t < secs; t += Dt)
            {
                float grow = Mathf.Clamp01(t / 0.5f), size = (0.55f + 0.45f * t / secs) * (1f - Mathf.Pow(1f - grow, 3f));
                hole.sprite = f[(int)(t * 13f) % f.Length];
                hole.transform.localScale = Vector3.one * size;
                Vector2 to = c - Hero;
                PlayerController.Instance?.ApplyExternalPush(to.normalized * (Mathf.Lerp(20f, 32f, t / secs) * grow * Dt)); // 外力按 8/秒衰减，折合每秒拽 2.5–4 格
                Strike(to.magnitude < 0.95f * size + 0.2f);
                drop -= Dt;
                hum -= Dt;
                if (drop <= 0f)
                {
                    drop = _rage ? 0.12f : 0.16f;
                    Vector2 edge = Across(c, Dir(Random.Range(0f, 360f))).b;
                    Shoot(edge, c - edge, 5.4f, 0.95f, (edge - c).magnitude / 5.4f - 0.1f);
                }
                if (hum <= 0f) { hum = 0.5f; Sfx("hit_void", 0.4f, 0.6f + 0.3f * t / secs); }
                ParticleField.Mote(c + Random.insideUnitCircle.normalized * 3.4f * size, -Random.insideUnitCircle, new Color(0.85f, 0.65f, 1f), 0.07f, 0.4f);
                yield return null;
            }
            const float r = 4.3f;
            StartCoroutine(Omen(c, r, 0.95f));
            for (float t = 0f; t < 1f; t += Dt / 0.95f)
            {
                hole.sprite = f[(int)(t * 24f) % f.Length];
                hole.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.12f, t * t);
                yield return null;
            }
            Kill(hole);
            _b.Rig.Release(Vector2.up);
            Boom(c, r, 0.55f, "explosion", 0.55f);
            Ring(c, 26, 6.6f, 46f);
            yield return Wait(0.22f);
            Ring(c, 26, 4.6f, 46f);
        }

        // ---------------------------------------------------------------- 孢皇：步步生菇。站哪儿哪儿长，长熟就炸。
        private IEnumerator Mushrooms(int n)
        {
            for (int i = 0; i < n; i++)
            {
                Vector2 at = Inside(i % 3 == 2 ? Hero + Random.insideUnitCircle * 4f : Hero + Random.insideUnitCircle * 0.4f, 0.5f);
                Piece(Mushroom(at, 1.55f));
                yield return Wait(0.32f);
            }
            yield return AllDone();
        }

        private IEnumerator Mushroom(Vector2 at, float r)
        {
            const float warn = 1.25f;
            StartCoroutine(Omen(at, r, warn));
            Sprite[] f = ShotArt.Get("u_shroom");
            SpriteRenderer s = Put(f[0], at + Vector2.up * 0.35f, SortingOrders.ActorBase - 7);
            Sfx("hit_spore", 0.5f, Random.Range(0.9f, 1.3f));
            for (float t = 0f; t < warn; t += Dt)
            {
                float k = Mathf.Clamp01(t / 0.25f), g = k - 1f, pop = 1f + 2.7f * g * g * g + 1.7f * g * g, ripe = Mathf.Clamp01((t - 0.6f) / (warn - 0.6f));
                float wob = Mathf.Sin(t * (14f + ripe * 26f)) * (0.04f + 0.09f * ripe);
                s.sprite = t > 0.6f && (int)(t * (8f + 14f * ripe)) % 2 == 0 ? f[1] : f[0];
                s.transform.localScale = new Vector3(pop * (1f + ripe * 0.35f + wob), pop * (1f + ripe * 0.35f - wob), 1f);
                yield return null;
            }
            Kill(s);
            Boom(at, r, 0.10f, "hit_spore", 0.6f);
            ParticleField.Chunks(at, Vector2.up, 9, 180f, 5f, new Color(0.69f, 0.29f, 0.85f), new Color(0.91f, 0.86f, 0.78f), 0.11f, 0.4f, 0.8f, 4f);
            float a0 = Random.Range(0f, 360f);
            for (int i = 0; i < 4; i++) Shoot(at, Dir(a0 + i * 90f), 4.4f, 0.95f, 2.6f);
        }

        // ---------------------------------------------------------------- 饕叔：鸳鸯锅。地面分成两半，哪边滚了就往另一边跑。
        private IEnumerator Hotpot(int rounds)
        {
            StartCoroutine(Glide(new Vector2(Mid.x, _in.yMax - 1.9f), 0.6f));
            Vector2 half = new Vector2(_in.width * 0.5f, _in.height);
            Vector2[] at = { new Vector2(_in.xMin + half.x * 0.5f, Mid.y), new Vector2(_in.xMax - half.x * 0.5f, Mid.y) };
            var broth = new[] { Tiled("u_broth", at[0], half, 0f, FloorOrder), Tiled("u_broth", at[1], half, 0f, FloorOrder) };
            var chili = new[] { Tiled("u_soup", at[0], half, 0f, FloorOrder + 1), Tiled("u_soup", at[1], half, 0f, FloorOrder + 1) };
            var rail = new Ray(_box);
            Sprite[] fb = ShotArt.Get("u_broth"), fr = ShotArt.Get("u_soup");
            float clock = 0f, flood = 0f, bub = 0f;
            var heat = new float[2];
            void Stir(float level)
            {
                clock += Dt;
                flood = Mathf.MoveTowards(flood, level, Dt * 2f);
                int k = (int)(clock * 6f) % 4;
                for (int i = 0; i < 2; i++)
                {
                    broth[i].sprite = fb[k];
                    chili[i].sprite = fr[k];
                    broth[i].color = A(new Color(0.78f, 0.74f, 0.72f), 0.9f * flood);
                    chili[i].color = A(Color.white, heat[i] * flood);
                }
                rail.Set(new Vector2(Mid.x, _in.yMin), new Vector2(Mid.x, _in.yMax), 0.16f * flood);
            }
            Sfx("hit_splash", 1f, 0.5f);
            int side = Hero.x < Mid.x ? 0 : 1; // 先烧主角站的那边
            for (int round = 0; round < rounds; round++, side = 1 - side)
            {
                SpriteRenderer warn = Tiled("t_strip", at[side], half, 0f, OmenOrder);
                float lead = round == 0 ? 1.7f : 1.4f; // 从最边上跑到对面大约要 1.5 秒
                for (float t = 0f; t < 1f; t += Dt / lead)
                {
                    warn.color = A(Color.white, (0.35f + 0.65f * t) * (0.75f + 0.25f * Mathf.Sin(t * lead * (12f + 18f * t))));
                    heat[side] = t * 0.45f;
                    Stir(1f);
                    yield return null;
                }
                Kill(warn);
                Boom(new Vector2(at[side].x, Mid.y), 0.01f, 0.24f, "hit_splash", 0.45f);
                Sfx("explosion", 0.35f, 0.8f);
                float knife = 0.35f;
                for (float t = 0f; t < 1.7f; t += Dt)
                {
                    heat[side] = Mathf.MoveTowards(heat[side], 1f, Dt * 6f);
                    heat[1 - side] = Mathf.MoveTowards(heat[1 - side], 0f, Dt * 3f);
                    Stir(1f);
                    if (t > 0.12f) Strike(_in.Contains(Hero) && (Hero.x < Mid.x ? 0 : 1) == side && Mathf.Abs(Hero.x - Mid.x) > 0.3f);
                    bub -= Dt;
                    if (bub <= 0f)
                    {
                        bub = 0.05f;
                        Vector2 p = at[side] + new Vector2(Random.Range(-0.5f, 0.5f) * half.x, Random.Range(-0.5f, 0.5f) * half.y);
                        ParticleField.Mote(p, Vector2.up * Random.Range(0.8f, 2f), Random.value < 0.5f ? new Color(1f, 0.45f, 0.2f) : new Color(1f, 0.75f, 0.4f), Random.Range(0.08f, 0.16f), 0.5f);
                    }
                    knife -= Dt;
                    if (knife <= 0f) { knife = _rage ? 0.5f : 0.72f; Piece(Cleaver(transform.position, Hero)); }
                    yield return null;
                }
            }
            for (float t = 0f; t < 0.6f; t += Dt) { heat[0] = Mathf.MoveTowards(heat[0], 0f, Dt * 3f); heat[1] = Mathf.MoveTowards(heat[1], 0f, Dt * 3f); Stir(0f); yield return null; }
            rail.Kill();
            for (int i = 0; i < 2; i++) { Kill(broth[i]); Kill(chili[i]); }
            yield return AllDone();
        }

        private IEnumerator Cleaver(Vector2 from, Vector2 aim)
        {
            Vector2 dir = (aim - from).normalized, end = Across(from, dir).b;
            float len = (end - from).magnitude, spin = Random.Range(0f, 360f);
            StartCoroutine(OmenLine(from, end, 0.9f, 0.5f));
            SpriteRenderer k = Put("u_cleaver", from, SortingOrders.Projectile, 1f);
            for (float t = 0f; t < 0.5f; t += Dt) { spin += 420f * Dt; k.transform.position = from - dir * Mathf.Sin(t * Mathf.PI) * 0.6f; k.transform.rotation = Quaternion.Euler(0f, 0f, spin); yield return null; }
            _b.Rig.Release(dir);
            Sfx("hit_saw", 0.9f, 0.6f);
            for (float x = 0f; x < len; x += 15f * Dt)
            {
                spin -= 1300f * Dt;
                Vector2 p = from + dir * x;
                k.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, 0f, spin));
                Strike(InCircle(p, 0.55f));
                yield return null;
            }
            Sfx("hit_stone", 0.6f);
            CameraRig2D.Instance?.Kick(dir, 0.05f);
            ParticleField.Sparks(end, -dir, 8, 70f, 7f, new Color(1f, 0.9f, 0.7f), 0.07f, 0.3f);
            k.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 180f);
            yield return Wait(0.35f);
            yield return Fade(k, 0.25f);
        }

        // ---------------------------------------------------------------- 吉尔伽：金币雨和鼠夹。
        private IEnumerator CoinStorm(int coins)
        {
            var traps = new List<Vector2>();
            for (int i = 0, guard = 0; i < (_rage ? 11 : 8) && guard < 200; guard++)
            {
                Vector2 p = new Vector2(Random.Range(_in.xMin + 1f, _in.xMax - 1f), Random.Range(_in.yMin + 1f, _in.yMax - 1f));
                if ((p - Hero).magnitude < 2f || traps.Exists(q => (q - p).magnitude < 2.6f)) continue;
                traps.Add(p);
                i++;
                Piece(MouseTrap(p, 0.7f + coins * 0.24f));
            }
            yield return Wait(0.6f);
            for (int i = 0; i < coins; i++)
            {
                Vector2 at = i % 2 == 0 ? Hero + Random.insideUnitCircle * 0.7f : new Vector2(Random.Range(_in.xMin, _in.xMax), Random.Range(_in.yMin, _in.yMax));
                Piece(CoinFall(Inside(at, 0.7f)));
                yield return Wait(0.24f);
            }
            yield return AllDone();
        }

        private IEnumerator MouseTrap(Vector2 at, float life)
        {
            Sprite[] f = ShotArt.Get("u_trap");
            SpriteRenderer s = Put(f[0], at, OmenOrder + 4);
            SpriteRenderer ring = Put("t_ring", at, OmenOrder, 0.42f);
            for (float t = 0f; t < 1f; t += Dt / 0.25f) { s.transform.position = at + Vector2.up * (3f * (1f - t) * (1f - t)); s.color = A(Color.white, t); yield return null; }
            s.transform.position = at;
            yield return Wait(0.35f);
            for (float t = 0f; t < life; t += Dt)
            {
                ring.color = A(Color.white, 0.55f + 0.3f * Mathf.Sin(t * 7f));
                if (InCircle(at, 0.5f))
                {
                    s.sprite = f[1];
                    Strike(true);
                    Sfx("crit_hit", 0.8f, 1.2f);
                    CameraRig2D.Instance?.AddShake(0.12f);
                    ParticleField.Sparks(at, Vector2.up, 8, 80f, 6f, new Color(1f, 0.9f, 0.6f), 0.07f, 0.25f);
                    for (float j = 0f; j < 1f; j += Dt / 0.4f) { s.transform.position = at + Vector2.up * (Mathf.Abs(Mathf.Sin(j * 9f)) * 0.3f * (1f - j)); yield return null; }
                    break;
                }
                yield return null;
            }
            Kill(ring);
            yield return Fade(s, 0.3f);
        }

        private IEnumerator CoinFall(Vector2 at)
        {
            const float r = 1.0f, warn = 0.85f, fall = 0.34f;
            StartCoroutine(Omen(at, r, warn));
            yield return Wait(warn - fall);
            Sprite[] f = ShotArt.Get("u_coin");
            SpriteRenderer c = Put(f[0], at, SortingOrders.Projectile, 1.5f);
            for (float t = 0f; t < 1f; t += Dt / fall)
            {
                c.transform.position = at + new Vector2(1.6f, 9f) * (1f - t);
                c.sprite = f[(int)(t * 13f) % f.Length];
                yield return null;
            }
            c.sprite = f[0];
            c.transform.position = at;
            Boom(at, r, 0.08f, "hit_gold", 0.8f);
            float a0 = Random.value < 0.5f ? 0f : 45f;
            for (int i = 0; i < 4; i++) Shoot(at, Dir(a0 + i * 90f), 4.8f, 0.9f, 2.4f);
            yield return Fade(c, 0.35f);
        }

        // ---------------------------------------------------------------- 绯碑修罗：立碑问罪。每块碑放出十字红光，最后齐射。
        private IEnumerator Tribunal(int rounds)
        {
            var steles = new List<SpriteRenderer>();
            var foot = new List<Vector2>();
            for (int i = 0; i < rounds; i++)
            {
                Vector2 h = Inside(Hero, 0.8f);
                Vector2[] at = { new Vector2(h.x, Far(h.y, _in.yMin, _in.yMax)), new Vector2(Far(h.x, _in.xMin, _in.xMax), h.y) };
                foreach (Vector2 p in at) { foot.Add(p); Piece(SteleFall(p, steles)); }
                yield return Wait(0.75f);
                foreach (Vector2 p in at) Piece(CrossRay(p, 0.62f, 0.8f));
                yield return Wait(1.2f);
            }
            yield return Wait(0.25f);
            foreach (Vector2 p in foot) Piece(CrossRay(p, 0.62f, 1.25f)); // 齐射：格子之间总有空档
            yield return AllDone();
            foreach (SpriteRenderer s in steles)
            {
                ParticleField.Chunks(s.transform.position, Vector2.up, 8, 180f, 4f, new Color(0.42f, 0.16f, 0.25f), new Color(0.17f, 0.05f, 0.11f), 0.14f, 0.6f, 0.9f, 4f);
                Kill(s);
            }
            Sfx("hit_stone", 0.9f, 0.7f);
        }

        /// <summary>离 v 至少三格远的随机位置。</summary>
        private static float Far(float v, float lo, float hi)
        {
            for (int k = 0; k < 20; k++) { float r = Random.Range(lo + 1.2f, hi - 1.2f); if (Mathf.Abs(r - v) > 3f) return r; }
            return v < (lo + hi) * 0.5f ? hi - 1.4f : lo + 1.4f;
        }

        private IEnumerator SteleFall(Vector2 at, List<SpriteRenderer> all)
        {
            StartCoroutine(Omen(at, 0.95f, 0.7f));
            yield return Wait(0.45f);
            Vector2 rest = at + Vector2.up * 0.95f;
            SpriteRenderer s = Put("u_stele", rest, SortingOrders.ActorBase - 8);
            for (float t = 0f; t < 1f; t += Dt / 0.25f) { s.transform.position = rest + Vector2.up * (9f * (1f - t * t)); yield return null; }
            s.transform.position = rest;
            all.Add(s);
            Boom(at, 0.95f, 0.16f, "hit_stone", 0.6f);
        }

        private IEnumerator CrossRay(Vector2 p, float width, float warn)
        {
            (Vector2 a, Vector2 b) = Across(p, Vector2.right);
            (Vector2 c, Vector2 d) = Across(p, Vector2.up);
            StartCoroutine(OmenLine(a, b, width, warn));
            yield return OmenLine(c, d, width, warn);
            Ray h = new Ray(_box), v = new Ray(_box);
            _b.Rig.Release((Hero - (Vector2)transform.position).normalized);
            Sfx("echo_pulse", 0.6f, 0.55f);
            CameraRig2D.Instance?.AddShake(0.16f);
            for (float t = 0f; t < 0.42f; t += Dt)
            {
                float w = width * (t < 0.05f ? 1.3f : 1f - Mathf.Clamp01((t - 0.24f) / 0.18f));
                h.Set(a, b, w);
                v.Set(c, d, w);
                if (t < 0.28f) Strike(OnLine(a, b, width * 0.45f) || OnLine(c, d, width * 0.45f));
                yield return null;
            }
            h.Kill();
            v.Kill();
        }

        // ---------------------------------------------------------------- 逆晷公爵：停钟。长针一格一格走，忽然停住，再飞快倒转。
        private IEnumerator StoppedClock(int ticks)
        {
            StartCoroutine(Glide(Mid + Vector2.up * 0.4f, 0.5f));
            Vector2 c = Mid;
            SpriteRenderer dial = Put("u_dial", c, FloorOrder, 1.42f);
            Ray hand = new Ray(_box), hour = new Ray(_box);
            const float len = 6.0f, shortLen = 3.6f;
            float ang = Mathf.Atan2(Hero.y - c.y, Hero.x - c.x) * Mathf.Rad2Deg + 90f, small = ang + 180f;
            void Hands(float w)
            {
                hand.Set(c + Dir(ang) * 0.7f, c + Dir(ang) * len, w);
                hour.Set(c + Dir(small) * 0.7f, c + Dir(small) * shortLen, w * 1.3f);
            }
            void Touch() => Strike(OnLine(c + Dir(ang) * 0.9f, c + Dir(ang) * len, 0.18f) || OnLine(c + Dir(small) * 0.9f, c + Dir(small) * shortLen, 0.22f));
            for (float t = 0f; t < 1f; t += Dt / 0.95f)
            {
                dial.color = A(Color.white, 0.92f * Mathf.Clamp01(t * 2.5f));
                dial.transform.localScale = Vector3.one * (1.42f * (1f - Mathf.Pow(1f - Mathf.Clamp01(t * 2f), 3f)));
                Hands(0.09f + 0.03f * Mathf.Sin(t * 40f));
                yield return null;
            }
            for (int k = 0; k < ticks; k++)
            {
                Sfx("reload_ok", 0.7f, k % 2 == 0 ? 0.6f : 0.75f);
                float a0 = ang, s0 = small;
                for (float t = 0f; t < 1f; t += Dt / 0.13f)
                {
                    float e = 1f + 2.7f * Mathf.Pow(t - 1f, 3f) + 1.7f * (t - 1f) * (t - 1f);
                    ang = a0 - 30f * e;
                    small = s0 - 10f * e;
                    Hands(0.30f);
                    Touch();
                    yield return null;
                }
                ang = a0 - 30f;
                small = s0 - 10f;
                if (k % 2 == 1) Shoot(c + Dir(ang) * len, Dir(ang + 180f), 4.6f, 1f, 2.6f);
                for (float t = 0f; t < 0.40f; t += Dt) { Hands(0.30f); Touch(); yield return null; }
            }
            // 时间停住：一圈弹悬在半空
            var held = new List<ProjectileManager.ActiveBullet>();
            int n = _rage ? 26 : 20;
            for (int i = 0; i < n; i++)
            {
                if (i % 5 == 4 || ProjectileManager.Instance == null) continue; // 隔四发空一个口子
                Vector2 d = Dir(360f / n * i + ang);
                var b = ProjectileManager.Instance.SpawnEnemyProjectile(c + d * 5.7f, -d, 0f, _b.Definition.SecondaryColor, 1.05f, 6f, false, (int)_b.Definition.AffinityFamily);
                if (b != null) held.Add(b);
            }
            Sfx("echo_pulse", 0.9f, 0.45f);
            CameraRig2D.Instance?.AddShake(0.18f);
            for (float t = 0f; t < 0.95f; t += Dt) { Hands(0.10f + 0.03f * Mathf.Sin(t * 60f)); dial.color = Color.Lerp(new Color(1.6f, 1.6f, 1.8f, 0.92f), A(Color.white, 0.92f), t * 2f); yield return null; }
            foreach (var b in held) b.Speed = 5.2f;
            Sfx("dash_phase", 0.9f, 0.6f);
            for (float t = 0f; t < 2.0f; t += Dt)
            {
                float v = 95f * Mathf.Clamp01(t / 0.7f) * Mathf.Clamp01((2.0f - t) / 0.3f);
                ang += v * Dt;
                small += v * 0.6f * Dt;
                Hands(0.30f);
                Touch();
                yield return null;
            }
            for (float t = 0f; t < 1f; t += Dt / 0.4f) { Hands(0.3f * (1f - t)); dial.color = A(Color.white, 0.92f * (1f - t)); yield return null; }
            hand.Kill();
            hour.Kill();
            Kill(dial);
        }

        // ---------------------------------------------------------------- 母炉心：谁的招都会。随机模仿三招，再开一朵弹花。
        private IEnumerator Mimicry()
        {
            var moves = new List<Func<IEnumerator>> { () => Hammer(3), () => Strings(1), () => Calligraphy(4, false), () => Beats(2), () => Mushrooms(7), () => Tribunal(1), () => CoinStorm(8) };
            for (int i = 0; i < (_rage ? 4 : 3); i++)
            {
                int k = Random.Range(0, moves.Count);
                VfxManager.Instance?.SpawnShockwave(transform.position, 0.4f, 2.8f, Color.HSVToRGB(k / 7f, 0.7f, 1f), 0.35f, 0.16f);
                Sfx("echo_pulse", 0.6f, 0.7f + 0.15f * i);
                yield return moves[k]();
                moves.RemoveAt(k);
            }
            yield return Glide(Mid + Vector2.up * 0.4f, 0.5f);
            float ang = Random.Range(0f, 360f), drop = 0f;
            for (float t = 0f; t < 2.6f; t += Dt)
            {
                ang += (t < 1.3f ? 88f : -88f) * Dt;
                drop -= Dt;
                if (drop <= 0f)
                {
                    drop = 0.10f;
                    for (int k = 0; k < 5; k++) Shoot((Vector2)transform.position + Dir(ang + k * 72f) * 0.8f, Dir(ang + k * 72f), 5.4f);
                }
                yield return null;
            }
        }
    }
}
