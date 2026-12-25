using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 双王/三王宿命组合Boss控制器与联携合击技系统（66种双Boss组合 + 二阶段吞噬融合狂暴 + 无伤镇魂勋章判定）。
    /// </summary>
    public class BossController : MonoBehaviour
    {
        public static readonly List<BossController> ActiveBosses = new List<BossController>();

        public BossDefinition Definition;
        public BossComboDefinition ActiveCombo;
        public RoomController ArenaRoom;
        public BossController PartnerBoss;

        public float CurrentHp;
        public float MaxHp;
        public bool IsEnragedFusion;
        public bool IsDead;

        private BossRig _rig;
        private SpeechBubble _bubble;
        public BossRig Rig => _rig;
        private LineRenderer _tetherLine;
        private float _patternTimer;
        private int _patternStep;
        private float _spiralAngle;
        private float _comboSkillTimer = 5.0f;
        private float _burnTimer;
        private float _chillTimer;
        private Vector2 _moveGoal;
        private float _repositionTimer;
        private float _ultTimer;

        public static void SpawnBossCombination(BossComboDefinition combo, RoomController room, int chamberDepth)
        {
            BossDefinition defA = MonsterAndBossCatalog.GetBoss(combo.BossAId);
            BossDefinition defB = MonsterAndBossCatalog.GetBoss(combo.BossBId);

            Vector3 center = room.WorldCenter;
            BossController bA = CreateSingleBoss(defA, combo, room, center + new Vector3(-3.8f, 1.8f, 0f), chamberDepth, true);
            BossController bB = CreateSingleBoss(defB, combo, room, center + new Vector3(3.8f, 1.8f, 0f), chamberDepth, false);
            bA.PartnerBoss = bB;
            bB.PartnerBoss = bA;

            BossIntro.Play(combo);

            if (ProceduralAudioManager.Instance != null)
            {
                ProceduralAudioManager.Instance.PlaySfx("boss_roar", 0.9f);
            }
        }

        /// <summary>单独出场：血更厚，剩一半血时自己发怒。</summary>
        public static void SpawnAlone(BossDefinition def, RoomController room, int depth)
        {
            BossController b = CreateSingleBoss(def, null, room, room.WorldCenter + new Vector3(0f, 2.2f, 0f), depth, true);
            b._alone = true;
            b.MaxHp = b.CurrentHp = Mathf.Round(b.MaxHp * 1.55f);
            b._ultTimer = 5f;
            BossIntro.Play(null);
            ProceduralAudioManager.Instance?.PlaySfx("boss_roar", 0.9f);
        }

        private bool _alone;

        private static BossController CreateSingleBoss(BossDefinition def, BossComboDefinition combo, RoomController room, Vector3 pos, int depth, bool isPrimaryLeader)
        {
            GameObject go = new GameObject($"Boss_{def.NameCn}");
            go.transform.position = pos;
            BossController bc = go.AddComponent<BossController>();
            bc.Setup(def, combo, room, depth, isPrimaryLeader);
            return bc;
        }

        private void Setup(BossDefinition def, BossComboDefinition combo, RoomController room, int depth, bool isLeader)
        {
            Definition = def;
            ActiveCombo = combo;
            ArenaRoom = room;

            // 双王同台时单只血量适度精调，使总体战斗节奏爽快紧凑（约等于单巨型Boss的1.45倍总血量）
            MaxHp = Mathf.Round(def.BaseHp * Balance.BossHp(depth));
            CurrentHp = MaxHp;

            _rig = BossRig.Attach(transform, def, SortingOrders.ActorBase + 3);
            _bubble = SpeechBubble.Create(transform, 2.0f, SortingOrders.Projectile - 5);

            if (isLeader && combo != null && combo.ComboMechanicKey == "tether_beam")
            {
                _tetherLine = gameObject.AddComponent<LineRenderer>();
                _tetherLine.useWorldSpace = true;
                _tetherLine.positionCount = 2;
                _tetherLine.startWidth = 0.18f;
                _tetherLine.endWidth = 0.18f;
                if (VfxManager.Instance != null)
                    _tetherLine.sharedMaterial = VfxManager.Instance.GetLineMaterial();
                _tetherLine.sortingOrder = SortingOrders.BeamAndVfx;
            }

            _patternTimer = isLeader ? 1.2f : 2.0f;
            _ultTimer = isLeader ? 7f : 13f;
            _moveGoal = transform.position;
            ActiveBosses.Add(this);
        }

        private void OnDestroy()
        {
            ActiveBosses.Remove(this);
        }

        public void AbsorbFallenPartner(BossDefinition fallen)
        {
            if (IsDead || IsEnragedFusion) return;
            IsEnragedFusion = true;
            float heal = _alone ? 0f : MaxHp * 0.28f;
            if (!_alone) MaxHp *= 1.25f;
            CurrentHp = Mathf.Min(MaxHp, CurrentHp + heal);
            _rig.GoRage();
            Say(BossStories.Find(Definition.Id)?.Rage, 1.6f);
            CameraRig2D.Instance?.AddShake(0.3f);

            if (VfxManager.Instance != null)
            {
                VfxManager.Instance.SpawnShockwave(transform.position, 0.4f, 5.5f, new Color(1f, 0.3f, 0.4f), 0.45f, 0.22f);
                GameHUD.Instance?.ShowBanner(ActiveCombo != null ? $"吞噬觉醒 · {ActiveCombo.FusionEnrageTitleCn}" : $"{Definition.NameCn} 发怒了", new Color(1f, 0.8f, 0.25f));
            }
            if (ProceduralAudioManager.Instance != null)
                ProceduralAudioManager.Instance.PlaySfx("boss_roar", 1f, 0.88f);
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
                if (CurrentHp <= 0f) { Die(); return; }
            }
            if (_chillTimer > 0f) _chillTimer -= dt;

            PlayerController player = PlayerController.Instance;
            if (player == null) return;

            float chillMult = _chillTimer > 0f ? 0.65f : 1f;
            float enrageMult = IsEnragedFusion ? 1.32f : 1f;

            // 招牌绝招：出招时站定不动，搭档放慢普通弹幕，场上读得清
            bool casting = BossUltimate.Running && BossUltimate.Current.gameObject == gameObject;
            if (casting) { _rig.Windup = 0.8f; _patternTimer = Mathf.Max(_patternTimer, 0.9f); TickTether(player); return; }
            if (!BossUltimate.Running && _rig.Landed)
            {
                _ultTimer -= dt;
                if (_ultTimer <= 0f && BossUltimate.Begin(this)) { _ultTimer = IsEnragedFusion ? 9f : 13f; return; }
            }
            else _ultTimer = Mathf.Max(_ultTimer, 3f); // 两位的绝招至少隔开三秒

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

            TickTether(player);

            // 主弹幕循环
            _patternTimer -= dt * chillMult * enrageMult * (BossUltimate.Running ? 0.45f : 1f);
            if (_patternTimer <= 0f)
            {
                _patternStep++;
                int pat = (_patternStep % 2 == 0) ? Definition.SignaturePatternA : Definition.SignaturePatternB;
                ExecuteBossPattern(pat, player.transform.position);
                _rig.Release(((Vector2)(player.transform.position - transform.position)).normalized);
                _patternTimer = IsEnragedFusion ? 1.05f : 1.45f;
            }

            if (_alone && !IsEnragedFusion && CurrentHp < MaxHp * 0.5f) AbsorbFallenPartner(null);

            // 双王同步合击技
            if (PartnerBoss != null && !PartnerBoss.IsDead && !BossUltimate.Running)
            {
                _comboSkillTimer -= dt;
                if (_comboSkillTimer <= 0f)
                {
                    _comboSkillTimer = 6.2f;
                    ExecutePartnerComboSkill(player.transform.position);
                }
            }
        }

        /// <summary>双王连接磁暴锁链切割束 (tether_beam 联携技)</summary>
        private void TickTether(PlayerController player)
        {
            if (_tetherLine != null)
            {
                if (PartnerBoss != null && !PartnerBoss.IsDead)
                {
                    _tetherLine.enabled = true;
                    Color tc = Color.Lerp(Definition.PrimaryColor, PartnerBoss.Definition.SecondaryColor, Mathf.PingPong(Time.time * 4f, 1f));
                    _tetherLine.startColor = tc;
                    _tetherLine.endColor = tc;
                    _tetherLine.SetPosition(0, transform.position);
                    _tetherLine.SetPosition(1, PartnerBoss.transform.position);

                    if (!player.IsInvulnerable && DistancePointToSegment(player.transform.position, transform.position, PartnerBoss.transform.position) < 0.36f)
                    {
                        RunMemory.Hurt();
                        player.TakeDamage(1);
                    }
                }
                else
                {
                    _tetherLine.enabled = false;
                }
            }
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

        private void ExecutePartnerComboSkill(Vector2 playerPos)
        {
            if (ProjectileManager.Instance == null || ActiveCombo == null) return;
            Vector2 myPos = transform.position;

            switch (ActiveCombo.ComboMechanicKey)
            {
                case "gravity_vortex":
                    if (PlayerController.Instance != null && ArenaRoom != null)
                        PlayerController.Instance.ApplyExternalPush(((Vector2)ArenaRoom.WorldCenter - playerPos).normalized * 3.2f);
                    ExecuteBossPattern(0, playerPos);
                    break;

                case "mirror_dash":
                    if (ArenaRoom != null)
                    {
                        Vector2 across = (Vector2)ArenaRoom.WorldCenter - (myPos - (Vector2)ArenaRoom.WorldCenter);
                        if (!ArenaRoom.IsWallAtWorld(across))
                        {
                            if (VfxManager.Instance != null)
                                VfxManager.Instance.SpawnBeam(myPos, across, Definition.SecondaryColor, 0.22f, 0.3f);
                            transform.position = across;
                        }
                    }
                    ExecuteBossPattern(1, playerPos);
                    break;

                case "harmonic_echo":
                    Vector2 mid = (myPos + (Vector2)PartnerBoss.transform.position) * 0.5f;
                    if (VfxManager.Instance != null)
                        VfxManager.Instance.SpawnShockwave(mid, 0.2f, 3.2f, Color.yellow, 0.35f);
                    for (int i = 0; i < 12; i++)
                    {
                        float r = (i * 30f) * Mathf.Deg2Rad;
                        ProjectileManager.Instance.SpawnEnemyProjectile(mid, new Vector2(Mathf.Cos(r), Mathf.Sin(r)), 7.4f, Definition.SecondaryColor, look: (int)Definition.AffinityFamily);
                    }
                    break;

                case "summon_ritual":
                    if (!CallHelpers()) ExecuteBossPattern(2, playerPos);
                    break;

                default: // crossfire_nova
                    ExecuteBossPattern(2, playerPos);
                    break;
            }
        }

        /// <summary>叫来两个手下，场上已经有人帮忙时不再叫。</summary>
        private bool CallHelpers()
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
                    crit ? new Color(1f, 0.88f, 0.25f) : Color.white, crit ? 1.25f : 0.95f, 0.5f);
            }

            if (CurrentHp <= 0f)
                Die();
        }

        public void Say(string line, float hold)
        {
            if (!string.IsNullOrEmpty(line)) _bubble.Say(line, hold);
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
                GameManager.Instance.RunBosses.Add((GameManager.Instance.RunRoute.Count - 1, Definition.Id));
                if (!GameManager.Instance.TestRun && !GameManager.Instance.SaveData.BossesBeaten.Contains(Definition.Id)) GameManager.Instance.SaveData.BossesBeaten.Add(Definition.Id);
                if (ActiveCombo != null)
                    GameManager.Instance.RecordBossComboDefeated(ActiveCombo.ComboId);
            }

            // 如果同伴Boss尚在，同伴立即吸收此Boss炉芯进入二阶段融合暴走！
            for (int i = 0; i < ActiveBosses.Count; i++)
            {
                if (ActiveBosses[i] != null && !ActiveBosses[i].IsDead)
                    ActiveBosses[i].AbsorbFallenPartner(Definition);
            }

            // 若全场所有Boss均已击败，通知Boss房结算无伤勋章、宝箱与下一层传送阵！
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
