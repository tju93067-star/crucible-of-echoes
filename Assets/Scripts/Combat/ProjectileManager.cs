using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 高性能2D弹幕物理与16弹道×16元素词缀管理器。
    /// 支持数千颗同屏2D弹幕、墙壁反弹、残影穿射一分为三、奇点黑洞牵引、连锁闪电、子母臼炮、回旋飞刃与环绕星刃。
    /// </summary>
    public class ProjectileManager : MonoBehaviour
    {
        public static ProjectileManager Instance { get; private set; }

        public class ActiveBullet
        {
            public GameObject Go;
            public SpriteRenderer Sr;
            public bool IsPlayer;
            public Vector2 Pos;
            public Vector2 Dir;
            public Vector2 OriginPos;
            public float Speed;
            public float Damage;
            public float Knockback;
            public float CritChance;
            public float Age;
            public float MaxLife;
            public float Radius;
            public int PierceLeft;
            public int BounceLeft;
            public bool Homing;
            public bool AlreadyRefracted;
            public FirePattern Pattern;
            public PayloadEffect Payload;
            public PayloadEffect SecondaryPayload;
            public Color BaseColor;
            public float HelixSign;
            public float OrbitAngle;
            public WeaponStyle Style;
            public Sprite[] Frames;
            public ShotTrails.Trail Trail;
            public ActiveBullet Mate;      // 同一轮的上一发，牵电用
            public float Height, Angle, Size, DropClock, Seed, BaseSpeed;
            public Vector2 Shown;          // 上一帧画在哪里，用来算朝向
            public bool Landed, Held;      // Held：钟声里停在半空
            public string From;            // 敌弹：谁打的
            public int FromBoss, FromMob;
            public bool Side;              // 合璧绝招带出来的，不再计数
            public bool Boom, Grazed;      // 炉印：打中会爆炸；已经擦过主角一次
            public float WarpAt = -9f;     // 上次钻过裂隙的时刻
            public readonly HashSet<Transform> HitTargets = new HashSet<Transform>();
        }

        public class HazardZone
        {
            public GameObject Go;
            public Vector2 Pos;
            public float Radius;
            public float RemainingLife;
            public float TickTimer;
            public float DamagePerTick;
            public PayloadEffect Effect;
            public bool IsPlayerOwned;
            public SpriteRenderer Sr;
            public Sprite[] Frames;
            public float Age;
        }

        /// <summary>地上那摊东西长什么样：敌人的一律洋红火，自己的看属性。</summary>
        private static string ZoneLook(PayloadEffect e, bool mine) => !mine ? "z_foefire" : e switch
        {
            PayloadEffect.TimeDilation => "z_time",
            PayloadEffect.IgniteBurn => "z_fire",
            PayloadEffect.InkBlind => "z_ink",
            PayloadEffect.SporeInfect => "z_spore",
            PayloadEffect.VoltShock => "z_volt",
            _ => "z_frost"
        };

        private readonly List<ActiveBullet> _bullets = new List<ActiveBullet>(512);
        private readonly Stack<GameObject> _pool = new Stack<GameObject>(256);
        private readonly List<HazardZone> _hazards = new List<HazardZone>(32);

        private float _foeTime = 1f;
        /// <summary>敌人的时间快慢：子弹时间会放慢，高难度会加快。</summary>
        public float EnemyBulletTimeScale { get => _foeTime * Difficulty.FoeSpeed; private set => _foeTime = value; }
        private float _bulletTimeTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void TriggerBulletTime(float duration, float enemyScale = 0.3f)
        {
            _bulletTimeTimer = Mathf.Max(_bulletTimeTimer, duration);
            EnemyBulletTimeScale = enemyScale;
        }

        public IReadOnlyList<ActiveBullet> AllBullets => _bullets;

        public void ClearAllProjectiles()
        {
            MobCue.ClearAll();
            for (int i = _bullets.Count - 1; i >= 0; i--)
                RecycleAt(i);
            for (int i = _hazards.Count - 1; i >= 0; i--)
            {
                if (_hazards[i].Go != null) Destroy(_hazards[i].Go);
                _hazards.RemoveAt(i);
            }
        }

        /// <summary>这一场打完了：还在飞的敌弹化成一点火星，不会赢了以后再挨一下。</summary>
        public void FizzleFoeShots()
        {
            for (int i = _bullets.Count - 1; i >= 0; i--)
            {
                if (i >= _bullets.Count || _bullets[i].IsPlayer) continue;
                ParticleField.Sparks(_bullets[i].Pos, _bullets[i].Dir, 3, 60f, 2.6f, new Color(0.86f, 0.80f, 0.88f), 0.06f, 0.3f);
                RecycleAt(i);
            }
        }

        public int ClearEnemyProjectilesInRadius(Vector2 center, float radius)
        {
            int count = 0;
            float r2 = radius * radius;
            for (int i = _bullets.Count - 1; i >= 0; i--)
            {
                if (!_bullets[i].IsPlayer && (_bullets[i].Pos - center).sqrMagnitude <= r2)
                {
                    RecycleAt(i);
                    count++;
                }
            }
            return count;
        }

        public int ConvertAllEnemyProjectilesToFriendlyShards(float shardDamage) =>
            ConvertEnemyProjectilesInRadius(Vector2.zero, float.PositiveInfinity, shardDamage);

        public int ConvertEnemyProjectilesInRadius(Vector2 center, float radius, float shardDamage)
        {
            int converted = 0;
            for (int i = _bullets.Count - 1; i >= 0; i--)
            {
                var b = _bullets[i];
                if (!b.IsPlayer && (b.Pos - center).sqrMagnitude <= radius * radius)
                {
                    b.IsPlayer = true;
                    b.Damage = shardDamage;
                    b.Speed = 19f;
                    b.Homing = true;
                    b.Pattern = FirePattern.HomingSwarm;
                    b.Payload = PayloadEffect.VoltShock;
                    b.BaseColor = new Color(0.45f, 0.96f, 1f);
                    b.Sr.color = Color.white;
                    b.Age = 0f;
                    Dress(b, WeaponStyle.Loose(PayloadEffect.VoltShock, FirePattern.HomingSwarm), 0, null, 1f);
                    b.MaxLife = 3.5f;
                    converted++;
                }
            }
            return converted;
        }

        public ActiveBullet SpawnPlayerProjectile(
            Vector2 pos, Vector2 dir, float speed, float damage,
            PayloadEffect payload, Color color, int pierce, int bounce,
            bool homing, FirePattern pattern, float knockback = 2.2f, float critChance = 0.08f,
            bool alreadyRefracted = false, float helixSign = 1f, PayloadEffect secondaryPayload = PayloadEffect.None,
            float sizeScale = 1f, WeaponStyle style = null, int index = 0, string shot = null)
        {
            GameObject go = ObtainGo();
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            style = style ?? WeaponStyle.Loose(payload, pattern);
            sr.color = Color.white;
            // 判定大小仍按弹道算，和弹丸画成什么样无关
            float visualScale = (pattern == FirePattern.GravitySingularity ? 1.75f : (pattern == FirePattern.HazardMine ? 1.3f : 0.95f)) * sizeScale;
            go.transform.position = pos;

            float maxLife = pattern switch
            {
                FirePattern.OrbitingBlades => 5.5f,
                FirePattern.HazardMine => 8.0f,
                FirePattern.GravitySingularity => 2.6f,
                FirePattern.BoomerangReturn => 2.2f,
                _ => 3.2f
            };

            var b = new ActiveBullet
            {
                Go = go,
                Sr = sr,
                IsPlayer = true,
                Pos = pos,
                OriginPos = pos,
                Dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right,
                Speed = pattern == FirePattern.HazardMine ? speed * 0.25f : speed,
                Damage = damage,
                Knockback = knockback,
                CritChance = critChance,
                Age = 0f,
                MaxLife = maxLife,
                Radius = 0.21f * visualScale,
                PierceLeft = pierce,
                BounceLeft = bounce,
                Homing = homing || pattern == FirePattern.HomingSwarm,
                AlreadyRefracted = alreadyRefracted,
                Pattern = pattern,
                Payload = payload,
                SecondaryPayload = secondaryPayload,
                BaseColor = color,
                HelixSign = helixSign,
                OrbitAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg
            };

            // 臼炮和陨石落地就炸
            if ((style.Fly == Flight.Lob || style.Fly == Flight.Fall) && pattern == FirePattern.ClusterMortar) b.MaxLife = style.Freq;
            b.BaseSpeed = b.Speed;
            Dress(b, style, index, shot, sizeScale);
            _bullets.Add(b);

            // 连锁闪电开火瞬间若附近有怪可直接拉一道即时电弧增强爽感
            if (pattern == FirePattern.ChainLightning)
                TriggerChainLightning(pos, damage * 0.75f, 3, color);

            return b;
        }

        public ActiveBullet SpawnEnemyProjectile(Vector2 pos, Vector2 dir, float speed, Color rimColor, float scale = 1.0f, float maxLife = 5.5f, bool homing = false, int look = 0)
        {
            if (Vows.On(Vow.Wind)) speed *= 1.2f;
            GameObject go = ObtainGo();
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            // 敌弹统一偏洋红，任何楼层配色下都能一眼和己方子弹区分
            rimColor = Color.Lerp(rimColor, new Color(1f, 0.16f, 0.40f), 0.78f);
            Sprite[] frames = ShotArt.Get("foe" + look);
            sr.sprite = frames[0];
            sr.color = Color.white;
            sr.flipY = false;
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * scale * 1.12f * Balance.FoeShotSize;
            sr.sortingOrder = SortingOrders.FoeShot;

            var b = new ActiveBullet
            {
                Go = go,
                Sr = sr,
                IsPlayer = false,
                From = RunMemory.FromName, FromBoss = RunMemory.FromBoss, FromMob = RunMemory.FromMob,
                Pos = pos,
                OriginPos = pos,
                Dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.down,
                Speed = speed,
                Damage = 1f,
                Age = 0f,
                MaxLife = maxLife,
                Radius = 0.22f * Balance.FoeShotSize * scale,
                Homing = homing,
                Pattern = FirePattern.SinglePrecision,
                BaseColor = rimColor,
                Frames = frames,
                Seed = Random.value * 4f,
                Angle = look == 3 || look == 4 || look == 5 ? 0f : Random.value * 360f
            };
            _bullets.Add(b);
            return b;
        }

        public void SpawnHazardZone(Vector2 pos, float radius, float duration, float tickDmg, PayloadEffect effect, Color color, bool playerOwned)
        {
            GameObject go = new GameObject("HazardPuddle");
            go.transform.SetParent(transform);
            go.transform.position = pos;
            go.transform.localScale = Vector3.zero;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            Sprite[] frames = ShotArt.Get(ZoneLook(effect, playerOwned));
            sr.sprite = frames[0];
            if (AtmosphereController.Instance != null) sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
            sr.color = new Color(1f, 1f, 1f, 0f);
            sr.sortingOrder = SortingOrders.Puddle;

            _hazards.Add(new HazardZone
            {
                Go = go,
                Pos = pos,
                Radius = radius,
                RemainingLife = duration,
                TickTimer = 0.1f,
                DamagePerTick = tickDmg,
                Effect = effect,
                IsPlayerOwned = playerOwned,
                Sr = sr,
                Frames = frames,
                Age = Random.value
            });
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsPaused) return;

            float dt = Time.deltaTime;
            _dropBudget = 18;
            if (_bulletTimeTimer > 0f)
            {
                _bulletTimeTimer -= dt;
                if (_bulletTimeTimer <= 0f) EnemyBulletTimeScale = 1f;
            }

            UpdateHazards(dt);
            UpdateProjectiles(dt);
        }

        private void UpdateHazards(float dt)
        {
            for (int i = _hazards.Count - 1; i >= 0; i--)
            {
                var h = _hazards[i];
                h.RemainingLife -= dt;
                h.Age += dt;
                if (h.Go != null)
                {
                    float grow = Mathf.MoveTowards(h.Go.transform.localScale.x, h.Radius * 0.9f, dt * h.Radius * 6f);
                    h.Go.transform.localScale = new Vector3(grow, grow, 1f);
                    h.Sr.sprite = h.Frames[(int)(h.Age * 7f) % h.Frames.Length];
                    h.Sr.color = new Color(1f, 1f, 1f, 0.72f * Mathf.Clamp01(h.RemainingLife * 2.5f) * (0.92f + 0.08f * Mathf.Sin(h.Age * 6f)));
                }
                if (h.RemainingLife <= 0f || h.Go == null)
                {
                    if (h.Go != null) Destroy(h.Go);
                    _hazards.RemoveAt(i);
                    continue;
                }
                h.TickTimer -= dt;
                if (h.TickTimer <= 0f)
                {
                    h.TickTimer = 0.4f;
                    if (h.IsPlayerOwned)
                    {
                        DamageEnemiesInRadius(h.Pos, h.Radius, h.DamagePerTick, h.Effect);
                    }
                    else if (PlayerController.Instance != null)
                    {
                        if (((Vector2)PlayerController.Instance.transform.position - h.Pos).sqrMagnitude <= h.Radius * h.Radius)
                            PlayerController.Instance.TakeHazardTouch("脚下的余火");
                    }
                }
            }
        }

        private void UpdateProjectiles(float dt)
        {
            PlayerController player = PlayerController.Instance;
            RoomController activeRoom = DungeonGenerator.Instance != null ? DungeonGenerator.Instance.CurrentRoom : null;

            FloorRule rule = FloorRule.Now;
            bool hush = rule != null && rule.Hush;

            for (int i = _bullets.Count - 1; i >= 0; i--)
            {
                // 命中、碎甲或残影引爆可能在本轮循环里移除其他子弹，下标随之失效
                if (i >= _bullets.Count) continue;
                ActiveBullet b = _bullets[i];
                if (b.Go == null)
                {
                    _bullets.RemoveAt(i);
                    continue;
                }

                if (hush != b.Held)
                {
                    b.Held = hush;
                    Color held = b.Sr.color;
                    held.a *= hush ? 0.45f : 1f / 0.45f;
                    b.Sr.color = held;
                }
                if (hush) continue;

                float stepDt = b.IsPlayer ? dt : dt * EnemyBulletTimeScale;
                b.Age += stepDt;
                if (b.Age >= b.MaxLife)
                {
                    if (b.IsPlayer && (b.Pattern == FirePattern.ClusterMortar || b.Pattern == FirePattern.GravitySingularity))
                        ExplodeClusterOrSingularity(b);
                    else if (b.IsPlayer) ShotBursts.Pop(b.Style.Hit, b.Shown, b.Style.HitScale * 0.5f);
                    Recycle(b);
                    continue;
                }

                // 特殊弹道运动学
                if (rule != null) rule.Steer(b.Pos, ref b.Dir, stepDt);
                Vector2 moveVec = ComputeVelocity(b, stepDt, player);
                if (b.Style != null) moveVec = Bend(b, moveVec);
                Vector2 nextPos = b.Pos + moveVec * stepDt;
                if (rule != null && Time.time - b.WarpAt > 0.4f && rule.Warp(nextPos, b.Dir, out Vector2 moved))
                {
                    b.WarpAt = Time.time;
                    nextPos += moved;
                    b.OriginPos += moved;
                    b.Shown += moved;
                    b.Pos = nextPos;
                    if (b.Trail != null) { ShotTrails.End(b.Trail); b.Trail = null; }
                }

                // 房间墙壁与掀翻石桌掩体碰撞
                if (activeRoom != null && (activeRoom.IsWallAtWorld(nextPos) || activeRoom.BlocksBulletByCover(nextPos, b.IsPlayer)))
                {
                    activeRoom.NotifyWallHit(nextPos, b.IsPlayer, b.Damage);
                    // 打在墙上也要有回应
                    ParticleField.Sparks(b.Pos, -b.Dir, 2, 62f, 4.5f, b.BaseColor, 0.05f, 0.18f);
                    if (b.IsPlayer) ParticleField.Chunks(b.Pos, -b.Dir, 2, 55f, 2f, new Color(0.46f, 0.42f, 0.46f), new Color(0.26f, 0.23f, 0.28f), 0.07f, 0.35f, 0.7f, 2.2f, false);
                    if (b.BounceLeft > 0)
                    {
                        b.BounceLeft--;
                        bool hitX = activeRoom.IsWallAtWorld(new Vector2(nextPos.x, b.Pos.y));
                        bool hitY = activeRoom.IsWallAtWorld(new Vector2(b.Pos.x, nextPos.y));
                        if (hitX) b.Dir.x = -b.Dir.x;
                        if (hitY) b.Dir.y = -b.Dir.y;
                        if (!hitX && !hitY) b.Dir = -b.Dir;
                        b.MaxLife = Mathf.Min(b.MaxLife, b.Age + (b.IsPlayer ? 0.8f : 2f)); // 弹过之后很快消失，不在场上乱窜
                        if (b.IsPlayer) b.Sr.color = new Color(1f, 1f, 1f, 0.6f);
                        if (b.Style != null) ShotBursts.Pop(b.Style.Hit, b.Pos, b.Style.HitScale * 0.6f);
                        if (b.IsPlayer && b.Payload == PayloadEffect.TimeDilation) SpawnHazardZone(b.Pos, 1.3f, 1.6f, b.Damage * 0.12f, PayloadEffect.TimeDilation, new Color(0.62f, 0.5f, 1f), true);
                        nextPos = b.Pos + b.Dir * 0.12f;
                    }
                    else
                    {
                        if (b.IsPlayer && b.Pattern == FirePattern.ClusterMortar)
                            ExplodeClusterOrSingularity(b);
                        else if (b.IsPlayer) Impact(b, b.Pos, 0.85f);
                        Recycle(b);
                        continue;
                    }
                }

                b.Pos = nextPos;
                if (b.Style != null) Pose(b, stepDt);
                else
                {
                    b.Angle += b.Frames.Length > 1 && (b.Angle != 0f) ? 150f * stepDt : 0f;
                    b.Sr.sprite = b.Frames[(int)((b.Age + b.Seed) * 10f) % b.Frames.Length];
                    b.Go.transform.SetPositionAndRotation(b.Pos, Quaternion.Euler(0f, 0f, b.Angle != 0f ? b.Angle : Mathf.Atan2(b.Dir.y, b.Dir.x) * Mathf.Rad2Deg));
                    b.Go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.Dir.y, b.Dir.x) * Mathf.Rad2Deg);
                }

                // 相位残影信标交互（独创核心机制！）
                if (EchoHusk.ActiveHusks.Count > 0)
                {
                    bool consumedByHusk = false;
                    for (int h = EchoHusk.ActiveHusks.Count - 1; h >= 0; h--)
                    {
                        EchoHusk husk = EchoHusk.ActiveHusks[h];
                        if (husk == null) continue;
                        float dist2 = (b.Pos - (Vector2)husk.transform.position).sqrMagnitude;
                        if (dist2 <= husk.Radius * husk.Radius)
                        {
                            if (!b.IsPlayer)
                            {
                                Recycle(b);
                                husk.AbsorbEnemyBullet();
                                consumedByHusk = true;
                                break;
                            }
                            else if (!b.AlreadyRefracted && (b.Payload == PayloadEffect.EchoRefract || b.SecondaryPayload == PayloadEffect.EchoRefract || EchoHusk.ActiveHusks.Count > 0))
                            {
                                // 玩家子弹射穿自己的残影信标：折影一分为三（主弹强化 + 左右各分裂1枚折光弹）！
                                b.AlreadyRefracted = true;
                                b.Damage *= 1.25f;
                                SpawnRefractedSideShots(b);
                                break;
                            }
                        }
                    }
                    if (consumedByHusk) continue;
                }

                // 奇点球持续牵引周围敌人
                if (b.IsPlayer && b.Pattern == FirePattern.GravitySingularity)
                {
                    PullEnemiesToward(b.Pos, 3.6f, 5.5f * stepDt);
                }

                // 命中判定
                if (b.IsPlayer)
                {
                    if (CheckPlayerBulletHits(b))
                    {
                        Recycle(b);
                        continue;
                    }
                }
                else if (player != null && !player.IsInvulnerable)
                {
                    // 伴生灵宠有几率替主人挡弹
                    if (player.TryBlockBulletWithFamiliar(b.Pos))
                    {
                        Recycle(b);
                        continue;
                    }

                    float hitR = b.Radius + 0.30f * Balance.HeroSize;
                    float gap2 = (b.Pos - (Vector2)player.transform.position).sqrMagnitude;
                    if (gap2 <= hitR * hitR)
                    {
                        Recycle(b);
                        if (b.From != null) RunMemory.Hurt(b.From, b.FromBoss, b.FromMob);
                        player.TakeDamage(1);
                    }
                    else if (!b.Grazed && Marks.Has(Mark.Graze) && gap2 <= (hitR + 0.5f) * (hitR + 0.5f))
                    {
                        b.Grazed = true;
                        Marks.Grazed(player, b.Pos);
                    }
                }
            }
        }

        private Vector2 ComputeVelocity(ActiveBullet b, float dt, PlayerController player)
        {
            switch (b.Pattern)
            {
                case FirePattern.OrbitingBlades:
                    if (player != null)
                    {
                        b.OrbitAngle += 280f * dt;
                        float rad = b.OrbitAngle * Mathf.Deg2Rad;
                        float orbitR = 1.85f + Mathf.Sin(b.Age * 3f) * 0.35f;
                        Vector2 target = (Vector2)player.transform.position + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * orbitR;
                        Vector2 delta = target - b.Pos;
                        b.Dir = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector2.right;
                        return delta / Mathf.Max(0.008f, dt);
                    }
                    return b.Dir * b.Speed;

                case FirePattern.BoomerangReturn:
                    float factor = 1f - (b.Age / (b.MaxLife * 0.48f));
                    if (factor < 0f && player != null)
                    {
                        Vector2 back = ((Vector2)player.transform.position - b.Pos).normalized;
                        b.Dir = Vector2.Lerp(b.Dir, back, dt * 9f).normalized;
                        return b.Dir * (b.Speed * Mathf.Min(1.35f, -factor));
                    }
                    return b.Dir * (b.Speed * Mathf.Max(0.15f, factor));

                case FirePattern.DoubleHelix:
                    Vector2 perp = new Vector2(-b.Dir.y, b.Dir.x);
                    float hz = b.Style != null && b.Style.HelixFreq > 0f ? b.Style.HelixFreq : 20f, amp = b.Style != null && b.Style.HelixAmp > 0f ? b.Style.HelixAmp : 7.5f;
                    float wave = Mathf.Cos(b.Age * hz) * amp * b.HelixSign;
                    return b.Dir * b.Speed + perp * wave;

                case FirePattern.HazardMine:
                    b.Speed = Mathf.Lerp(b.Speed, 0f, dt * 5f);
                    return b.Dir * b.Speed;

                default:
                    if (b.Homing)
                    {
                        if (b.IsPlayer)
                        {
                            Transform nearest = FindNearestTarget(b.Pos, 9.5f, b.HitTargets);
                            if (nearest != null)
                            {
                                Vector2 want = ((Vector2)nearest.position - b.Pos).normalized;
                                b.Dir = Vector2.Lerp(b.Dir, want, dt * 8.5f).normalized;
                            }
                        }
                        else if (player != null)
                        {
                            Vector2 want = ((Vector2)player.transform.position - b.Pos).normalized;
                            b.Dir = Vector2.Lerp(b.Dir, want, dt * 2.5f).normalized;
                        }
                    }
                    return b.Dir * b.Speed;
            }
        }

        // ------------------------------------------------------------------ 每把枪自己的样子
        /// <summary>给子弹穿上这把枪的弹丸、拖尾和飞法。</summary>
        private void Dress(ActiveBullet b, WeaponStyle st, int index, string shot, float size)
        {
            ShotTrails.End(b.Trail);
            b.Style = st;
            b.Frames = ShotArt.Get(shot ?? st.Shots[index % st.Shots.Length]);
            b.Size = st.Scale * size * Balance.ShotSize;
            b.Sr.sortingOrder = SortingOrders.Projectile;
            b.Seed = Random.value * 6.28f;
            b.Angle = Mathf.Atan2(b.Dir.y, b.Dir.x) * Mathf.Rad2Deg;
            b.Shown = b.Pos;
            b.Height = 0f;
            b.Landed = false;
            b.DropClock = Random.value;
            b.Sr.sprite = b.Frames[0];
            Color tailA = st.A, tailB = st.B;
            if (st.Alt != null && index % st.Shots.Length == 1) { tailA = new Color(0.95f, 1f, 1f); tailB = new Color(0.5f, 0.86f, 0.96f); }
            b.Trail = null;
            Pose(b, 0f);
            float busy = Mathf.InverseLerp(12f, 50f, _bullets.Count); // 场上子弹越密，拖尾越短越淡，别盖住敌人的子弹
            tailA.a *= Mathf.Lerp(0.55f, 0.28f, busy);
            tailB.a *= Mathf.Lerp(0.55f, 0.28f, busy);
            b.Sr.color = Color.white;
            b.Trail = ShotTrails.Begin(st.Tail, b.Shown, tailA, tailB, st.Width * Balance.ShotSize * Mathf.Min(1.6f, size), st.Life * Mathf.Lerp(0.75f, 0.35f, busy));
        }

        /// <summary>在弹道的基础上加上这把枪自己的飞行脾气。</summary>
        private static Vector2 Bend(ActiveBullet b, Vector2 v)
        {
            WeaponStyle st = b.Style;
            var side = new Vector2(-b.Dir.y, b.Dir.x);
            float t = b.Age;
            switch (st.Fly)
            {
                case Flight.Flutter: return v * (0.94f + 0.12f * Mathf.Sin(t * st.Freq * 0.5f + b.Seed)) + side * (Mathf.Cos(t * st.Freq) * st.Amp * b.HelixSign);
                case Flight.Zigzag: return v + side * ((((int)(t * st.Freq + 0.5f)) & 1) == 0 ? st.Amp : -st.Amp) * b.HelixSign;
                case Flight.Rocket: return v * Mathf.Lerp(0.38f, 1.55f, Mathf.Clamp01(t * 2.6f));
                case Flight.Puff: return v * Mathf.Lerp(1.2f, 0.62f, Mathf.Clamp01(t * 1.2f)) + side * (Mathf.Sin(t * 5f + b.Seed) * 0.8f);
                case Flight.Stutter: return v * (Mathf.Repeat(t * st.Freq, 1f) < 0.6f ? 1.55f : 0.16f);
                case Flight.Flap: return v + side * ((Mathf.PerlinNoise(t * st.Freq, b.Seed * 9f) - 0.5f) * 2f * st.Amp);
                case Flight.Skip: return b.Pattern == FirePattern.HazardMine ? v : v * (1f - 0.25f * Mathf.Cos(t / st.Freq * 6.28f));
            }
            return v;
        }

        /// <summary>摆好这一帧的图：高度、转动、大小、动画、拖尾和掉落的碎屑。</summary>
        private void Pose(ActiveBullet b, float dt)
        {
            WeaponStyle st = b.Style;
            float t = b.Age, size = b.Size * Mathf.Clamp01(0.55f + t * 9f);
            Vector2 off = Vector2.zero;
            b.Height = 0f;
            switch (st.Fly)
            {
                case Flight.Lob: { float u = Mathf.Repeat(t / st.Freq, 1f); b.Height = 4f * u * (1f - u) * st.Amp; size *= 1f + 0.22f * b.Height; break; }
                case Flight.Fall: { float u = Mathf.Clamp01(1f - t / st.Freq); b.Height = u * st.Amp; off.x = -Mathf.Sign(b.Dir.x) * u * st.Amp * 0.35f; break; }
                case Flight.Skip:
                {
                    float hops = t / st.Freq, u = Mathf.Repeat(hops, 1f), low = Mathf.Pow(0.55f, Mathf.Floor(hops));
                    b.Height = low < 0.12f ? 0f : 4f * u * (1f - u) * st.Amp * low;
                    break;
                }
                case Flight.Bob: off.y = Mathf.Sin(t * st.Freq + b.Seed) * st.Amp; break;
                case Flight.Puff: size *= 1f + Mathf.Min(1.1f, t * 1.7f) * st.Amp; break;
                case Flight.Swell: size *= 1f + Mathf.Min(1f, t * 1.4f) * st.Amp; break;
            }
            if (b.Pattern == FirePattern.HazardMine && t > b.MaxLife - 0.25f) size *= Mathf.Clamp01((b.MaxLife - t) * 4f);
            Vector2 at = b.Pos + off + Vector2.up * b.Height;
            if (b.Height > 0.05f || st.Fly == Flight.Skip || st.Fly == Flight.Lob) ShotTrails.Shadow(b.Pos - Vector2.up * 0.22f, b.Size * 0.34f * (1f - Mathf.Min(0.5f, b.Height * 0.12f)));

            // 朝向：会转的自己转，盘子铁砧正着摆，其余顺着眼睛看到的轨迹
            Vector2 way = dt > 0f ? at - b.Shown : b.Dir;
            if (st.Spin != 0f) b.Angle += st.Spin * dt * (b.Pattern == FirePattern.HazardMine ? Mathf.Clamp01(1f - t * 1.5f) : 1f);
            else if (st.Upright) b.Angle = b.Pattern == FirePattern.HazardMine || st.Fly == Flight.Bob ? Mathf.Sin(t * 9f + b.Seed) * 9f * Mathf.Clamp01(1.4f - t) : Mathf.Sin(t * 13f) * 6f;
            else if (way.sqrMagnitude > 1e-5f && !(b.Pattern == FirePattern.HazardMine && b.Speed < 0.6f)) b.Angle = Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg;
            b.Sr.flipY = st.Spin == 0f && !st.Upright && Mathf.Abs(Mathf.DeltaAngle(b.Angle, 0f)) > 90f;
            b.Sr.flipX = st.Upright && b.Dir.x < 0f && st.Shots[0] != "s29" && st.Shots[0] != "s3";
            if (b.Frames.Length > 1) b.Sr.sprite = b.Frames[(int)(t * st.Fps) % b.Frames.Length];

            Transform tr = b.Go.transform;
            tr.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, b.Angle));
            tr.localScale = new Vector3(size, size, 1f);
            b.Shown = at;
            ShotTrails.Push(b.Trail, at - (Vector2)(tr.right * (st.Spin == 0f && !st.Upright ? size * 0.22f : 0f)));
            if (st.Linked && b.Mate != null && b.Mate.Go != null && b.Mate.Go.activeSelf && (b.Mate.Shown - at).sqrMagnitude < 9f) ShotTrails.Link(b.Mate.Shown, at, st.A, 0.045f);

            if (dt <= 0f || st.Drop == Dropping.None || _dropBudget <= 0) return;
            b.DropClock += dt * st.Rate;
            if (b.DropClock < 1f) return;
            b.DropClock = Mathf.Repeat(b.DropClock, 1f);
            _dropBudget--;
            Shed(st.Drop, at, b.Dir, size);
        }

        private int _dropBudget;

        private static void Shed(Dropping kind, Vector2 at, Vector2 dir, float size)
        {
            Vector2 r = Random.insideUnitCircle;
            Vector2 p = at + r * (0.16f * size) - dir * (0.24f * size);
            switch (kind)
            {
                case Dropping.Ember: ParticleField.Mote(p, -dir * 1.4f + r + Vector2.up * 0.8f, Random.value < 0.4f ? new Color(1f, 0.92f, 0.6f) : new Color(1f, 0.5f, 0.14f), 0.075f, 0.34f); break;
                case Dropping.Smoke: ParticleField.Mote(p, r * 0.4f + Vector2.up * 0.5f, Color.Lerp(new Color(0.34f, 0.29f, 0.36f), new Color(0.58f, 0.53f, 0.58f), Random.value), 0.17f, 0.42f); break;
                case Dropping.Frost: ParticleField.Mote(p, r * 0.9f + Vector2.down * 0.3f, Random.value < 0.5f ? Color.white : new Color(0.56f, 0.88f, 1f), 0.075f, 0.44f); break;
                case Dropping.Ink: ParticleField.Chunks(p, -dir, 1, 60f, 1.2f, new Color(0.15f, 0.17f, 0.30f), new Color(0.30f, 0.36f, 0.62f), 0.10f, 0.25f, 0.8f, 1.2f, false); break;
                case Dropping.Spore: ParticleField.Mote(p, r * 0.9f + Vector2.up * 0.25f, Random.value < 0.3f ? new Color(0.72f, 0.56f, 0.98f) : new Color(0.76f, 0.96f, 0.46f), 0.085f, 0.62f); break;
                case Dropping.Star: ParticleField.Mote(p, -dir * 0.6f + r * 0.5f, Random.value < 0.5f ? new Color(1f, 0.93f, 0.66f) : new Color(0.86f, 0.78f, 1f), 0.09f, 0.34f); break;
                case Dropping.Bubble: ParticleField.Mote(p, r * 0.5f + Vector2.up * 1.1f, new Color(0.78f, 0.98f, 0.96f), 0.07f, 0.42f); break;
                case Dropping.Gold: ParticleField.Chunks(p, -dir, 1, 50f, 1.4f, new Color(1f, 0.92f, 0.6f), new Color(0.92f, 0.66f, 0.2f), 0.07f, 0.3f, 0.6f, 1.8f, false); break;
                case Dropping.Crumb: ParticleField.Chunks(p, -dir, 1, 60f, 1.6f, new Color(0.96f, 0.84f, 0.6f), new Color(0.62f, 0.38f, 0.2f), 0.075f, 0.3f, 0.6f, 1.6f, false); break;
                case Dropping.Leaf: ParticleField.Chunks(p, -dir, 1, 70f, 1.4f, new Color(0.56f, 0.86f, 0.36f), new Color(0.2f, 0.46f, 0.24f), 0.10f, 0.35f, 0.7f, 1.4f, false); break;
                case Dropping.Spark: ParticleField.Sparks(p, -dir, 1, 34f, 5f, new Color(1f, 0.74f, 0.3f), 0.05f, 0.16f); break;
                case Dropping.Volt: ParticleField.Sparks(p, r, 1, 40f, 4.5f, new Color(0.5f, 0.95f, 1f), 0.045f, 0.13f); break;
                case Dropping.Void: { Vector2 e = r.normalized * (0.55f + size * 0.45f); ParticleField.Mote(at + e, -e * 2.7f, Random.value < 0.35f ? new Color(0.94f, 0.89f, 1f) : new Color(0.6f, 0.45f, 0.94f), 0.085f, 0.36f); break; }
                case Dropping.Ghost: ParticleField.Mote(p, r * 0.3f + Vector2.up * 0.9f, new Color(0.78f, 0.7f, 0.96f), 0.10f, 0.42f); break;
                case Dropping.Steam: ParticleField.Mote(p, r * 0.5f + Vector2.up * 0.9f, Color.Lerp(Color.white, new Color(0.72f, 0.75f, 0.84f), Random.value), 0.14f, 0.34f); break;
            }
        }

        /// <summary>命中：这把枪自己的爆花，重武器再加一下震动。</summary>
        private void Impact(ActiveBullet b, Vector2 at, float k)
        {
            if (b.Style == null) return;
            ShotBursts.Pop(b.Style.Hit, at, b.Style.HitScale * k * Mathf.Clamp(b.Size / b.Style.Scale, 0.8f, 1.5f));
            ProceduralAudioManager.Instance?.PlayImpact(b.Style.Hit, 0.34f * k);
            if (b.Style.Thud > 0f && !b.Landed) { b.Landed = true; CameraRig2D.Instance?.AddShake(b.Style.Thud); }
        }

        private void SpawnRefractedSideShots(ActiveBullet src)
        {
            float baseAng = Mathf.Atan2(src.Dir.y, src.Dir.x) * Mathf.Rad2Deg;
            float[] offsets = { -16f, 16f };
            for (int k = 0; k < offsets.Length; k++)
            {
                float a = (baseAng + offsets[k]) * Mathf.Deg2Rad;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                SpawnPlayerProjectile(
                    src.Pos, d, src.Speed * 1.05f, src.Damage * 0.6f,
                    src.Payload, Color.Lerp(src.BaseColor, Color.cyan, 0.4f),
                    0, 0, src.Homing, FirePattern.SinglePrecision, src.Knockback * 0.5f, src.CritChance, true, 1f, PayloadEffect.None, 0.75f, src.Style.Child != null || src.Style.Fly == Flight.Lob || src.Style.Fly == Flight.Fall ? src.Style.Shard : src.Style, k);
            }
        }

        private bool CheckPlayerBulletHits(ActiveBullet b)
        {
            // 主城试武靶场草靶木人桩受击检测
            if (SanctuaryHubController.Instance != null && SanctuaryHubController.Instance.IsHubActive)
            {
                bool dummyCrit = Random.value < b.CritChance;
                float dummyDmg = dummyCrit ? b.Damage * 1.85f : b.Damage;
                if (SanctuaryHubController.Instance.CheckTrainingDummyHit(b.Pos, b.Radius, dummyDmg, dummyCrit, b.Dir))
                    return b.PierceLeft-- <= 0;
            }

            // 先检测可破坏陶罐/爆炸桶
            if (DungeonGenerator.Instance != null && DungeonGenerator.Instance.CurrentRoom != null)
            {
                DungeonGenerator.Instance.CurrentRoom.CheckDestructiblePropHit(b.Pos, b.Radius, b.Damage, b.HitTargets);
            }

            // 检测普通怪物
            for (int e = EnemyController.ActiveEnemies.Count - 1; e >= 0; e--)
            {
                EnemyController enemy = EnemyController.ActiveEnemies[e];
                if (enemy == null || enemy.IsDead || enemy.Hidden) continue;
                if (b.HitTargets.Contains(enemy.transform)) continue;

                float hitR = b.Radius + enemy.HitRadius;
                if ((b.Pos - (Vector2)enemy.transform.position).sqrMagnitude <= hitR * hitR)
                {
                    b.HitTargets.Add(enemy.transform);
                    bool crit = Random.value < b.CritChance;
                    float finalDmg = Marks.Hitting(b, enemy.transform.position, crit ? b.Damage * 1.85f : b.Damage, crit);
                    enemy.ApplyHit(finalDmg, b.Dir, b.Knockback, b.Payload, Marks.Tag(b.SecondaryPayload), crit);
                    Reticle.Hit(crit, enemy.IsDead);
                    OnPlayerBulletConnected(b, enemy.transform.position, crit);

                    if (b.PierceLeft > 0)
                    {
                        b.PierceLeft--;
                        return false;
                    }
                    return true;
                }
            }

            // 检测首领
            for (int k = BossController.ActiveBosses.Count - 1; k >= 0; k--)
            {
                BossController boss = BossController.ActiveBosses[k];
                if (boss == null || boss.IsDead) continue;
                if (b.HitTargets.Contains(boss.transform)) continue;

                if (boss.Finale != null && boss.Finale.HitLock(b.Pos, b.Radius, b.Damage))
                {
                    if (b.PierceLeft-- > 0) return false;
                    return true;
                }
                if (boss.Touched(b.Pos, b.Radius))
                {
                    b.HitTargets.Add(boss.transform);
                    bool crit = Random.value < b.CritChance;
                    float finalDmg = Marks.Hitting(b, boss.transform.position, crit ? b.Damage * 1.75f : b.Damage, crit);
                    boss.ApplyHit(finalDmg, Marks.Tag(b.Payload), crit);
                    Reticle.Hit(crit, boss.IsDead);
                    OnPlayerBulletConnected(b, boss.transform.position, crit);

                    if (b.PierceLeft > 0)
                    {
                        b.PierceLeft--;
                        return false;
                    }
                    return true;
                }
            }

            return false;
        }

        private void OnPlayerBulletConnected(ActiveBullet b, Vector3 hitPos, bool crit)
        {
            if (PlayerController.Instance != null)
                PlayerController.Instance.NotifyDamageDealt(b.Damage);
            Marks.Connected(b, hitPos);
            GunPairs.Hit(b, hitPos);
            Impact(b, Vector2.Lerp(b.Shown, hitPos, 0.35f), crit ? 1.25f : 1f);

            if (b.Pattern == FirePattern.ClusterMortar || b.Pattern == FirePattern.GravitySingularity || b.Pattern == FirePattern.HazardMine)
                ExplodeClusterOrSingularity(b);

            if (b.Payload == PayloadEffect.SplitOnHit || b.SecondaryPayload == PayloadEffect.SplitOnHit)
            {
                for (int k = 0; k < 4; k++)
                {
                    float a = (k * 90f + 45f) * Mathf.Deg2Rad;
                    SpawnPlayerProjectile(hitPos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 14f, b.Damage * 0.35f,
                        PayloadEffect.None, b.BaseColor, 0, 0, false, FirePattern.SinglePrecision, 1f, 0f, true, 1f, PayloadEffect.None, 1f, b.Style.Shard);
                }
            }

            if (crit && (b.Payload == PayloadEffect.CritChain || b.SecondaryPayload == PayloadEffect.CritChain))
                TriggerChainLightning(hitPos, b.Damage * 0.8f, 2, Color.yellow);

            if (b.Payload == PayloadEffect.VoltShock || b.SecondaryPayload == PayloadEffect.VoltShock)
                TriggerChainLightning(hitPos, b.Damage * 0.45f, 2, new Color(0.45f, 1f, 0.9f));

            if (b.Payload == PayloadEffect.TimeDilation)
                SpawnHazardZone(hitPos, 1.8f, 2.2f, b.Damage * 0.2f, PayloadEffect.TimeDilation, new Color(0.4f, 0.7f, 1f), true);
        }

        private void ExplodeClusterOrSingularity(ActiveBullet b)
        {
            if (VfxManager.Instance != null)
                VfxManager.Instance.SpawnShockwave(b.Pos, 0.2f, 2.4f, Color.Lerp(b.Style.A, b.Style.B, 0.4f), 0.24f, 0.10f);
            if (ProceduralAudioManager.Instance != null)
                ProceduralAudioManager.Instance.PlaySfx("explosion", 0.5f);

            ShotBursts.Pop(b.Style.Hit, b.Pos, Mathf.Max(1.5f, b.Style.HitScale), 0.055f);
            if (b.IsPlayer) FloorScars.Stain("soot", b.Pos, 2.3f, new Color(0.10f, 0.07f, 0.12f, 0.30f));
            CameraRig2D.Instance?.AddShake(Mathf.Max(0.06f, b.Style.Thud));
            for (int k = 0; k < 9; k++) Shed(b.Style.Drop, b.Pos + Random.insideUnitCircle * 0.8f, Random.insideUnitCircle, 1.4f);

            DamageEnemiesInRadius(b.Pos, 2.3f, b.Damage * 0.85f, b.Payload);

            if (b.Pattern == FirePattern.ClusterMortar && !b.AlreadyRefracted)
            {
                int n = b.Style.Children;
                for (int k = 0; k < n; k++)
                {
                    float ang = (k * 360f / n) * Mathf.Deg2Rad;
                    SpawnPlayerProjectile(b.Pos, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)), 12f, b.Damage * 2.4f / n,
                        b.Payload, b.BaseColor, 0, 0, false, FirePattern.SinglePrecision, 2f, 0.05f, true, 1f, PayloadEffect.None, 1f, b.Style.Shard);
                }
            }
        }

        public void TriggerChainLightning(Vector2 origin, float damage, int maxJumps, Color color)
        {
            Vector2 curr = origin;
            HashSet<Transform> visited = new HashSet<Transform>();
            for (int j = 0; j < maxJumps; j++)
            {
                Transform next = FindNearestTarget(curr, 5.5f, visited);
                if (next == null) break;
                visited.Add(next);

                if (VfxManager.Instance != null)
                    VfxManager.Instance.SpawnLightningArc(curr, next.position, color);

                EnemyController ec = next.GetComponent<EnemyController>();
                if (ec != null) ec.ApplyHit(damage, Vector2.zero, 0.5f, PayloadEffect.None, PayloadEffect.None, false);
                BossController bc = next.GetComponent<BossController>();
                if (bc != null) bc.ApplyHit(damage, PayloadEffect.None, false);

                curr = next.position;
            }
        }

        public void DamageEnemiesInRadius(Vector2 center, float radius, float damage, PayloadEffect effect)
        {
            float r2 = radius * radius;
            // 打死一只可能连着炸死别的，名单会变，所以先抄一份
            foreach (EnemyController e in EnemyController.ActiveEnemies.ToArray())
            {
                if (e != null && !e.IsDead && !e.Hidden && ((Vector2)e.transform.position - center).sqrMagnitude <= r2)
                    e.ApplyHit(damage, ((Vector2)e.transform.position - center).normalized, 3.5f, effect, PayloadEffect.None, false);
            }
            foreach (BossController b in BossController.ActiveBosses.ToArray())
            {
                if (b == null || b.IsDead) continue;
                b.Finale?.HitLock(center, radius, damage);
                if (b.Touched(center, radius - 1.05f))
                    b.ApplyHit(damage, effect, false);
            }
        }

        public static void PullEnemiesToward(Vector2 center, float radius, float pullStep)
        {
            float r2 = radius * radius;
            for (int i = 0; i < EnemyController.ActiveEnemies.Count; i++)
            {
                var e = EnemyController.ActiveEnemies[i];
                if (e == null || e.IsDead) continue;
                Vector2 diff = center - (Vector2)e.transform.position;
                if (diff.sqrMagnitude <= r2 && diff.sqrMagnitude > 0.04f)
                    e.Drift(diff.normalized * pullStep); // 碰到墙会停，不会被拽进墙里
            }
        }

        public static Transform FindNearestTarget(Vector2 from, float maxDist, HashSet<Transform> exclude = null)
        {
            float best = maxDist * maxDist;
            Transform bestTr = null;

            for (int i = 0; i < EnemyController.ActiveEnemies.Count; i++)
            {
                var e = EnemyController.ActiveEnemies[i];
                if (e == null || e.IsDead || e.Hidden) continue;
                if (exclude != null && exclude.Contains(e.transform)) continue;
                float d2 = ((Vector2)e.transform.position - from).sqrMagnitude;
                if (d2 < best) { best = d2; bestTr = e.transform; }
            }
            for (int i = 0; i < BossController.ActiveBosses.Count; i++)
            {
                var b = BossController.ActiveBosses[i];
                if (b == null || b.IsDead) continue;
                if (exclude != null && exclude.Contains(b.transform)) continue;
                float d2 = ((Vector2)b.transform.position - from).sqrMagnitude;
                if (d2 < best) { best = d2; bestTr = b.transform; }
            }
            return bestTr;
        }

        private GameObject ObtainGo()
        {
            if (_pool.Count > 0)
            {
                GameObject p = _pool.Pop();
                if (p != null)
                {
                    p.SetActive(true);
                    return p;
                }
            }
            GameObject go = new GameObject("Bullet2D");
            go.transform.SetParent(transform);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = SortingOrders.Projectile;
            if (AtmosphereController.Instance != null) sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
            return go;
        }

        private void Recycle(ActiveBullet b)
        {
            int index = _bullets.IndexOf(b);
            if (index >= 0) RecycleAt(index);
        }

        private void RecycleAt(int index)
        {
            ActiveBullet b = _bullets[index];
            _bullets.RemoveAt(index);
            ShotTrails.End(b.Trail);
            b.Trail = null;
            b.Mate = null;
            if (b.Go != null)
            {
                b.Sr.flipX = b.Sr.flipY = false;
                b.Go.SetActive(false);
                _pool.Push(b.Go);
                b.Go = null; // 物体马上会给别的子弹用，牵电的同伴不能再认它
            }
        }
    }
}
