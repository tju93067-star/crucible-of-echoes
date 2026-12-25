using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 每层一条只属于它的规则，敌我都受影响：蒸汽阀、水流、墨潭、震碑、鸣钟、转盘、孢子囊、磁柱、裂隙，终层两两混合。
    /// 只在普通战斗房和精英房出现；清房之后机关停下，不会在搜刮时伤人。
    /// </summary>
    public class FloorRule : MonoBehaviour
    {
        public enum Kind { Vent, Flow, Pool, Stele, Toll, Turn, Pod, Coil, Rift }

        private class Piece
        {
            public Kind K;
            public Vector2 At;
            public SpriteRenderer Sr, Over;
            public Sprite[] F, F2;
            public float Clock, Sign = 1f;
            public bool Hot, Bit;
        }

        private const float VentIdle = 3.1f, VentWarn = 0.9f, VentBlow = 0.9f, VentLoop = VentIdle + VentWarn + VentBlow;
        private const float TollEvery = 8f, TollHush = 0.7f, StelePower = 7f, PodGrow = 9f, CoilReach = 3.4f, TurnReach = 2.45f, TurnSpeed = 0.85f, FlowSpeed = 1.9f;
        private static readonly Color Amber = new Color(1f, 0.72f, 0.28f), Jade = new Color(0.54f, 1f, 0.88f);

        private readonly List<Piece> _all = new List<Piece>();
        private RoomController _room;
        private float _hush, _warpWait, _inkTick;

        public IEnumerable<Kind> Kinds { get { foreach (Piece p in _all) yield return p.K; } }

        /// <summary>主角现在所在房间的规则，没有就是空。</summary>
        public static FloorRule Now
        {
            get
            {
                GameManager gm = GameManager.Instance;
                RoomController r = gm != null && gm.IsInRun && DungeonGenerator.Instance != null ? DungeonGenerator.Instance.CurrentRoom : null;
                return r != null ? r.Rule : null;
            }
        }

        /// <summary>钟声里，所有子弹停在原地，也不伤人。</summary>
        public bool Hush => _hush > 0f;

        private bool Fighting => _room.DoorsLocked && !_room.Cleared;

        // ---------------------------------------------------------------- 摆放
        public static FloorRule Build(RoomController room, bool[,] solid)
        {
            var go = new GameObject("FloorRule");
            go.transform.SetParent(room.transform, false);
            FloorRule r = go.AddComponent<FloorRule>();
            r._room = room;
            int k = (int)room.Chamber;
            if (k < 9) r.Lay((Kind)k, solid);
            else
            {
                Kind[][] mixes = { new[] { Kind.Vent, Kind.Toll }, new[] { Kind.Coil, Kind.Vent }, new[] { Kind.Pod, Kind.Toll }, new[] { Kind.Stele, Kind.Vent }, new[] { Kind.Turn, Kind.Pod } };
                foreach (Kind m in mixes[Random.Range(0, mixes.Length)]) r.Lay(m, solid);
            }
            return r;
        }

        private void Lay(Kind k, bool[,] solid)
        {
            Vector2 mid = _room.WorldCenter;
            float flip = Random.value < 0.5f ? 1f : -1f, sx = (_room.WidthTiles - 2) / 17f, sy = (_room.HeightTiles - 2) / 11f;
            switch (k)
            {
                case Kind.Vent:
                    for (int i = 0; i < 6; i++)
                    {
                        var at = mid + new Vector2((i / 2 - 1) * 4.9f * sx, (i & 1) == 0 ? 2.4f * sy : -2.4f * sy) + new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(-0.3f, 0.3f));
                        Piece p = Add(k, at, "r_vent", SortingOrders.FloorDecal + 3);
                        p.Clock = (i / 2 + i) % 2 == 0 ? 0f : VentLoop * 0.5f; // 错开的一组，轮流喷
                        p.F2 = ShotArt.Get("r_steam");
                        p.Over = Glow("r_steam", at, SortingOrders.WallTop);
                        p.Over.enabled = false;
                    }
                    break;
                case Kind.Flow:
                    for (int row = 0; row < 2; row++)
                        for (int x = 1; x < _room.WidthTiles - 1; x++)
                        {
                            var at = _room.OriginBottomLeft + new Vector2(x + 0.5f, _room.HeightTiles / 2 + (row == 0 ? 4f : -3f));
                            Add(k, at, "r_flow", SortingOrders.FloorDecal + 2).Sign = row == 0 ? flip : -flip;
                            _all[_all.Count - 1].Sr.flipX = _all[_all.Count - 1].Sign < 0f;
                        }
                    break;
                case Kind.Pool:
                    for (int i = 0; i < 2; i++)
                    {
                        Piece p = Add(k, mid + new Vector2((i == 0 ? -4.2f : 4.2f) * sx, (i == 0 ? 1.9f : -1.9f) * sy * flip), "r_pool", SortingOrders.FloorDecal + 3);
                        p.Sr.flipX = i == 1;
                        p.Clock = i * 0.4f;
                    }
                    break;
                case Kind.Stele:
                    for (int i = 0; i < 2; i++) Post(k, i == 0 ? -5 : 5, (int)((i == 0 ? 1 : -1) * flip), "r_stele", solid).Clock = StelePower;
                    break;
                case Kind.Toll:
                    Piece t = Add(k, mid, "r_toll", SortingOrders.FloorDecal + 4);
                    t.Sr.sharedMaterial = Unlit(t.Sr);
                    t.Clock = TollEvery * 0.45f;
                    t.Over = Glow("u_bell", mid + Vector2.up * 1.2f, SortingOrders.WallTop + 1);
                    t.Over.enabled = false;
                    break;
                case Kind.Turn:
                    Piece g = Add(k, mid, "r_turn", SortingOrders.FloorDecal + 3);
                    g.Sign = flip;
                    g.Sr.flipX = flip < 0f;
                    g.Sr.transform.localScale = Vector3.one * (TurnReach / 3.02f);
                    break;
                case Kind.Pod:
                    for (int i = 0; i < 7; i++)
                    {
                        float a = (i * 360f / 7f + 18f * flip) * Mathf.Deg2Rad;
                        Piece p = Add(k, mid + new Vector2(Mathf.Cos(a) * 5.3f * sx, Mathf.Sin(a) * 3.0f * sy), "r_pod", SortingOrders.Prop - 1);
                        p.Clock = PodGrow;
                        p.Sr.flipX = (i & 1) == 0;
                        RoomDecor.Shadow(p.Sr.transform, p.At + Vector2.down * 0.55f, 0.95f);
                    }
                    break;
                case Kind.Coil:
                    for (int i = 0; i < 2; i++)
                    {
                        Piece p = Post(k, i == 0 ? -5 : 5, 0, "r_coil" + i, solid);
                        p.Sign = i == 0 ? 1f : -1f; // 蓝的吸，黄的推
                        p.Over = Glow("r_field", p.At, SortingOrders.FloorDecal + 4);
                        p.Over.color = i == 0 ? new Color(0.36f, 0.85f, 1f, 0.42f) : new Color(1f, 0.74f, 0.32f, 0.42f);
                        AtmosphereController.AddFire(p.Sr.transform, p.At + Vector2.up * 1.2f, p.Over.color, 3.2f, 0.7f);
                    }
                    break;
                default:
                    for (int i = 0; i < 2; i++)
                    {
                        Piece p = Add(k, mid + new Vector2((i == 0 ? -5.6f : 5.6f) * sx, (i == 0 ? 2.1f : -2.1f) * sy * flip), "r_rift" + i, SortingOrders.Prop - 1);
                        p.Sr.sharedMaterial = Unlit(p.Sr);
                        p.Sr.transform.localScale = Vector3.one * 0.86f;
                        AtmosphereController.AddFire(p.Sr.transform, p.At, i == 0 ? new Color(0.45f, 0.9f, 1f) : new Color(0.7f, 0.5f, 1f), 3.4f, 0.8f);
                    }
                    break;
            }
        }

        private Piece Add(Kind k, Vector2 at, string key, int order)
        {
            var go = new GameObject(key);
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var p = new Piece { K = k, At = at, F = ShotArt.Get(key), Sr = go.AddComponent<SpriteRenderer>() };
            p.Sr.sprite = p.F[0];
            p.Sr.sortingOrder = order;
            _all.Add(p);
            return p;
        }

        /// <summary>立着的机关占一格，挡人也挡子弹。</summary>
        private Piece Post(Kind k, int dx, int dy, string key, bool[,] solid)
        {
            int gx = _room.WidthTiles / 2 + dx, gy = _room.HeightTiles / 2 + dy;
            solid[gx, gy] = true;
            Vector2 cell = _room.OriginBottomLeft + new Vector2(gx + 0.5f, gy + 0.5f);
            Piece p = Add(k, cell, key, SortingOrders.Prop - 1);
            p.Sr.transform.position = cell + Vector2.up * (p.F[0].bounds.extents.y - 0.5f);
            RoomDecor.Shadow(p.Sr.transform, cell + Vector2.down * 0.45f, 1.35f);
            return p;
        }

        private static Material Unlit(SpriteRenderer sr) => AtmosphereController.Instance != null ? AtmosphereController.Instance.UnlitSprite : sr.sharedMaterial;

        private SpriteRenderer Glow(string key, Vector2 at, int order)
        {
            var go = new GameObject(key);
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ShotArt.Get(key)[0];
            sr.sortingOrder = order;
            sr.sharedMaterial = Unlit(sr);
            return sr;
        }

        /// <summary>摆柱子、桌子、罐子时绕开机关。</summary>
        public bool Occupies(Vector2 at, float gap)
        {
            foreach (Piece p in _all)
            {
                Vector2 d = at - p.At;
                switch (p.K)
                {
                    case Kind.Flow: if (Mathf.Abs(d.x) < 0.6f && Mathf.Abs(d.y) < 1f + gap * 0.5f) return true; break;
                    case Kind.Pool: if (InPool(p, at, gap)) return true; break;
                    case Kind.Turn: if (d.magnitude < TurnReach + gap) return true; break;
                    case Kind.Toll: break;
                    default: if (d.magnitude < 0.8f + gap) return true; break;
                }
            }
            return false;
        }

        /// <summary>这张房型的破洞或外墙会不会压到机关。</summary>
        public bool Clash(char[,] plan, Vector2 inner)
        {
            for (int x = 0; x < plan.GetLength(0); x++)
                for (int y = 0; y < plan.GetLength(1); y++)
                {
                    char c = plan[x, y];
                    if (c != 'o' && c != ' ') continue;
                    Vector2 at = inner + new Vector2(x + 0.5f, y + 0.5f);
                    foreach (Piece p in _all)
                    {
                        if (p.K == Kind.Toll && (at - p.At).magnitude < 4.1f) return true;
                        if (p.K == Kind.Flow && c == ' ') continue; // 水流到墙边就断
                        if (p.K == Kind.Rift && (at - p.At - Vector2.down * 0.9f).magnitude < 0.8f) return true;
                    }
                    if (c == ' ' && OnFlow(at)) continue;
                    if (Occupies(at, 0.3f)) return true;
                }
            return false;
        }

        private bool OnFlow(Vector2 at)
        {
            foreach (Piece p in _all) if (p.K == Kind.Flow && Mathf.Abs(p.At.x - at.x) < 0.6f && Mathf.Abs(p.At.y - at.y) < 1.2f) return true;
            return false;
        }

        /// <summary>切掉落在房间外面的水流。</summary>
        public void Trim(System.Func<Vector2, bool> open)
        {
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                Piece p = _all[i];
                if (p.K != Kind.Flow || (open(p.At + Vector2.up * 0.5f) && open(p.At + Vector2.down * 0.5f))) continue;
                Destroy(p.Sr.gameObject);
                _all.RemoveAt(i);
            }
        }

        // ---------------------------------------------------------------- 对人的影响
        private static bool InPool(Piece p, Vector2 at, float grow = 0f)
        {
            Vector2 d = at - p.At;
            return d.x * d.x / ((1.65f + grow) * (1.65f + grow)) + d.y * d.y / ((1.05f + grow) * (1.05f + grow)) < 1f;
        }

        /// <summary>站在墨里走不快。</summary>
        public float Pace(Vector2 at)
        {
            foreach (Piece p in _all) if (p.K == Kind.Pool && InPool(p, at)) return 0.58f;
            return 1f;
        }

        /// <summary>水流和转盘带着人走，单位是每秒多少格。</summary>
        public Vector2 Carry(Vector2 at)
        {
            foreach (Piece p in _all)
            {
                Vector2 d = at - p.At;
                if (p.K == Kind.Flow && Mathf.Abs(d.x) <= 0.5f && Mathf.Abs(d.y) <= 0.95f) return new Vector2(p.Sign * FlowSpeed, 0f);
                if (p.K == Kind.Turn && d.sqrMagnitude < TurnReach * TurnReach) return new Vector2(-d.y, d.x) * (-p.Sign * TurnSpeed);
            }
            return Vector2.zero;
        }

        // ---------------------------------------------------------------- 对子弹的影响
        /// <summary>磁柱附近，敌我的子弹都会转弯；速度不变。</summary>
        public void Steer(Vector2 at, ref Vector2 dir, float dt)
        {
            foreach (Piece p in _all)
            {
                if (p.K != Kind.Coil) continue;
                Vector2 d = p.At - at;
                float far = d.magnitude;
                if (far > CoilReach || far < 0.2f) continue;
                Vector2 bent = dir + d / far * (p.Sign * 3.4f * (1f - far / CoilReach) * dt);
                if (bent.sqrMagnitude > 0.0001f) dir = bent.normalized;
            }
        }

        /// <summary>子弹钻进裂隙，从另一头按原方向出来。moved 是整体挪动的距离。</summary>
        public bool Warp(Vector2 at, Vector2 dir, out Vector2 moved)
        {
            moved = Vector2.zero;
            for (int i = 0; i < _all.Count; i++)
            {
                if (_all[i].K != Kind.Rift) continue;
                Vector2 d = at - _all[i].At;
                if (d.x * d.x / 0.20f + d.y * d.y / 0.72f > 1f) continue;
                Piece other = OtherRift(i);
                moved = other.At + dir * 0.6f - at;
                Pulse(_all[i]);
                Pulse(other);
                return true;
            }
            return false;
        }

        private Piece OtherRift(int i) => _all[i > 0 && _all[i - 1].K == Kind.Rift ? i - 1 : i + 1];

        private static void Pulse(Piece p) => p.Clock = Mathf.Max(p.Clock, 0.16f);

        /// <summary>主角的子弹打在实心格上：如果是蓄满的碑，震开周围的敌弹。</summary>
        public void Struck(Vector2 at)
        {
            foreach (Piece p in _all)
            {
                if (p.K != Kind.Stele || p.Clock < StelePower || Mathf.Abs(at.x - p.At.x) > 0.62f || Mathf.Abs(at.y - p.At.y) > 0.62f) continue;
                p.Clock = 0f;
                ProjectileManager.Instance?.ClearEnemyProjectilesInRadius(p.At, 3.6f);
                ProjectileManager.Instance?.DamageEnemiesInRadius(p.At, 3.6f, 16f * Might, PayloadEffect.None);
                VfxManager.Instance?.SpawnShockwave(p.At, 0.3f, 3.6f, Jade, 0.36f, 0.2f);
                ParticleField.Sparks(p.At, Vector2.up, 18, 180f, 7f, Jade, 0.07f, 0.4f);
                CameraRig2D.Instance?.AddShake(0.16f);
                ProceduralAudioManager.Instance?.PlaySfx("rule_stele", 0.9f);
            }
        }

        /// <summary>子弹或爆炸碰到熟了的孢子囊就炸开，附近的跟着炸。</summary>
        public void Hit(Vector2 at, float radius)
        {
            foreach (Piece p in _all)
                if (p.K == Kind.Pod && p.Clock >= PodGrow && (p.At - at).sqrMagnitude <= (radius + 0.55f) * (radius + 0.55f)) { Pop(p); break; }
        }

        private void Pop(Piece p)
        {
            p.Clock = 0f;
            var green = new Color(0.60f, 0.92f, 0.72f);
            ProjectileManager.Instance?.DamageEnemiesInRadius(p.At, 1.9f, 22f * Might, PayloadEffect.SporeInfect);
            ProjectileManager.Instance?.SpawnHazardZone(p.At, 1.7f, 3.4f, 4f * Might, PayloadEffect.SporeInfect, green, true);
            VfxManager.Instance?.SpawnShockwave(p.At, 0.2f, 1.9f, green, 0.28f, 0.16f);
            ParticleField.Chunks(p.At, Vector2.up, 12, 180f, 4f, green, new Color(0.16f, 0.42f, 0.42f), 0.12f, 0.35f, 1.4f, 3.2f);
            ProceduralAudioManager.Instance?.PlaySfx("rule_pod", 0.8f, Random.Range(0.92f, 1.1f));
            foreach (Piece q in _all) if (q.K == Kind.Pod && q != p && q.Clock >= PodGrow && (q.At - p.At).sqrMagnitude < 12f) q.Clock = PodGrow + 100f; // 过一拍再炸
        }

        /// <summary>怪越往下越结实，机关的力气跟着涨。</summary>
        private float Might => Balance.MobHp(_room.Chamber) / 2.2f * 1.5f;

        // ---------------------------------------------------------------- 每帧
        private void Update()
        {
            if (_room == null || Now != this || (GameManager.Instance != null && GameManager.Instance.IsPaused)) return;
            float dt = Time.deltaTime, t = Time.time;
            if (_hush > 0f) _hush -= dt;
            if (_warpWait > 0f) _warpWait -= dt;
            PlayerController hero = PlayerController.Instance;
            bool fight = Fighting;

            _inkTick -= dt;
            bool ink = _inkTick <= 0f;
            if (ink) _inkTick = 0.8f;
            for (int i = EnemyController.ActiveEnemies.Count - 1; i >= 0; i--)
            {
                EnemyController e = EnemyController.ActiveEnemies[i];
                if (e != null && e.Hidden) continue;
                if (e == null || e.IsDead) continue;
                Vector2 c = Carry(e.transform.position);
                if (c != Vector2.zero) e.Drift(c * dt);
                if (ink && Pace(e.transform.position) < 1f) e.Mark(PayloadEffect.InkBlind);
            }

            foreach (Piece p in _all)
            {
                switch (p.K)
                {
                    case Kind.Vent: Vent(p, dt, fight, hero); break;
                    case Kind.Flow: p.Sr.sprite = p.F[(int)(t * 9f) % p.F.Length]; break;
                    case Kind.Pool: p.Sr.sprite = p.F[(int)(t * 3f + p.Clock) % p.F.Length]; break;
                    case Kind.Stele:
                        bool was = p.Clock >= StelePower;
                        p.Clock += dt;
                        p.Sr.sprite = p.F[p.Clock >= StelePower ? 0 : p.Clock > StelePower * 0.6f ? 1 : 2];
                        if (!was && p.Clock >= StelePower) VfxManager.Instance?.SpawnShockwave(p.At, 0.9f, 0.4f, Jade, 0.3f, 0.08f);
                        break;
                    case Kind.Toll: Toll(p, dt, fight); break;
                    case Kind.Turn: p.Sr.transform.Rotate(0f, 0f, -p.Sign * TurnSpeed * Mathf.Rad2Deg * dt); break;
                    case Kind.Pod:
                        if (p.Clock >= PodGrow + 100f) { p.Clock += dt; if (p.Clock > PodGrow + 100.13f) { Pop(p); return; } break; }
                        p.Clock = Mathf.Min(PodGrow, p.Clock + dt);
                        p.Sr.sprite = p.F[p.Clock >= PodGrow ? 2 : p.Clock > PodGrow * 0.5f ? 1 : 0];
                        float breathe = p.Clock >= PodGrow ? 1f + 0.045f * Mathf.Sin(t * 3.4f + p.At.x) : 1f;
                        p.Sr.transform.localScale = new Vector3(2f - breathe, breathe, 1f);
                        break;
                    case Kind.Coil:
                        p.Sr.sprite = p.F[(int)(t * 7f) % p.F.Length];
                        p.Over.transform.Rotate(0f, 0f, p.Sign * 38f * dt);
                        p.Over.transform.localScale = Vector3.one * (p.Sign > 0f ? 1f - 0.06f * Mathf.Repeat(t * 0.8f, 1f) : 0.94f + 0.06f * Mathf.Repeat(t * 0.8f, 1f));
                        break;
                    case Kind.Rift:
                        p.Sr.sprite = p.F[(int)(t * 7f) % p.F.Length];
                        p.Clock = Mathf.Max(0f, p.Clock - dt);
                        p.Sr.transform.localScale = Vector3.one * (0.86f + p.Clock * 1.1f + 0.02f * Mathf.Sin(t * 4f));
                        break;
                }
            }
            if (hero != null && _warpWait <= 0f) Step(hero);
        }

        private void Vent(Piece p, float dt, bool fight, PlayerController hero)
        {
            if (!fight && p.Clock < VentIdle) { p.Over.enabled = false; p.Sr.sprite = p.F[0]; return; }
            float before = p.Clock;
            p.Clock += dt;
            bool warn = p.Clock >= VentIdle, blow = p.Clock >= VentIdle + VentWarn;
            p.Sr.sprite = p.F[warn && (blow || (int)(p.Clock * 14f) % 2 == 0) ? 1 : 0];
            if (warn && !blow && Random.value < dt * 26f) ParticleField.Dust(p.At + Random.insideUnitCircle * 0.4f, Vector2.up, 1, 24f, 1.6f, new Color(1f, 0.92f, 0.8f, 0.8f), 0.12f);
            if (blow && before < VentIdle + VentWarn)
            {
                p.Hot = p.Bit = false;
                ProceduralAudioManager.Instance?.PlaySfx("rule_steam", 0.5f, Random.Range(0.94f, 1.08f));
                VfxManager.Instance?.SpawnShockwave(p.At, 0.3f, 1.1f, Amber, 0.22f, 0.12f);
            }
            p.Over.enabled = blow;
            if (blow)
            {
                float u = (p.Clock - VentIdle - VentWarn) / VentBlow, up = Mathf.Clamp01(u * 7f) * Mathf.Clamp01((1f - u) * 4f);
                p.Over.sprite = p.F2[(int)(p.Clock * 14f) % p.F2.Length];
                p.Over.transform.localScale = new Vector3(0.8f + 0.2f * up, Mathf.Max(0.05f, up), 1f);
                p.Over.transform.position = p.At + Vector2.up * (1.18f * up);
                p.Over.color = new Color(1f, 1f, 1f, 0.9f * Mathf.Clamp01(up * 1.5f));
                if (!p.Hot && u > 0.05f) { p.Hot = true; ProjectileManager.Instance?.DamageEnemiesInRadius(p.At, 1.0f, 26f * Might, PayloadEffect.IgniteBurn); }
                if (!p.Bit && u < 0.8f && hero != null && !hero.IsInvulnerable && ((Vector2)hero.transform.position + Vector2.down * 0.3f - p.At).sqrMagnitude < 0.62f * 0.62f) { p.Bit = true; hero.TakeHazardTouch("蒸汽阀"); }
            }
            if (p.Clock >= VentLoop) p.Clock -= VentLoop;
        }

        private void Toll(Piece p, float dt, bool fight)
        {
            if (fight || p.Clock > TollEvery) p.Clock += dt;
            float left = TollEvery - p.Clock, near = Mathf.Clamp01(1f - left / 1.6f);
            if (left > 0f)
            {
                p.Sr.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.16f, 0.85f, near));
                p.Sr.transform.localScale = Vector3.one * Mathf.Lerp(1.18f, 0.92f, near * near);
                p.Sr.transform.Rotate(0f, 0f, (6f + 60f * near) * dt);
                return;
            }
            if (!p.Over.enabled)
            {
                p.Over.enabled = true;
                _hush = TollHush;
                VfxManager.Instance?.SpawnShockwave(p.At, 0.5f, 9f, new Color(1f, 0.82f, 0.36f), 0.6f, 0.26f);
                CameraRig2D.Instance?.AddShake(0.14f);
                ProceduralAudioManager.Instance?.PlaySfx("rule_toll", 1f);
            }
            float u = -left / 0.9f;
            p.Over.transform.localScale = Vector3.one * (1.0f + 0.35f * u);
            p.Over.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(u * 14f) * 11f * (1f - u));
            p.Over.color = new Color(1f, 1f, 1f, 0.72f * Mathf.Clamp01(1f - u));
            p.Sr.color = new Color(1f, 1f, 1f, Mathf.Lerp(1f, 0.16f, u));
            if (u >= 1f) { p.Over.enabled = false; p.Clock = 0f; }
        }

        /// <summary>主角走进裂隙，从另一头出来；走开一步之后才能再进。</summary>
        private void Step(PlayerController hero)
        {
            for (int i = 0; i < _all.Count; i++)
            {
                if (_all[i].K != Kind.Rift) continue;
                Vector2 d = (Vector2)hero.transform.position - _all[i].At;
                if (d.x * d.x / 0.16f + d.y * d.y / 0.5f > 1f) continue;
                Piece other = OtherRift(i);
                Vector2 to = other.At + Vector2.down * 0.9f;
                ParticleField.Sparks(hero.transform.position, Vector2.up, 14, 180f, 6f, new Color(0.6f, 0.9f, 1f), 0.07f, 0.35f);
                hero.transform.position = to;
                ParticleField.Sparks(to, Vector2.up, 18, 180f, 7f, new Color(0.78f, 0.62f, 1f), 0.07f, 0.4f);
                VfxManager.Instance?.SpawnShockwave(to, 0.2f, 1.5f, new Color(0.72f, 0.58f, 1f), 0.26f, 0.12f);
                ProceduralAudioManager.Instance?.PlaySfx("rule_rift", 0.8f);
                Pulse(_all[i]);
                Pulse(other);
                _warpWait = 1f;
                return;
            }
        }
    }
}
