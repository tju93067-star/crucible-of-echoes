using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 首领：每层一位，单独守关。剩一半血时发怒，出手更快，多出一招只在发怒后才用的。
    /// </summary>
    public class BossController : MonoBehaviour
    {
        public static readonly List<BossController> ActiveBosses = new List<BossController>();

        public BossDefinition Definition;
        public RoomController ArenaRoom;

        public float CurrentHp;
        public float MaxHp;
        public bool IsEnragedFusion;
        public bool IsDead;

        private BossRig _rig;
        private SpeechBubble _bubble;
        public BossRig Rig => _rig;
        /// <summary>最终首领才有：三段战斗交给它安排。</summary>
        public LastBoss Finale { get; private set; }
        /// <summary>记战绩、记仇、点图鉴用的编号；最终首领换了几段都算同一位。</summary>
        public int Id => LastBoss.Root(Definition.Id);
        private float _patternTimer;
        private int _patternStep;
        private float _spiralAngle;
        private float _burnTimer;
        private float _chillTimer;
        private Vector2 _moveGoal;
        private float _repositionTimer;
        private float _ultTimer, _moveTimer;
        private readonly List<int> _moves = new List<int>();

        /// <summary>首领登场，亮相完开打。</summary>
        public static BossController Spawn(BossDefinition def, RoomController room, int depth)
        {
            var go = new GameObject($"Boss_{def.NameCn}");
            go.transform.position = room.WorldCenter + new Vector3(0f, 2.2f, 0f);
            BossController b = go.AddComponent<BossController>();
            b.Setup(def, room, depth);
            BossIntro.Play();
            ProceduralAudioManager.Instance?.PlaySfx("boss_roar", 0.9f);
            return b;
        }

        private void Setup(BossDefinition def, RoomController room, int depth)
        {
            Definition = def;
            ArenaRoom = room;
            MaxHp = CurrentHp = Mathf.Round(def.BaseHp * Balance.BossHp(depth) * Alone);
            _rig = BossRig.Attach(transform, def, SortingOrders.ActorBase + 3);
            _bubble = SpeechBubble.Create(transform, 2.0f, SortingOrders.Projectile - 5);
            _patternTimer = 1.2f;
            _ultTimer = 9f;
            _moveTimer = 3f;
            _moveGoal = transform.position;
            ActiveBosses.Add(this);
            if (def.Id != LastBoss.BossId) return;
            Finale = gameObject.AddComponent<LastBoss>();
            Finale.Begin(this, MaxHp);
        }

        /// <summary>一位首领扛一整关，血量在原来的基础上乘这个数。</summary>
        private const float Alone = 1.55f;

        private void OnDestroy()
        {
            ActiveBosses.Remove(this);
        }

        /// <summary>换上 Definition 指的那副身子。</summary>
        public void Embody() => _rig = BossRig.Attach(transform, Definition, SortingOrders.ActorBase + 3);

        /// <summary>子弹或爆炸碰没碰到它。</summary>
        public bool Touched(Vector2 p, float r)
        {
            if (Finale != null) return Finale.Touched(p, r);
            float a = r + 1.05f;
            return (p - (Vector2)transform.position).sqrMagnitude <= a * a;
        }

        public void Enrage() => Rage();

        /// <summary>剩一半血：发怒。</summary>
        private void Rage()
        {
            if (IsDead || IsEnragedFusion) return;
            IsEnragedFusion = true;
            _moves.Clear();
            _moves.Add(BossUltimate.SmallMoves - 1); // 发怒后头一招就亮新的
            _rig.GoRage();
            Say(BossStories.Find(Definition.Id)?.Rage, 1.6f);
            CameraRig2D.Instance?.AddShake(0.3f);
            VfxManager.Instance?.SpawnShockwave(transform.position, 0.4f, 5.5f, new Color(1f, 0.3f, 0.4f), 0.45f, 0.22f);
            GameHUD.Instance?.ShowBanner($"{Definition.NameCn} 发怒了", new Color(1f, 0.8f, 0.25f));
            ProceduralAudioManager.Instance?.PlaySfx("boss_roar", 1f, 0.88f);
        }

        private void Update()
        {
            if (IsDead || (GameManager.Instance != null && GameManager.Instance.IsPaused)) return;
            if (GameManager.Instance != null && GameManager.Instance.State == GameManager.AppScreenState.RunDefeat) return; // 主角倒下后收手
            _rig.Talking = _bubble.Typing || BossIntro.Talker == this;
            if (BossIntro.IsOpen) return; // 登场亮相时不出手
            RunMemory.Acting(this);

            float dt = Time.deltaTime * (ProjectileManager.Instance != null ? ProjectileManager.Instance.EnemyBulletTimeScale : 1f);

            _rig.Tint = _chillTimer > 0f ? new Color(0.6f, 0.9f, 1f) : Color.white;
            _rig.Windup = Mathf.Clamp01(1f - _patternTimer / 0.42f);

            if (_burnTimer > 0f)
            {
                _burnTimer -= dt;
                CurrentHp -= 10f * dt;
                if (CurrentHp <= 0f) { Fall(); return; }
            }
            if (_chillTimer > 0f) _chillTimer -= dt;

            PlayerController player = PlayerController.Instance;
            if (player == null) return;

            if (Finale != null) { Finale.Tick(dt, _chillTimer > 0f); return; }

            float chillMult = _chillTimer > 0f ? 0.65f : 1f;
            float enrageMult = IsEnragedFusion ? 1.32f : 1f;

            if (!IsEnragedFusion && CurrentHp < MaxHp * 0.5f) Rage();

            // 招牌绝招：出招时站定不动，场上读得清
            if (_rig.Landed) _ultTimer -= dt;
            if (BossUltimate.Running)
            {
                bool big = !BossUltimate.Minor;
                _patternTimer = Mathf.Max(_patternTimer, big ? 0.9f : 0.7f);
                _rig.Windup = big ? 0.8f : 0.35f;
                if (big || BossUltimate.Current.Hold) return;
            }
            else if (_rig.Landed)
            {
                _moveTimer -= dt;
                if (_ultTimer <= 0f && BossUltimate.Begin(this)) { _ultTimer = IsEnragedFusion ? 15f : 20f; _moveTimer = 2.4f; return; }
                if (_moveTimer <= 0f && _ultTimer > 1f && BossUltimate.Begin(this, NextMove())) _moveTimer = IsEnragedFusion ? 2.2f : 3.2f;
            }

            // Boss机动走位
            _repositionTimer -= dt;
            if (_repositionTimer <= 0f && ArenaRoom != null)
            {
                _repositionTimer = Random.Range(1.8f, 3.0f);
                Vector2 c = ArenaRoom.WorldCenter;
                _moveGoal = c + new Vector2(Random.Range(-5.5f, 5.5f), Random.Range(-3.5f, 3.5f));
            }
            Vector2 myPos = transform.position;
            Vector2 toGoal = _moveGoal - myPos;
            if (toGoal.sqrMagnitude > 0.2f)
            {
                Vector2 step = toGoal.normalized * (Definition.MoveSpeed * chillMult * enrageMult * dt);
                if (ArenaRoom == null || !ArenaRoom.IsWallAtWorld(myPos + step))
                    transform.position = myPos + step;
            }

            // 主弹幕循环
            _patternTimer -= dt * chillMult * enrageMult;
            if (_patternTimer <= 0f)
            {
                _patternStep++;
                int pat = (_patternStep % 2 == 0) ? Definition.SignaturePatternA : Definition.SignaturePatternB;
                ExecuteBossPattern(pat, player.transform.position);
                _rig.Release(((Vector2)(player.transform.position - transform.position)).normalized);
                _patternTimer = IsEnragedFusion ? 1.05f : 1.45f;
            }
        }

        /// <summary>小招轮着来，摸完一轮才重复；第三招发怒后才放进袋子。</summary>
        private int NextMove()
        {
            if (_moves.Count == 0) for (int i = 0; i < (IsEnragedFusion ? BossUltimate.SmallMoves : BossUltimate.SmallMoves - 1); i++) _moves.Add(i);
            int k = Random.Range(0, _moves.Count), m = _moves[k];
            _moves.RemoveAt(k);
            return m;
        }

        private void ExecuteBossPattern(int patId, Vector2 playerPos)
        {
            if (ProjectileManager.Instance == null) return;
            Vector2 myPos = transform.position;
            Vector2 toPlayer = (playerPos - myPos).normalized;
            int countBoost = IsEnragedFusion ? 4 : 0;

            switch (patId % 6)
            {
                case 0: // 16向双层熔岩/齿轮扩散环
                    int n = 12 + countBoost;
                    _spiralAngle += 15f;
                    for (int i = 0; i < n; i++)
                    {
                        float rad = (_spiralAngle + (360f / n) * i) * Mathf.Deg2Rad;
                        ProjectileManager.Instance.SpawnEnemyProjectile(myPos, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)), 7.2f, Definition.PrimaryColor, 1.15f, look: 8);
                    }
                    break;

                case 1: // 7发精准扇形重弹幕齐射
                    float baseA = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
                    int fan = 5 + countBoost / 2;
                    for (int i = 0; i < fan; i++)
                    {
                        float off = Mathf.Lerp(-38f, 38f, i / (float)(fan - 1));
                        float r = (baseA + off) * Mathf.Deg2Rad;
                        ProjectileManager.Instance.SpawnEnemyProjectile(myPos, new Vector2(Mathf.Cos(r), Mathf.Sin(r)), 9.2f, Definition.SecondaryColor, 1.1f, look: (int)Definition.AffinityFamily);
                    }
                    break;

                case 2: // 旋转四臂风车螺旋弹海
                    for (int arm = 0; arm < 4; arm++)
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            float r = (_spiralAngle + arm * 90f + k * 12f) * Mathf.Deg2Rad;
                            ProjectileManager.Instance.SpawnEnemyProjectile(myPos, new Vector2(Mathf.Cos(r), Mathf.Sin(r)), 6.5f + k * 1.6f, Definition.PrimaryColor, look: 8);
                        }
                    }
                    _spiralAngle += 27f;
                    break;

                case 3: // 交叉十字音刃 + 追踪尾弹
                    for (int i = 0; i < 8; i++)
                    {
                        float r = (i * 45f) * Mathf.Deg2Rad;
                        ProjectileManager.Instance.SpawnEnemyProjectile(myPos, new Vector2(Mathf.Cos(r), Mathf.Sin(r)), 8.0f, Definition.SecondaryColor, look: (int)Definition.AffinityFamily);
                    }
                    ProjectileManager.Instance.SpawnEnemyProjectile(myPos, toPlayer, 6.2f, Color.magenta, 1.25f, 4.0f, true, look: 8);
                    break;

                case 4: // 极速三连狙击脉冲束
                    for (int s = 0; s < 3; s++)
                    {
                        ProjectileManager.Instance.SpawnEnemyProjectile(myPos, toPlayer, 10.5f + s * 1.8f, Definition.SecondaryColor, 1.1f, look: (int)Definition.AffinityFamily);
                    }
                    break;

                default: // 地面元素陷阱投射 + 环形封路弹
                    ProjectileManager.Instance.SpawnHazardZone(playerPos, 1.5f, 3.0f, 1f, PayloadEffect.IgniteBurn, Definition.PrimaryColor, false);
                    for (int i = 0; i < 10; i++)
                    {
                        float r = (i * 36f) * Mathf.Deg2Rad;
                        ProjectileManager.Instance.SpawnEnemyProjectile(myPos, new Vector2(Mathf.Cos(r), Mathf.Sin(r)), 6.8f, Definition.PrimaryColor, look: 8);
                    }
                    break;
            }
        }

        /// <summary>叫来两个手下，场上已经有人帮忙时不再叫。</summary>
        public bool CallHelpers()
        {
            if (ArenaRoom == null || EnemyController.ActiveEnemies.Count > 0) return false;
            var pool = new List<MonsterDefinition>();
            foreach (MonsterDefinition m in MonsterAndBossCatalog.AllMonsters)
                if (m.Chamber == Definition.NativeChamber && (m.Archetype == MonsterArchetype.Skirmisher || m.Archetype == MonsterArchetype.BerserkerCharger || m.Archetype == MonsterArchetype.VolatileKamikaze))
                    pool.Add(m);
            if (pool.Count == 0) return false;
            int came = 0;
            for (int i = 0; i < 2; i++)
            {
                Vector2 at = (Vector2)transform.position + new Vector2(i == 0 ? -1.9f : 1.9f, -0.5f);
                if (ArenaRoom.IsMonsterBlockedAtWorld(at)) continue;
                EnemyController.Spawn(pool[Random.Range(0, pool.Count)], at, ArenaRoom, false, true);
                VfxManager.Instance?.SpawnShockwave(at, 0.2f, 1.4f, Definition.SecondaryColor, 0.3f);
                came++;
            }
            return came > 0;
        }

        /// <summary>首领都倒下后，手下也跟着散掉。</summary>
        private static void DismissHelpers()
        {
            foreach (EnemyController e in EnemyController.ActiveEnemies.ToArray())
                if (e != null && !e.IsDead) e.ApplyHit(99999f, Vector2.up, 0f, PayloadEffect.None, PayloadEffect.None, false);
        }

        public void ApplyHit(float damage, PayloadEffect payload, bool crit)
        {
            if (IsDead) return;
            damage *= Difficulty.Damage * (_chillTimer > 0f ? Marks.ChilledBoss : 1f);
            bool open = Finale != null && Finale.Exposed;
            if (Finale != null) damage *= Finale.Taken;
            if (damage <= 0f) return;
            if (payload == PayloadEffect.IgniteBurn) _burnTimer = 3f;
            if (payload == PayloadEffect.FrostChill) _chillTimer = 2.5f;

            CurrentHp -= damage;
            Vector2 from = PlayerController.Instance != null ? ((Vector2)(transform.position - PlayerController.Instance.transform.position)).normalized : Vector2.up;
            _rig.Hit(from, crit ? 1.6f : 0.8f);
            ParticleField.Sparks((Vector2)transform.position - from * 0.8f, -from, crit ? 12 : 5, 60f, crit ? 9f : 6f, crit ? new Color(1f, 0.86f, 0.3f) : Definition.SecondaryColor, crit ? 0.08f : 0.06f, 0.24f);
            CameraRig2D.Instance?.Kick(from, crit ? 0.06f : 0.014f);
            if (crit) GameFeel.HitStop(0.03f);

            if (ProceduralAudioManager.Instance != null)
                ProceduralAudioManager.Instance.PlaySfx(crit ? "crit_hit" : "hit_enemy", 0.5f, Random.Range(0.92f, 1.08f));
            if (VfxManager.Instance != null)
            {
                VfxManager.Instance.SpawnFloatingText(transform.position + Vector3.up * 0.8f,
                    crit ? $"{damage:F0}!" : $"{damage:F0}",
                    open ? new Color(1f, 0.62f, 0.22f) : crit ? new Color(1f, 0.88f, 0.25f) : Color.white, (crit ? 1.25f : 0.95f) * (open ? 1.15f : 1f), 0.5f);
            }

            if (CurrentHp <= 0f)
                Fall();
        }

        public void Say(string line, float hold)
        {
            if (!string.IsNullOrEmpty(line)) _bubble.Say(line, hold);
        }

        /// <summary>血打空了：最终首领先看还有没有下一段。</summary>
        private void Fall()
        {
            if (Finale == null || !Finale.Next()) Die();
        }

        private void Die()
        {
            if (IsDead) return;
            IsDead = true;
            ActiveBosses.Remove(this);

            if (VfxManager.Instance != null)
                VfxManager.Instance.SpawnShockwave(transform.position, 0.3f, 4.0f, Definition.PrimaryColor, 0.4f, 0.2f);
            if (ProceduralAudioManager.Instance != null)
                ProceduralAudioManager.Instance.PlaySfx("explosion", 0.9f);
            // 首领倒下：一次长顿帧，接半秒慢动作，碎片铺满地面
            bool last = ActiveBosses.Count == 0;
            if (last)
            {
                ProjectileManager.Instance?.FizzleFoeShots();
                BossFall.Play(transform.position, Definition.PrimaryColor, Definition.SecondaryColor);
            }
            GameFeel.HeavyStop(last ? 0.16f : 0.10f, 0.25f, last ? 0.95f : 0.35f);
            CameraRig2D.Instance?.AddShake(last ? 0.55f : 0.38f);
            _rig.Shatter(BossStories.Find(Definition.Id)?.Death);
            ParticleField.Chunks(transform.position, Vector2.up, 46, 180f, 8.5f, Definition.PrimaryColor, Color.Lerp(Definition.PrimaryColor, Color.black, 0.6f), 0.22f, 0.8f, 2.4f, 6f);
            ParticleField.Chunks(transform.position, Vector2.up, 18, 180f, 7f, Definition.SecondaryColor, Color.white, 0.13f, 0.9f, 1.6f, 7f);
            ParticleField.Sparks(transform.position, Vector2.up, 40, 180f, 14f, Definition.SecondaryColor, 0.10f, 0.5f);
            AtmosphereController.Flash(transform.position, Color.Lerp(Definition.SecondaryColor, Color.white, 0.4f), 9f, 2.6f, 0.6f);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddCrucibleShards(Random.Range(18, 30), transform.position);
                GameManager.Instance.AddSoulCinders(Random.Range(6, 12));
                GameManager.Instance.RunBosses.Add((GameManager.Instance.RunRoute.Count - 1, Id));
                Codex.Light(Shelf.Boss, Id, transform.position);
            }

            // 通知首领房结算：无伤勋章、宝箱、下一层的门
            if (ActiveBosses.Count == 0)
            {
                DismissHelpers();
                if (ArenaRoom != null)
                    ArenaRoom.NotifyBossEncounterCleared();
            }

            Destroy(gameObject);
        }

        public static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            Vector2 proj = a + ab * t;
            return Vector2.Distance(p, proj);
        }
    }
}
