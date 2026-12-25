using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 首领的小招：每位三招，前两招平时就用，第三招发怒后才会。没有露脸条，多数时候边走边放。
    /// 每一招都从这位首领的来历里长出来，彼此不通用。
    /// </summary>
    public partial class BossUltimate
    {
        public const int SmallMoves = 3;

        /// <summary>这一招自己管走位，别让首领乱走。</summary>
        public bool Hold { get; private set; }

        private IEnumerator Small(int id, int move)
        {
            switch (id * 10 + move)
            {
                case 0: return Splash();
                case 1: return Ram(1, 2.1f, 0.85f);
                case 2: return Cannonade();
                case 10: return Icicles();
                case 11: return Avalanche();
                case 12: return Reverb();
                case 20: return Swallows();
                case 21: return Splatter();
                case 22: return HiddenEdge();
                case 30: return Crescendo();
                case 31: return Counterpoint();
                case 32: return Tutti();
                case 40: return Grid();
                case 41: return Railgun();
                case 42: return Lanes();
                case 50: return Meteors();
                case 51: return Constellation();
                case 52: return Planets();
                case 60: return SporeCloud();
                case 61: return Mycelium();
                case 62: return Congregation();
                case 70: return RollingBlades();
                case 71: return StirFry();
                case 72: return Banquet();
                case 80: return Coins();
                case 81: return Ram(_rage ? 4 : 3, 1.7f, 0.55f);
                case 82: return Pipeline();
                case 90: return Verdict();
                case 91: return Summons();
                case 92: return Twelve();
                case 100: return Frozen();
                case 101: return Rewind();
                default: return TwoHands();
            }
        }

        // ---------------------------------------------------------------- 常用的零件
        private Vector2 Me => transform.position;
        private float AimAt(Vector2 from) { Vector2 d = Hero - from; return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; }

        /// <summary>打出去之后还要再摆弄的弹：停住、掉头、转弯都靠它。</summary>
        private ProjectileManager.ActiveBullet Hand(Vector2 at, Vector2 dir, float speed, float scale = 1f, float life = 6f) =>
            ProjectileManager.Instance?.SpawnEnemyProjectile(at, dir, speed, _b.Definition.SecondaryColor, scale, life, false, (int)_b.Definition.AffinityFamily);

        private static bool Alive(ProjectileManager.ActiveBullet b) => b != null && b.Go != null && b.Go.activeSelf && b.Age < b.MaxLife;

        private void Swing(Vector2 dir) => _b.Rig.Release(dir);

        /// <summary>抛出一团东西，落地炸开。</summary>
        private IEnumerator Lob(Vector2 at, float r, float fly, string key, float size, System.Action<Vector2> landed = null)
        {
            StartCoroutine(Omen(at, r, fly));
            Vector2 from = Me;
            Sprite[] f = ShotArt.Get(key);
            SpriteRenderer s = Put(f[0], from, SortingOrders.ActorBase + 30, size);
            for (float t = 0f; t < 1f; t += Dt / fly)
            {
                s.transform.position = Vector2.Lerp(from, at, t) + Vector2.up * (3.4f * 4f * t * (1f - t));
                s.transform.Rotate(0f, 0f, 420f * Dt);
                yield return null;
            }
            Kill(s);
            Boom(at, r, 0.08f, "explosion", 1.1f);
            landed?.Invoke(at);
        }

        /// <summary>亮一条线，再落一道光。</summary>
        private IEnumerator Beam(Vector2 a, Vector2 b, float width, float warn, string sound = "echo_pulse", float pitch = 0.8f)
        {
            yield return OmenLine(a, b, width, warn);
            Ray r = new Ray(_box);
            Sfx(sound, 0.5f, pitch);
            CameraRig2D.Instance?.AddShake(0.06f);
            for (float t = 0f; t < 0.32f; t += Dt)
            {
                r.Set(a, b, width * (t < 0.05f ? 1.2f : 1f - Mathf.Clamp01((t - 0.16f) / 0.16f)));
                if (t < 0.2f) Strike(OnLine(a, b, width * 0.42f));
                yield return null;
            }
            r.Kill();
        }

        // ---------------------------------------------------------------- 赫菲斯
        /// <summary>泼铁水：几勺铁水抛过来，落地还要烧一会儿。</summary>
        private IEnumerator Splash()
        {
            for (int i = 0; i < (_rage ? 5 : 3); i++)
            {
                Swing((Hero - Me).normalized);
                Sfx("hit_ember", 0.7f, 0.6f);
                Piece(Lob(Inside(Hero + Random.insideUnitCircle * (i == 0 ? 0.3f : 2.6f), 0.8f), 1.35f, 0.85f, "f_coal", 1.2f,
                    p => ProjectileManager.Instance?.SpawnHazardZone(p, 1.25f, 3.2f, 1f, PayloadEffect.IgniteBurn, _b.Definition.PrimaryColor, false)));
                yield return Wait(0.3f);
            }
            yield return AllDone();
        }

        /// <summary>冲撞：先亮一条路，再一头撞过去，撞到墙震出一圈弹。</summary>
        private IEnumerator Ram(int times, float width, float warn)
        {
            Hold = true;
            for (int k = 0; k < times; k++)
            {
                Vector2 from = Me, d = (Hero - from).normalized, end = Across(from, d).b - d * 1.6f;
                end = Inside(end, 1.4f);
                yield return OmenLine(from, end, width, warn);
                Sfx("dash_phase", 0.9f, 0.55f);
                Swing(d);
                float len = (end - from).magnitude, puff = 0f;
                for (float t = 0f; t < 1f; t += Dt * 21f / Mathf.Max(1f, len))
                {
                    transform.position = Vector2.Lerp(from, end, t);
                    Strike(InCircle(Me, width * 0.5f));
                    puff -= Dt;
                    if (puff <= 0f) { puff = 0.03f; ParticleField.Dust(Me + Vector2.down * 1.3f, -d, 3, 60f, 3f, new Color(0.62f, 0.56f, 0.56f, 0.8f), 0.22f); }
                    yield return null;
                }
                transform.position = end;
                CameraRig2D.Instance?.AddShake(0.24f);
                Sfx("explosion", 0.6f, 0.8f);
                Ring(end, times > 1 ? 10 : 18, 5.8f, 40f);
                yield return Wait(times > 1 ? 0.3f : 0.5f);
            }
            Hold = false;
        }

        /// <summary>炮轮：胸口的转轮炮四个口一起喷，一会儿快一会儿慢。</summary>
        private IEnumerator Cannonade()
        {
            float ang = AimAt(Me) + 45f, turn = Random.value < 0.5f ? 1f : -1f;
            for (int i = 0; i < 22; i++)
            {
                for (int k = 0; k < 4; k++) Shoot(Me + Dir(ang + k * 90f) * 0.9f, Dir(ang + k * 90f), i % 4 < 2 ? 7.6f : 5.2f, 1.1f);
                ang += turn * 11f;
                if (i % 2 == 0) Sfx("hit_ember", 0.35f, 0.7f);
                yield return Wait(0.13f);
            }
        }

        // ---------------------------------------------------------------- 凛音
        /// <summary>冰棱：一圈冰绕着她转，转够了一根一根朝你飞。</summary>
        private IEnumerator Icicles()
        {
            int n = _rage ? 14 : 10;
            var ring = new List<ProjectileManager.ActiveBullet>();
            for (int i = 0; i < n; i++) ring.Add(Hand(Me, Dir(360f / n * i), 0f, 1.15f, 9f));
            float spin = 0f;
            for (float t = 0f; t < 0.9f; t += Dt) { spin += 170f * Dt; Circle(ring, spin, Mathf.Lerp(0.6f, 2.3f, t / 0.9f)); yield return null; }
            for (int i = 0; i < n; i++)
            {
                var b = ring[i];
                if (Alive(b)) { b.Dir = (Hero - b.Pos).normalized; b.Speed = 9.4f; Sfx("hit_frost", 0.4f, 1.1f + 0.03f * i); }
                ring[i] = null;
                for (float t = 0f; t < 0.13f; t += Dt) { spin += 170f * Dt; Circle(ring, spin, 2.3f); yield return null; }
            }
        }

        private void Circle(List<ProjectileManager.ActiveBullet> ring, float spin, float r)
        {
            for (int i = 0; i < ring.Count; i++)
            {
                if (!Alive(ring[i])) continue;
                Vector2 d = Dir(360f / ring.Count * i + spin);
                ring[i].Pos = Me + d * r;
                ring[i].Dir = d;
            }
        }

        /// <summary>雪崩：左右两边轮流推过来一堵墙，墙上各有一个缺口。</summary>
        private IEnumerator Avalanche()
        {
            for (int k = 0; k < (_rage ? 5 : 3); k++)
            {
                float side = k % 2 == 0 ? 1f : -1f, x = side > 0f ? _in.xMin + 0.4f : _in.xMax - 0.4f, gap = Mathf.Clamp(Hero.y + Random.Range(-3.5f, 3.5f), _in.yMin + 2f, _in.yMax - 2f);
                for (float y = _in.yMin + 0.4f; y < _in.yMax; y += 1.0f)
                    if (Mathf.Abs(y - gap) > 1.7f) Shoot(new Vector2(x, y), Vector2.right * side, 6.2f, 1.05f, 5f);
                Sfx("hit_frost", 0.7f, 0.6f);
                yield return Wait(1.15f);
            }
        }

        /// <summary>回声：一圈音飞出去，停一下，又原路飞回来。</summary>
        private IEnumerator Reverb()
        {
            Hold = true;
            for (int k = 0; k < 3; k++) { Piece(Echo(20, k * 9f)); Sfx("hit_sound", 0.8f, 0.9f - 0.1f * k); yield return Wait(0.55f); }
            yield return AllDone();
            Hold = false;
        }

        private IEnumerator Echo(int n, float turn)
        {
            Vector2 c = Me;
            var all = new List<ProjectileManager.ActiveBullet>();
            float gate = AimAt(c) + Random.Range(-40f, 40f);
            for (int i = 0; i < n; i++)
            {
                float a = 360f / n * i + turn;
                if (Mathf.Abs(Mathf.DeltaAngle(a, gate)) > 20f) all.Add(Hand(c + Dir(a) * 0.6f, Dir(a), 8f, 1.05f, 5f));
            }
            for (float t = 0f; t < 0.95f; t += Dt) { foreach (var b in all) if (b != null) b.Speed = 8f * (1f - t / 0.95f); yield return null; }
            yield return Wait(0.3f);
            foreach (var b in all) if (Alive(b)) { b.Dir = (c - b.Pos).normalized; b.Speed = 6.4f; b.MaxLife = b.Age + (c - b.Pos).magnitude / 6.4f; }
            Sfx("hit_sound", 0.6f, 0.6f);
            yield return Wait(0.8f);
        }

        // ---------------------------------------------------------------- 玄墨子
        /// <summary>墨燕：放出几只燕子，慢慢跟着你飞。</summary>
        private IEnumerator Swallows()
        {
            float aim = AimAt(Me);
            int n = _rage ? 9 : 6;
            for (int i = 0; i < n; i++)
            {
                Shoot(Me, Dir(aim + (i % 2 == 0 ? 1f : -1f) * (35f + 12f * i)), 4.6f, 1.1f, 3.6f, true);
                Sfx("hit_ink", 0.4f, 1.1f);
                yield return Wait(0.12f);
            }
        }

        /// <summary>泼墨：一把墨甩出去，有快有慢，有大有小。</summary>
        private IEnumerator Splatter()
        {
            for (int k = 0; k < (_rage ? 3 : 2); k++)
            {
                float aim = AimAt(Me);
                Swing(Dir(aim));
                Sfx("hit_ink", 0.9f, 0.6f);
                for (int i = 0; i < 20; i++) Shoot(Me + Dir(aim) * 0.8f, Dir(aim + Random.Range(-30f, 30f)), Random.Range(3.8f, 9.2f), Random.Range(0.75f, 1.5f));
                yield return Wait(0.75f);
            }
        }

        /// <summary>藏锋：人从一处闪到另一处，走过的路上补一笔。</summary>
        private IEnumerator HiddenEdge()
        {
            Hold = true;
            for (int k = 0; k < 4; k++)
            {
                Vector2 from = Me, d = Quaternion.Euler(0f, 0f, Random.Range(-14f, 14f)) * (Hero - from).normalized, to = Inside(Hero + d * 4.5f, 1.4f);
                Piece(Beam(from, to, 1.1f, 0.5f, "hit_ink", 0.7f));
                yield return Wait(0.5f);
                ParticleField.Sparks(from, d, 14, 60f, 8f, Ink, 0.1f, 0.35f);
                transform.position = to;
                Swing(-d);
                for (int i = -2; i <= 2; i++) Shoot(to, Dir(AimAt(to) + i * 16f), 6.4f);
                yield return Wait(0.45f);
            }
            yield return AllDone();
            Hold = false;
        }

        // ---------------------------------------------------------------- 维奥
        /// <summary>渐强：一拍一把扇子，三发、五发、七发，越来越满。</summary>
        private IEnumerator Crescendo()
        {
            for (int k = 0; k < (_rage ? 6 : 5); k++)
            {
                int n = 3 + k * 2;
                float aim = AimAt(Me);
                for (int i = 0; i < n; i++) Shoot(Me, Dir(aim + (i - (n - 1) * 0.5f) * 11f), 6.4f + 0.5f * k, 0.95f + 0.06f * k);
                Swing(Dir(aim));
                Sfx("hit_sound", 0.45f + 0.09f * k, 0.8f + 0.08f * k);
                yield return Wait(0.42f);
            }
        }

        /// <summary>对位：两条旋律左右交缠着过来。</summary>
        private IEnumerator Counterpoint()
        {
            var all = new List<(ProjectileManager.ActiveBullet b, float born, float sign, Vector2 way)>();
            float clock = 0f, now = 0f;
            int left = _rage ? 30 : 22;
            while (left > 0 || now < 4.5f)
            {
                now += Dt;
                clock -= Dt;
                if (left > 0 && clock <= 0f)
                {
                    clock = 0.1f;
                    left--;
                    Vector2 way = (Hero - Me).normalized;
                    for (int s = -1; s <= 1; s += 2) all.Add((Hand(Me, way, 6.2f, 1f, 4.5f), now, s, way));
                    if (left % 3 == 0) Sfx("hit_sound", 0.3f, left % 2 == 0 ? 1.2f : 0.9f);
                }
                foreach (var a in all)
                    if (Alive(a.b)) a.b.Dir = Quaternion.Euler(0f, 0f, a.sign * 52f * Mathf.Cos((now - a.born) * 4.6f)) * a.way;
                if (left == 0 && now > 4.5f) break;
                yield return null;
            }
        }

        /// <summary>全体起立：四角的钟轮流敲，各荡开一圈。</summary>
        private IEnumerator Tutti()
        {
            var bells = new List<SpriteRenderer>();
            var at = new List<Vector2>();
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = new Vector2(i % 2 == 0 ? _in.xMin + 2f : _in.xMax - 2f, i < 2 ? _in.yMax - 2f : _in.yMin + 2f);
                at.Add(p);
                bells.Add(Put("u_bell", p, SortingOrders.ActorBase + 4, 0.5f));
            }
            yield return Wait(0.6f);
            for (int k = 0; k < 8; k++)
            {
                int i = k * 3 % 4;
                for (float t = 0f; t < 1f; t += Dt / 0.34f) { bells[i].transform.rotation = Quaternion.Euler(0f, 0f, 24f * Mathf.Sin(t * 12f) * (1f - t)); bells[i].color = Color.Lerp(new Color(1.8f, 1.5f, 1.1f), Color.white, t); yield return null; }
                Ring(at[i], 14, 5.4f, 44f);
                Sfx("hit_gold", 0.8f, 0.5f + 0.06f * k);
            }
            foreach (SpriteRenderer b in bells) StartCoroutine(Fade(b, 0.3f));
            yield return Wait(0.35f);
        }

        // ---------------------------------------------------------------- 阿尔法
        /// <summary>电网：先竖着拉几道，再横着拉几道，站在格子里。</summary>
        private IEnumerator Grid()
        {
            for (int k = 0; k < (_rage ? 3 : 2); k++)
            {
                bool flat = k % 2 == 1;
                float step = flat ? 4.4f : 5.0f, off = Random.Range(0f, step), lo = flat ? _in.yMin : _in.xMin, hi = flat ? _in.yMax : _in.xMax;
                for (float v = lo + off * 0.8f + 0.4f; v < hi; v += step)
                {
                    (Vector2 a, Vector2 b) = Across(flat ? new Vector2(Mid.x, v) : new Vector2(v, Mid.y), flat ? Vector2.right : Vector2.up);
                    Piece(Beam(a, b, 0.7f, 0.85f, "hit_volt", 0.9f));
                }
                yield return Wait(0.95f);
            }
            yield return AllDone();
        }

        /// <summary>磁轨炮：三发，每发都是先瞄后打，线一停就要躲。</summary>
        private IEnumerator Railgun()
        {
            Hold = true;
            for (int k = 0; k < (_rage ? 5 : 3); k++)
            {
                Vector2 d = (Hero - Me).normalized;
                SpriteRenderer dot = Put("t_ring", Hero, OmenOrder, 0.35f);
                for (float t = 0f; t < 0.34f; t += Dt) { d = (Hero - Me).normalized; dot.transform.position = Hero; dot.transform.Rotate(0f, 0f, 300f * Dt); yield return null; }
                Kill(dot);
                yield return Beam(Me, Across(Me, d).b, 0.9f, 0.32f, "hit_volt", 0.6f);
                Swing(d);
            }
            Hold = false;
        }

        /// <summary>两极：六条道，一条往右一条往左，弹流不停，挑缝过。</summary>
        private IEnumerator Lanes()
        {
            const int lanes = 7;
            float h = _in.height / lanes;
            var clock = new float[lanes];
            for (int i = 0; i < lanes; i++) { clock[i] = Random.Range(0.6f, 1.1f); float y = _in.yMin + h * (i + 0.5f); StartCoroutine(OmenLine(new Vector2(_in.xMin, y), new Vector2(_in.xMax, y), 0.3f, 0.6f)); }
            for (float t = 0f; t < 5f; t += Dt)
            {
                for (int i = 0; i < lanes; i++)
                {
                    clock[i] -= Dt;
                    if (clock[i] > 0f) continue;
                    clock[i] = 0.72f;
                    float dir = i % 2 == 0 ? 1f : -1f;
                    Shoot(new Vector2(dir > 0f ? _in.xMin + 0.3f : _in.xMax - 0.3f, _in.yMin + h * (i + 0.5f)), Vector2.right * dir, 6.8f, 1.2f, 5f);
                }
                yield return null;
            }
        }

        // ---------------------------------------------------------------- 欧米伽
        /// <summary>流星：从一角斜着落下来，稀稀密密。</summary>
        private IEnumerator Meteors()
        {
            float side = Random.value < 0.5f ? 1f : -1f;
            Vector2 d = new Vector2(side, -1.15f).normalized;
            int n = _rage ? 44 : 30;
            for (int i = 0; i < n; i++)
            {
                Vector2 at = Random.value < 0.68f ? new Vector2(Random.Range(_in.xMin, _in.xMax), _in.yMax - 0.3f) : new Vector2(side > 0f ? _in.xMin + 0.3f : _in.xMax - 0.3f, Random.Range(Mid.y, _in.yMax));
                Shoot(at, d, Random.Range(6f, 8f), Random.Range(0.9f, 1.4f));
                if (i % 4 == 0) Sfx("hit_star", 0.3f, 1.2f);
                yield return Wait(0.085f);
            }
        }

        /// <summary>星座：点几颗星，再用光把它们连起来。</summary>
        private IEnumerator Constellation()
        {
            int n = _rage ? 8 : 6;
            var pts = new List<Vector2>();
            var stars = new List<SpriteRenderer>();
            for (int i = 0; i < n; i++)
            {
                Vector2 p = Inside(i % 2 == 0 ? Hero + Random.insideUnitCircle.normalized * Random.Range(2f, 5f) : Mid + new Vector2(Random.Range(-11f, 11f), Random.Range(-7f, 7f)), 0.8f);
                pts.Add(p);
                stars.Add(Put("t_ring", p, OmenOrder + 1, 0.28f));
                Sfx("hit_star", 0.45f, 0.9f + 0.1f * i);
                yield return Wait(0.11f);
            }
            for (int i = 0; i + 1 < n; i++) { Piece(Beam(pts[i], pts[i + 1], 0.75f, 0.7f, "hit_star", 0.7f)); yield return Wait(0.13f); }
            yield return AllDone();
            foreach (Vector2 p in pts) for (int k = 0; k < 4; k++) Shoot(p, Dir(45f + k * 90f), 4.4f, 0.85f, 1.8f);
            foreach (SpriteRenderer s in stars) Kill(s);
        }

        /// <summary>行星：三颗大弹绕着它转圈，圈越转越大，边转边甩小弹。</summary>
        private IEnumerator Planets()
        {
            var ring = new List<ProjectileManager.ActiveBullet>();
            for (int i = 0; i < 3; i++) ring.Add(Hand(Me, Dir(120f * i), 0f, 2.4f, 8f));
            float spin = Random.Range(0f, 360f), clock = 0.4f;
            for (float t = 0f; t < 4.6f; t += Dt)
            {
                spin += 95f * Dt;
                Circle(ring, spin, 1.4f + 1.1f * t);
                clock -= Dt;
                if (clock <= 0f)
                {
                    clock = 0.3f;
                    foreach (var b in ring) if (Alive(b)) Shoot(b.Pos, b.Dir, 4.8f, 0.9f, 3f);
                    Sfx("hit_void", 0.3f, 1.2f);
                }
                yield return null;
            }
            foreach (var b in ring) if (Alive(b)) { b.Speed = 7f; }
        }

        // ---------------------------------------------------------------- 孢皇摩罗
        /// <summary>孢子云：一大团孢子慢慢飘过来，不快，但一直跟着。</summary>
        private IEnumerator SporeCloud()
        {
            int n = _rage ? 18 : 12;
            for (int i = 0; i < n; i++) Shoot(Me + Random.insideUnitCircle, Dir(360f / n * i + Random.Range(-10f, 10f)), Random.Range(2.4f, 3.8f), Random.Range(0.8f, 1.2f), 4.2f, i % 2 == 0);
            Sfx("hit_spore", 0.9f, 0.7f);
            yield return Wait(0.6f);
        }

        /// <summary>菌丝：三条菌丝贴着地爬过来，爬过的地方不能踩。</summary>
        private IEnumerator Mycelium()
        {
            float aim = AimAt(Me);
            for (int k = -1; k <= 1; k++) Piece(Root(aim + k * 32f));
            Sfx("hit_spore", 0.8f, 0.5f);
            yield return AllDone();
        }

        private IEnumerator Root(float ang)
        {
            Vector2 p = Me + Dir(ang) * 1.2f;
            for (int i = 0; i < (_rage ? 12 : 9); i++)
            {
                ang = Mathf.MoveTowardsAngle(ang, AimAt(p), 13f) + Random.Range(-9f, 9f);
                p += Dir(ang) * 1.35f;
                if (p != Inside(p, 0.4f)) yield break;
                StartCoroutine(Sprout(p));
                yield return Wait(0.12f);
            }
        }

        private IEnumerator Sprout(Vector2 p)
        {
            _live++;
            yield return Omen(p, 0.8f, 0.6f);
            Strike(InCircle(p, 0.75f));
            ParticleField.Sparks(p, Vector2.up, 6, 70f, 4f, _b.Definition.SecondaryColor, 0.07f, 0.3f);
            SpriteRenderer s = Put(ShotArt.Get("u_shroom")[1], p + Vector2.up * 0.2f, SortingOrders.ActorBase - 9, 0.34f);
            for (float t = 0f; t < 1f; t += Dt / 0.12f) { s.transform.localScale = Vector3.one * (0.34f * t); yield return null; }
            ProjectileManager.Instance?.SpawnHazardZone(p, 0.7f, 2.4f, 1f, PayloadEffect.None, _b.Definition.PrimaryColor, false);
            _live--;
            yield return Wait(2.2f);
            yield return Fade(s, 0.3f);
        }

        /// <summary>聚众：叫两个信徒来；已经有人在场，就改放孢子。</summary>
        private IEnumerator Congregation()
        {
            Swing(Vector2.up);
            Sfx("boss_roar", 0.6f, 1.2f);
            VfxManager.Instance?.SpawnShockwave(Me, 0.4f, 3.4f, _b.Definition.SecondaryColor, 0.4f, 0.14f);
            yield return Wait(0.35f);
            if (!_b.CallHelpers()) yield return SporeCloud();
        }

        // ---------------------------------------------------------------- 铁厨饕叔
        /// <summary>滚刀：几圈刀片边转边朝你滚过来。</summary>
        private IEnumerator RollingBlades()
        {
            for (int k = 0; k < (_rage ? 4 : 3); k++)
            {
                Piece(Wheel((Hero - Me).normalized, 8));
                Swing((Hero - Me).normalized);
                Sfx("hit_saw", 0.7f, 0.8f);
                yield return Wait(0.75f);
            }
            yield return AllDone();
        }

        private IEnumerator Wheel(Vector2 way, int n)
        {
            Vector2 c = Me;
            var all = new List<ProjectileManager.ActiveBullet>();
            for (int i = 0; i < n; i++) all.Add(Hand(c, way, 0f, 1f, 4f));
            float spin = 0f;
            for (float t = 0f; t < 3.4f; t += Dt)
            {
                c += way * (5.2f * Dt);
                spin += 250f * Dt;
                bool any = false;
                for (int i = 0; i < n; i++)
                {
                    if (!Alive(all[i])) continue;
                    any = true;
                    Vector2 d = Dir(360f / n * i + spin);
                    all[i].Pos = c + d * Mathf.Min(1.5f, 0.3f + t * 3f);
                    all[i].Dir = d;
                }
                if (!any || c != Inside(c, -1.5f)) break;
                yield return null;
            }
            foreach (var b in all) if (b != null) b.MaxLife = Mathf.Min(b.MaxLife, b.Age + 0.05f);
        }

        /// <summary>爆炒：一锅料颠上天，在空中顿一下，再一起朝你落。</summary>
        private IEnumerator StirFry()
        {
            for (int k = 0; k < (_rage ? 3 : 2); k++)
            {
                var all = new List<ProjectileManager.ActiveBullet>();
                Swing(Vector2.up);
                Sfx("hit_leaf", 0.8f, 0.7f);
                for (int i = 0; i < 14; i++) all.Add(Hand(Me, Dir(Random.Range(0f, 360f)), Random.Range(4f, 9f), Random.Range(0.85f, 1.3f)));
                for (float t = 0f; t < 0.7f; t += Dt) { foreach (var b in all) if (b != null) b.Speed = Mathf.MoveTowards(b.Speed, 0f, 11f * Dt); yield return null; }
                yield return Wait(0.2f);
                foreach (var b in all) if (Alive(b)) { b.Dir = ((Vector2)(Hero + Random.insideUnitCircle * 1.6f) - b.Pos).normalized; b.Speed = Random.Range(6.4f, 8.4f); }
                Sfx("hit_ember", 0.7f, 0.8f);
                yield return Wait(0.35f);
            }
        }

        /// <summary>满汉全席：张嘴往里吸，桌上的菜跟着飞过来，吸完打一个饱嗝。</summary>
        private IEnumerator Banquet()
        {
            Hold = true;
            float clock = 0f;
            Sfx("echo_pulse", 0.8f, 0.45f);
            for (float t = 0f; t < 2.8f; t += Dt)
            {
                Vector2 d = Me - Hero;
                PlayerController.Instance?.ApplyExternalPush(d.normalized * (21f * Mathf.Clamp01(t / 0.5f) * Dt));
                clock -= Dt;
                if (clock <= 0f)
                {
                    clock = 0.12f;
                    Vector2 from = Me + Dir(Random.Range(0f, 360f)) * 11f;
                    from = Inside(from, 0.2f);
                    Vector2 way = Me - from;
                    if (way.magnitude > 3f && (from - Hero).magnitude > 2.4f) Shoot(from, way, 6.6f, 1.1f, (way.magnitude - 0.8f) / 6.6f);
                    ParticleField.Mote(from, way.normalized * 9f, new Color(1f, 0.85f, 0.6f, 0.8f), 0.08f, 0.5f);
                }
                yield return null;
            }
            Sfx("boss_roar", 0.9f, 1.3f);
            for (int k = 0; k < 2; k++) { Ring(Me, 26, 6.6f, 34f, 1.15f); yield return Wait(0.35f); }
            Hold = false;
        }

        // ---------------------------------------------------------------- 吉尔伽
        /// <summary>弹币：金币打在墙上会弹回来一次。</summary>
        private IEnumerator Coins()
        {
            float aim = AimAt(Me);
            int n = _rage ? 20 : 14;
            for (int i = 0; i < n; i++)
            {
                var b = Hand(Me, Dir(aim + (i % 2 == 0 ? 1f : -1f) * (14f + i * 7.5f)), 8f, 1.15f, 5f);
                if (b != null) b.BounceLeft = 1;
                Sfx("coin", 0.35f, 0.9f + 0.02f * i);
                yield return Wait(0.085f);
            }
        }

        /// <summary>炸药管：一根引线从它脚下烧到你脚下，一路炸过去。</summary>
        private IEnumerator Pipeline()
        {
            for (int k = 0; k < 3; k++)
            {
                Vector2 d = (Hero - Me).normalized, from = Me;
                for (int i = 1; i <= 7; i++)
                {
                    Vector2 p = from + d * (i * 2.1f);
                    if (p != Inside(p, 0.3f)) break;
                    Piece(Blast(p));
                    yield return Wait(0.09f);
                }
                yield return Wait(0.45f);
            }
            yield return AllDone();
        }

        private IEnumerator Blast(Vector2 p)
        {
            yield return Omen(p, 1.25f, 0.75f);
            Boom(p, 1.25f, 0.06f, "explosion", 1.2f);
            for (int k = 0; k < 4; k++) Shoot(p, Dir(k * 90f), 4.6f, 0.85f, 1.4f);
        }

        // ---------------------------------------------------------------- 绯碑修罗
        /// <summary>判决：三道月牙刀气，又快又齐，从弯口里钻过去。</summary>
        private IEnumerator Verdict()
        {
            for (int k = 0; k < (_rage ? 5 : 3); k++)
            {
                float aim = AimAt(Me);
                Swing(Dir(aim));
                Sfx("hit_saw", 0.8f, 0.55f);
                for (int i = -5; i <= 5; i++)
                {
                    if (i == (k % 2 == 0 ? 2 : -2)) continue; // 每道留一个口
                    Shoot(Me + Dir(aim + i * 13f) * 1.5f, Dir(aim + i * 5.5f), 8.8f, 1.05f);
                }
                yield return Wait(0.58f);
            }
        }

        /// <summary>传唤：闪到你身边，一刀画圆。</summary>
        private IEnumerator Summons()
        {
            Hold = true;
            for (int k = 0; k < (_rage ? 4 : 2); k++)
            {
                Vector2 to = Inside(Hero + Random.insideUnitCircle.normalized * 1.1f, 1.3f);
                StartCoroutine(Omen(to, 2.3f, 0.72f));
                yield return Wait(0.5f);
                ParticleField.Sparks(Me, Vector2.up, 16, 180f, 7f, Crimson, 0.08f, 0.35f);
                transform.position = to;
                Sfx("dash_phase", 0.8f, 0.7f);
                yield return Wait(0.22f);
                Swing((Hero - to).normalized);
                Boom(to, 2.3f, 0.2f, "hit_saw", 0.6f);
                Ring(to, 12, 5.6f, 40f);
                yield return Wait(0.55f);
            }
            Hold = false;
        }

        /// <summary>十二罪：十二枚弹把你围在中间，留一个口，然后一起合拢。</summary>
        private IEnumerator Twelve()
        {
            for (int k = 0; k < 2; k++)
            {
                Vector2 c = Hero;
                int open = Random.Range(0, 14);
                var all = new List<ProjectileManager.ActiveBullet>();
                for (int i = 0; i < 14; i++)
                {
                    if (i == open || i == (open + 1) % 14) continue;
                    Vector2 d = Dir(360f / 14f * i);
                    all.Add(Hand(c + d * 5f, -d, 0f, 1.25f, 3.6f));
                    Sfx("hit_stone", 0.35f, 0.7f + 0.03f * i);
                    yield return Wait(0.035f);
                }
                yield return Wait(0.45f);
                foreach (var b in all) if (b != null) b.Speed = 4.8f;
                Sfx("hit_stone", 0.9f, 0.5f);
                yield return Wait(1.0f);
            }
        }

        // ---------------------------------------------------------------- 逆晷公爵
        /// <summary>定格：弹飞到一半停住，停一拍，再重新瞄着你飞。</summary>
        private IEnumerator Frozen()
        {
            for (int k = 0; k < (_rage ? 3 : 2); k++)
            {
                float aim = AimAt(Me);
                var all = new List<ProjectileManager.ActiveBullet>();
                for (int i = 0; i < 11; i++) all.Add(Hand(Me, Dir(aim + (i - 5) * 16f), 9f, 1.05f));
                Sfx("reload_ok", 0.8f, 0.7f);
                yield return Wait(0.36f);
                foreach (var b in all) if (b != null) b.Speed = 0f;
                Sfx("echo_pulse", 0.5f, 0.5f);
                yield return Wait(0.6f);
                foreach (var b in all) if (Alive(b)) { b.Dir = (Hero - b.Pos).normalized; b.Speed = 7.4f; }
                Sfx("dash_phase", 0.6f, 0.9f);
                yield return Wait(0.3f);
            }
        }

        /// <summary>倒放：一圈弹先出现在墙边，再往回收到它手里。</summary>
        private IEnumerator Rewind()
        {
            Hold = true;
            for (int k = 0; k < (_rage ? 3 : 2); k++)
            {
                Vector2 c = Me;
                float gate = Random.Range(0f, 360f);
                var all = new List<ProjectileManager.ActiveBullet>();
                for (int i = 0; i < 26; i++)
                {
                    float a = 360f / 26f * i;
                    if (Mathf.Abs(Mathf.DeltaAngle(a, gate)) < 24f || Mathf.Abs(Mathf.DeltaAngle(a, gate + 180f)) < 24f) continue;
                    Vector2 p = c + Dir(a) * 9.5f;
                    if ((p - Hero).magnitude < 1.8f) continue;
                    all.Add(Hand(p, -Dir(a), 0f, 1.05f, 6f));
                }
                Sfx("reload_ok", 0.8f, 0.5f);
                yield return Wait(0.6f);
                foreach (var b in all) if (b != null) { b.Speed = 6f; b.MaxLife = b.Age + 8.8f / 6f; }
                Sfx("echo_pulse", 0.6f, 0.8f);
                yield return Wait(0.95f);
            }
            Hold = false;
        }

        /// <summary>两根针：一圈快的一圈慢的交替放，快的会追上慢的。</summary>
        private IEnumerator TwoHands()
        {
            for (int k = 0; k < 6; k++)
            {
                bool quick = k % 2 == 1;
                float turn = k * 7f;
                int n = quick ? 12 : 20;
                float gate = AimAt(Me) + Random.Range(-45f, 45f);
                for (int i = 0; i < n; i++)
                {
                    float a = 360f / n * i + turn;
                    if (!quick && Mathf.Abs(Mathf.DeltaAngle(a, gate)) < 22f) continue;
                    Shoot(Me, Dir(a), quick ? 8.8f : 4.0f, quick ? 0.85f : 1.25f);
                }
                Sfx("reload_ok", 0.7f, quick ? 1.1f : 0.6f);
                yield return Wait(quick ? 0.62f : 0.42f);
            }
        }
    }
}
