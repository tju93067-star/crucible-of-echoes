using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 120种怪物的16种战术AI状态机与弹幕发射控制器。
    /// 包含：游走点射、红线蓄力冲锋、旋转风车塔、红外锁定狙击、唤灵祭司、正面举盾格挡、分裂母体、
    /// 瞬移刺客、预警曲射投弹、拟态潜伏、增益图腾(击破震晕全场)、亡语八向爆虫、斐波那契螺旋法师、
    /// 护卫球推进者、引力编织者、幻象换位怪 + 黯蚀精英怪(Eclipsed Elite)词缀变异！
    /// </summary>
    public class EnemyController : MonoBehaviour
    {
        public static readonly List<EnemyController> ActiveEnemies = new List<EnemyController>();

        public MonsterDefinition Definition;
        public RoomController OwnerRoom;
        public float CurrentHp;
        public float MaxHp;
        public float HitRadius = 0.52f;
        public bool IsElite;
        public bool IsMiniSplit;
        public bool IsDead;

        private LineRenderer _telegraphLine;
        private float _attackTimer;
        private CreatureMotion _motion;
        private MobRig _rig;
        private MobCue _cue;
        private Vector2 _blinkTo;
        private float _blinkTimer; // 刺客：落点亮起到现身的间隔
        private EnemyController _caller; // 召唤者；它倒下，叫来的跟着散架
        private float _orphan;
        private int _calls;
        private readonly List<EnemyController> _kids = new List<EnemyController>();
        private Vector2 _knock;     // 击退速度，快速衰减
        private float _hitPause;    // 挨打的一瞬间动作停住
        private float _burnTimer;
        private float _chillTimer;
        private float _blindTimer;
        private float _stunTimer;
        private int _sunderStacks;
        private bool _sporeInfected;
        private bool _goldTransmute;
        private bool _vampiricMarked;

        // 冲锋/狙击/螺旋专用状态
        private bool _isCharging;
        private float _chargeWindup;
        private Vector2 _chargeDir;
        private float _spiralAngle;
        private Vector2 _strafeOffset;
        private float _strafeChangeTimer;

        public static EnemyController Spawn(MonsterDefinition def, Vector3 pos, RoomController room, bool elite = false, bool miniSplit = false)
        {
            GameObject go = new GameObject($"Mob_{def.NameCn}");
            go.transform.position = pos;
            EnemyController ec = go.AddComponent<EnemyController>();
            ec.Setup(def, room, elite, miniSplit);
            return ec;
        }

        private void Setup(MonsterDefinition def, RoomController room, bool elite, bool miniSplit)
        {
            Definition = def;
            OwnerRoom = room;
            IsElite = elite;
            IsMiniSplit = miniSplit;

            float hpMult = (elite ? 1.4f : 1f) * (miniSplit ? 0.42f : 1f);
            MaxHp = Mathf.Max(8f, def.MaxHp * hpMult * Balance.MobHp(def.Chamber));
            CurrentHp = MaxHp;
            _shield = MaxHp * Balance.ShieldShare;

            float scale = Balance.MobSize * def.Scale * (elite ? 1.25f : 1f) * (miniSplit ? 0.65f : 1f);
            transform.localScale = Vector3.one * scale;
            HitRadius = 0.50f * scale;

            bool floats = def.Archetype == MonsterArchetype.SpiralMage || def.Archetype == MonsterArchetype.GravityWeaver || def.Archetype == MonsterArchetype.SummonerCantor;
            _motion = new CreatureMotion(transform, SortingOrders.ActorBase, elite ? 1.5f : 1f, floats);
            _rig = MobRig.Create(transform, _motion.Vis, def, elite);

            GameObject shGo = new GameObject("MobShadow");
            shGo.transform.SetParent(transform);
            shGo.transform.localPosition = new Vector3(0f, -0.52f, 0f);
            var shSr = shGo.AddComponent<SpriteRenderer>();
            shSr.sprite = PixelArtFactory.GetShadowOvalSprite();
            shSr.sortingOrder = SortingOrders.Shadow;

            if (def.Archetype == MonsterArchetype.SniperLaser || def.Archetype == MonsterArchetype.BerserkerCharger || def.Archetype == MonsterArchetype.BufferTotem)
            {
                _telegraphLine = gameObject.AddComponent<LineRenderer>();
                _telegraphLine.useWorldSpace = true;
                _telegraphLine.positionCount = 2;
                _telegraphLine.startWidth = 0.05f;
                _telegraphLine.endWidth = 0.05f;
                if (VfxManager.Instance != null)
                    _telegraphLine.sharedMaterial = VfxManager.Instance.GetLineMaterial();
                _telegraphLine.sortingOrder = SortingOrders.BeamAndVfx - 5;
                _telegraphLine.enabled = false;
            }

            _attackTimer = Random.Range(0.45f, def.AttackCooldown);
            if (def.Archetype != MonsterArchetype.BufferTotem && def.Archetype != MonsterArchetype.BerserkerCharger) _cue = MobCue.Create(transform);
            _strafeOffset = Random.insideUnitCircle.normalized;
            if (elite && !miniSplit)
            {
                Badge = new EliteCrest(this, Rooted);
                _rig.Tone = Badge.Tone;
            }
            ActiveEnemies.Add(this);
        }

        private MobEntrance _enter;

        /// <summary>精英的纹章，普通怪没有。</summary>
        public EliteCrest Badge { get; private set; }

        /// <summary>纹章用：朝四周放一圈，rate 是平常弹速的几倍。</summary>
        public void Ring(int count, float rate, float startDeg) => FireRing(transform.position, count, Definition.BulletSpeed * rate, startDeg);

        /// <summary>圈还没画完，人还没出来。</summary>
        public bool Hidden => _enter != null && _enter.Hidden;

        /// <summary>先画圈、过一会儿再登场。成波出现的怪都走这里。</summary>
        public void Arrive(float wait) => _enter = new MobEntrance(this, _motion.Vis, wait);

        private void OnDestroy()
        {
            _enter?.Finish();
            ActiveEnemies.Remove(this);
        }

        public void ApplyStun(float seconds)
        {
            _stunTimer = Mathf.Max(_stunTimer, seconds);
        }

        private void Update()
        {
            if (IsDead || (GameManager.Instance != null && GameManager.Instance.IsPaused)) return;
            if (GameManager.Instance != null && GameManager.Instance.State == GameManager.AppScreenState.RunDefeat) return; // 主角倒下后收手

            if (_enter != null)
            {
                if (!_enter.Tick(Time.deltaTime)) return;
                _enter = null;
            }
            RunMemory.Acting(this);
            float dt = Time.deltaTime * (ProjectileManager.Instance != null ? ProjectileManager.Instance.EnemyBulletTimeScale : 1f);
            Unstick(Time.deltaTime);
            if (!ReferenceEquals(_caller, null) && (_caller == null || _caller.IsDead) && (_orphan += Time.deltaTime) > 0.35f) { Die(Vector2.up); return; }

            Color baseTint = IsElite ? new Color(1f, 0.90f, 1f) : Color.white;
            if (_chillTimer > 0f) baseTint = Color.Lerp(baseTint, new Color(0.45f, 0.88f, 1f), 0.55f);
            else if (_burnTimer > 0f) baseTint = Color.Lerp(baseTint, new Color(1f, 0.5f, 0.2f), 0.45f);
            _motion.Tint = baseTint;
            _motion.Stunned = _stunTimer > 0f;

            // 击退是一段快速衰减的滑行，不再瞬移
            if (_knock.sqrMagnitude > 0.02f)
            {
                if (_knock.sqrMagnitude > PlungePush * PlungePush && OverEdge(_knock)) { FallIn(_knock); if (IsDead) return; }
                TryMove(transform.position, _knock * Time.deltaTime);
                _knock *= Mathf.Exp(-KnockDrag * Time.deltaTime);
            }

            // 持续灼烧
            if (_burnTimer > 0f)
            {
                _burnTimer -= dt;
                CurrentHp -= 6.5f * dt;
                if (CurrentHp <= 0f) { Die(Vector2.zero); return; }
            }
            if (_chillTimer > 0f) _chillTimer -= dt;
            if (_blindTimer > 0f) _blindTimer -= dt;
            if (_stunTimer > 0f)
            {
                _stunTimer -= dt;
                if (_telegraphLine != null) _telegraphLine.enabled = false;
                _cue?.Hide();
                return;
            }

            if (_hitPause > 0f) { _hitPause -= dt; return; }

            Transform target = ResolveTarget();
            if (target == null) return;

            float chillMult = _chillTimer > 0f ? 0.52f : 1f;
            float totemBoost = HasActiveTotemBoost() ? 1.3f : 1f;

            Vector2 myPos = transform.position;
            Vector2 toTarget = (Vector2)target.position - myPos;
            float dist = toTarget.magnitude;
            Vector2 dir = dist > 0.001f ? toTarget / dist : Vector2.right;
            _motion.Windup = Definition.Archetype == MonsterArchetype.BufferTotem ? 0f : Mathf.Clamp01(1f - _attackTimer / 0.32f);
            _rig.Windup = Mathf.Clamp01(1f - _attackTimer / 0.45f);

            // 冲锋收不住脚，会自己冲进洞里
            if (_isCharging && !IsElite && OverEdge(_chargeDir)) { FallIn(_chargeDir); return; }

            FloorRule rule = FloorRule.Now;
            ExecuteMovement(dt * chillMult * totemBoost * (rule != null ? rule.Pace(myPos) : 1f), myPos, dir, dist);
            ExecuteAttack(dt * chillMult * totemBoost, myPos, dir, dist, target);

            // 近身接触伤害
            if (PlayerController.Instance != null && !PlayerController.Instance.IsInvulnerable)
            {
                float touchDist = HitRadius + 0.34f;
                if (((Vector2)PlayerController.Instance.transform.position - (Vector2)transform.position).sqrMagnitude <= touchDist * touchDist)
                {
                    RunMemory.Hurt();
                    PlayerController.Instance.TakeDamage(Definition.ContactHalfHeartDamage);
                }
            }
        }

        private const float KnockDrag = 13f, PlungePush = 3.2f;
        private bool _plunged;

        private bool Rooted => Definition.Archetype == MonsterArchetype.TurretSpinner || Definition.Archetype == MonsterArchetype.BufferTotem;

        /// <summary>再往这个方向迈一步，脚下就空了。</summary>
        private bool OverEdge(Vector2 v) => OwnerRoom != null && !Rooted && OwnerRoom.HoleAt((Vector2)transform.position + Vector2.down * RoomController.FootDrop + v.normalized * 0.22f);

        /// <summary>在不在画面里。房间比画面大，看不见的怪先不开火，不打冷枪。</summary>
        private bool OnScreen
        {
            get
            {
                Camera cam = Camera.main;
                if (cam == null) return true;
                Vector2 d = transform.position - cam.transform.position;
                float h = cam.orthographicSize;
                return Mathf.Abs(d.y) < h + 0.2f && Mathf.Abs(d.x) < h * cam.aspect + 0.2f;
            }
        }

        /// <summary>被推下破洞：普通怪直接掉下去，来不及分裂或自爆；精英怪扒住边缘爬上来，丢掉三成多的血。</summary>
        private void FallIn(Vector2 push)
        {
            if (IsElite)
            {
                _knock = Vector2.zero;
                ApplyStun(0.9f);
                ParticleField.Dust((Vector2)transform.position + Vector2.down * 0.4f, push, 9, 60f, 2.6f, new Color(0.55f, 0.50f, 0.50f, 0.85f), 0.14f);
                CurrentHp -= MaxHp * 0.34f;
                if (CurrentHp > 0f) return;
            }
            CurrentHp = 0f;
            _plunged = true;
            Die(push);
        }

        private void LateUpdate()
        {
            if (IsDead) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _motion.Tick(dt);
            _rig.Tick(dt, _motion.IsWhite, _motion.Tint, _stunTimer > 0f);
            Badge?.Tick(_stunTimer > 0f ? 0f : dt, OnScreen);
            _enter?.Pose();
        }

        private Transform ResolveTarget()
        {
            // 若场上有嘲讽替身残影，优先攻击残影！
            for (int i = 0; i < EchoHusk.ActiveHusks.Count; i++)
            {
                if (EchoHusk.ActiveHusks[i] != null && EchoHusk.ActiveHusks[i].TauntsEnemies)
                    return EchoHusk.ActiveHusks[i].transform;
            }
            return PlayerController.Instance != null ? PlayerController.Instance.transform : null;
        }

        private bool HasActiveTotemBoost()
        {
            if (Definition.Archetype == MonsterArchetype.BufferTotem) return false;
            for (int i = 0; i < ActiveEnemies.Count; i++)
            {
                var other = ActiveEnemies[i];
                if (other != null && !other.IsDead && other.Definition.Archetype == MonsterArchetype.BufferTotem)
                    return true;
            }
            return false;
        }

        private void ExecuteMovement(float dt, Vector2 myPos, Vector2 dir, float dist)
        {
            _strafeChangeTimer -= dt;
            if (_strafeChangeTimer <= 0f)
            {
                _strafeChangeTimer = Random.Range(0.9f, 1.8f);
                _strafeOffset = new Vector2(-dir.y, dir.x) * (Random.value > 0.5f ? 1f : -1f);
            }

            Vector2 moveDir = Vector2.zero, go = dir; // go：绕开洞和墙之后该走的方向
            Transform goal = ResolveTarget();
            if (OwnerRoom != null && goal != null && !_isCharging) go = OwnerRoom.Steer(myPos, goal.position);
            bool detour = Vector2.Dot(go, dir) < 0.97f;
            float spd = Definition.MoveSpeed * (IsElite ? 1.15f : 1f);

            switch (Definition.Archetype)
            {
                case MonsterArchetype.TurretSpinner:
                case MonsterArchetype.BufferTotem:
                    moveDir = _strafeOffset * 0.25f;
                    break;

                case MonsterArchetype.MimicLurker:
                    if (dist > 5.5f && CurrentHp >= MaxHp * 0.99f) return; // 伪装潜伏等待靠近
                    moveDir = go;
                    break;

                case MonsterArchetype.BerserkerCharger:
                    if (_isCharging)
                    {
                        moveDir = _chargeDir;
                        spd *= 2.4f;
                    }
                    else
                    {
                        moveDir = dist > 3.5f || detour ? go : _strafeOffset;
                    }
                    break;

                case MonsterArchetype.SniperLaser:
                case MonsterArchetype.MortarLobber:
                case MonsterArchetype.SummonerCantor:
                    moveDir = dist < 4.5f ? -dir * 0.8f + _strafeOffset * 0.5f : (dist > 7.5f ? go : _strafeOffset * 0.6f);
                    break;

                case MonsterArchetype.VolatileKamikaze:
                    moveDir = go;
                    if (CurrentHp < MaxHp * 0.5f) spd *= 1.45f;
                    break;

                default:
                    moveDir = dist > 4.2f ? (detour ? go : (go * 0.75f + _strafeOffset * 0.45f).normalized) : _strafeOffset;
                    break;
            }

            TryMove(myPos, moveDir * (spd * dt));
        }

        /// <summary>被水流、转盘带着走。</summary>
        public void Drift(Vector2 delta) => TryMove(transform.position, delta);

        private float _stuck;

        /// <summary>万一卡进墙、柱子或洞里，挪回最近的空地，免得这间房永远清不完。</summary>
        private void Unstick(float dt)
        {
            if (OwnerRoom == null || !OwnerRoom.IsMonsterBlockedAtWorld(transform.position)) { _stuck = 0f; return; }
            _stuck += dt;
            if (_stuck < 1.2f) return;
            _stuck = 0f;
            transform.position = OwnerRoom.Stand(transform.position);
        }

        /// <summary>只挂状态，不掉血，比如站在墨潭里。</summary>
        public void Mark(PayloadEffect effect) => ApplyPayloadTag(effect, Vector2.zero, 0f);

        private void TryMove(Vector2 current, Vector2 delta)
        {
            if (OwnerRoom == null)
            {
                transform.position = current + delta;
                return;
            }
            Vector2 tryX = new Vector2(current.x + delta.x, current.y);
            if (!OwnerRoom.IsMonsterBlockedAtWorld(tryX)) current.x = tryX.x;
            Vector2 tryY = new Vector2(current.x, current.y + delta.y);
            if (!OwnerRoom.IsMonsterBlockedAtWorld(tryY)) current.y = tryY.y;
            transform.position = current;
        }

        private void ExecuteAttack(float dt, Vector2 myPos, Vector2 dir, float dist, Transform target)
        {
            // 图腾怪可视化连线一名队友
            if (Definition.Archetype == MonsterArchetype.BufferTotem && _telegraphLine != null)
            {
                EnemyController ally = FindAnyAlly();
                if (ally != null)
                {
                    _telegraphLine.enabled = true;
                    _telegraphLine.startColor = new Color(1f, 0.85f, 0.25f, 0.7f);
                    _telegraphLine.endColor = new Color(1f, 0.35f, 0.25f, 0.7f);
                    _telegraphLine.SetPosition(0, myPos);
                    _telegraphLine.SetPosition(1, ally.transform.position);
                }
                else _telegraphLine.enabled = false;
            }

            // 冲锋怪红线预警与突进
            if (Definition.Archetype == MonsterArchetype.BerserkerCharger)
            {
                _attackTimer = OnScreen ? _attackTimer - dt : Mathf.Max(_attackTimer - dt, 0.5f);
                bool lane = _isCharging || OwnerRoom == null || OwnerRoom.Straight(myPos, target.position);
                if (!lane && _telegraphLine != null) _telegraphLine.enabled = false;
                if (!_isCharging && lane && _attackTimer <= 0.45f && _telegraphLine != null)
                {
                    _telegraphLine.enabled = true;
                    _telegraphLine.startColor = new Color(1f, 0.2f, 0.2f, 0.85f);
                    _telegraphLine.endColor = new Color(1f, 0.2f, 0.2f, 0.1f);
                    _telegraphLine.SetPosition(0, myPos);
                    _telegraphLine.SetPosition(1, myPos + dir * 5.5f);
                }
                if (!_isCharging && _attackTimer <= 0f && (OwnerRoom == null || OwnerRoom.Straight(myPos, target.position)))
                {
                    _isCharging = true;
                    _chargeDir = dir;
                    _chargeWindup = 0.55f;
                    _motion.Release(-dir);
                    _rig.Release();
                    ParticleField.Dust(myPos + Vector2.down * 0.45f, -dir, 8, 35f, 3f, new Color(0.55f, 0.50f, 0.50f, 0.85f), 0.13f);
                    if (_telegraphLine != null) _telegraphLine.enabled = false;
                }
                else if (_isCharging)
                {
                    _chargeWindup -= dt;
                    if (_chargeWindup <= 0f)
                    {
                        _isCharging = false;
                        _attackTimer = Definition.AttackCooldown;
                        FireRing(myPos, 4, Definition.BulletSpeed * 0.8f);
                    }
                }
                return;
            }

            // 狙击怪红外激光瞄准线
            if (Definition.Archetype == MonsterArchetype.SniperLaser && _telegraphLine != null)
            {
                bool aiming = _attackTimer < 0.75f;
                _telegraphLine.enabled = aiming;
                if (aiming)
                {
                    Color lc = _attackTimer < 0.2f ? Color.white : new Color(1f, 0.15f, 0.2f, 0.85f);
                    _telegraphLine.startColor = lc;
                    _telegraphLine.endColor = lc;
                    _telegraphLine.SetPosition(0, myPos);
                    _telegraphLine.SetPosition(1, target.position);
                }
            }

            // 刺客已经亮出落点：到点才现身开火
            if (_blinkTimer > 0f)
            {
                _blinkTimer -= dt;
                if (_blinkTimer > 0f) return;
                if (VfxManager.Instance != null) VfxManager.Instance.SpawnShockwave(myPos, 0.1f, 0.9f, Definition.EyeOrCoreColor, 0.18f);
                transform.position = _blinkTo;
                _rig.Release();
                ParticleField.Dust(_blinkTo + Vector2.down * 0.4f, Vector2.up, 6, 180f, 2f, new Color(0.45f, 0.42f, 0.5f, 0.8f), 0.13f);
                FireFan(_blinkTo, ((Vector2)target.position - _blinkTo).normalized, 3, 28f, Definition.BulletSpeed * (_blindTimer > 0f ? 0.75f : 1.1f));
                return;
            }

            _attackTimer = OnScreen ? _attackTimer - dt : Mathf.Max(_attackTimer - dt, 0.5f);
            _cue?.Charge(myPos + dir * (HitRadius + 0.12f), _attackTimer, IsElite);
            if (_attackTimer > 0f) return;
            _cue?.Hide();
            _attackTimer = Definition.AttackCooldown * (IsElite ? 0.82f : 1f);
            _motion.Release(dir);
            _rig.Release();

            float bSpd = Definition.BulletSpeed * (_blindTimer > 0f ? 0.68f : 1f);
            Vector2 aimDir = dir;
            if (_blindTimer > 0f)
            {
                float err = Random.Range(-28f, 28f) * Mathf.Deg2Rad;
                aimDir = RotateVec(aimDir, err);
            }

            switch (Definition.Archetype)
            {
                case MonsterArchetype.TurretSpinner:
                    _spiralAngle += 22.5f;
                    FireRing(myPos, Mathf.Max(4, Definition.BulletCount), bSpd, _spiralAngle);
                    break;

                case MonsterArchetype.SpiralMage:
                    _spiralAngle += 34f;
                    FireRing(myPos, 6, bSpd, _spiralAngle);
                    _attackTimer = 0.42f;
                    break;

                case MonsterArchetype.SniperLaser:
                    FireSingle(myPos, aimDir, bSpd * 1.65f, 1.15f);
                    break;

                case MonsterArchetype.BlinkAssassin:
                    if (OwnerRoom != null)
                    {
                        Vector2 blinkPos = (Vector2)target.position - aimDir * 2.4f + Random.insideUnitCircle;
                        if (!OwnerRoom.IsMonsterBlockedAtWorld(blinkPos))
                        {
                            _blinkTo = blinkPos;
                            _blinkTimer = MobCue.BlinkTime;
                            MobCue.Blink(blinkPos);
                            break;
                        }
                    }
                    FireFan(myPos, aimDir, 3, 28f, bSpd * 1.1f);
                    break;

                case MonsterArchetype.SummonerCantor:
                    // 叫来的不会再叫；身边最多跟两个，一共叫五个
                    if (OwnerRoom != null && !IsMiniSplit && _calls < 5 && ActiveEnemies.Count < 14)
                    {
                        _kids.RemoveAll(k => k == null || k.IsDead);
                        Vector2 spawnP = myPos + Random.insideUnitCircle.normalized * 1.2f;
                        if (_kids.Count < 2 && !OwnerRoom.IsMonsterBlockedAtWorld(spawnP))
                        {
                            EnemyController kid = Spawn(Definition, spawnP, OwnerRoom, false, true);
                            kid._caller = this;
                            _kids.Add(kid);
                            _calls++;
                        }
                    }
                    FireFan(myPos, aimDir, 2, 18f, bSpd);
                    break;

                case MonsterArchetype.MortarLobber:
                    Vector2 landPos = (Vector2)target.position + Random.insideUnitCircle * 0.8f;
                    MobCue.Lob(myPos + Vector2.up * 0.4f, landPos, 1.35f, 3.2f, Definition.EyeOrCoreColor);
                    FireFan(myPos, aimDir, 3, 32f, bSpd * 0.85f);
                    break;

                case MonsterArchetype.GravityWeaver:
                    if (PlayerController.Instance != null && dist < 6.5f)
                        PlayerController.Instance.ApplyExternalPush(-aimDir * 1.8f);
                    FireRing(myPos, 5, bSpd * 0.9f, Random.Range(0f, 360f));
                    break;

                case MonsterArchetype.MirrorTrickster:
                    FireFan(myPos, aimDir, 4, 42f, bSpd);
                    break;

                default:
                    int count = Mathf.Clamp(Definition.BulletCount + (IsElite ? 2 : 0), 1, 5);
                    FireFan(myPos, aimDir, count, count > 1 ? 24f : 0f, bSpd);
                    break;
            }
        }

        private EnemyController FindAnyAlly()
        {
            for (int i = 0; i < ActiveEnemies.Count; i++)
            {
                if (ActiveEnemies[i] != null && ActiveEnemies[i] != this && !ActiveEnemies[i].IsDead)
                    return ActiveEnemies[i];
            }
            return null;
        }

        /// <summary>每一层的怪有自己的弹形：火球、孢子、墨滴、符星、音环、齿盘、冰锥、电芒。</summary>
        private static readonly int[] BulletLook = { 0, 6, 3, 1, 2, 7, 4, 5, 1, 0 };

        private void FireSingle(Vector2 pos, Vector2 dir, float spd, float scale = 1f)
        {
            if (ProjectileManager.Instance != null)
                ProjectileManager.Instance.SpawnEnemyProjectile(pos, dir, spd, Definition.EyeOrCoreColor, scale, look: BulletLook[(int)Definition.Chamber]);
        }

        private void FireFan(Vector2 pos, Vector2 centerDir, int count, float totalSpreadDeg, float spd)
        {
            if (ProjectileManager.Instance == null) return;
            float baseAng = Mathf.Atan2(centerDir.y, centerDir.x) * Mathf.Rad2Deg;
            for (int i = 0; i < count; i++)
            {
                float offset = count == 1 ? 0f : Mathf.Lerp(-totalSpreadDeg * 0.5f, totalSpreadDeg * 0.5f, i / (float)(count - 1));
                float rad = (baseAng + offset) * Mathf.Deg2Rad;
                ProjectileManager.Instance.SpawnEnemyProjectile(pos, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)), spd, Definition.EyeOrCoreColor, look: BulletLook[(int)Definition.Chamber]);
            }
        }

        private void FireRing(Vector2 pos, int count, float spd, float startDeg = 0f)
        {
            if (ProjectileManager.Instance == null) return;
            for (int i = 0; i < count; i++)
            {
                float rad = (startDeg + (360f / count) * i) * Mathf.Deg2Rad;
                ProjectileManager.Instance.SpawnEnemyProjectile(pos, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)), spd, Definition.EyeOrCoreColor, look: BulletLook[(int)Definition.Chamber]);
            }
        }

        public void ApplyHit(float damage, Vector2 hitDir, float knockback, PayloadEffect p1, PayloadEffect p2, bool isCrit)
        {
            if (IsDead) return;
            if (_enter != null) { _enter.Finish(); _enter = null; }
            damage *= Difficulty.Damage * EliteCrest.Shelter(this);
            if (Badge != null) damage = Badge.Absorb(damage);

            // 正面举盾卫士：正面110度夹角格挡减免75%伤害并反弹警告！
            if (Definition.Archetype == MonsterArchetype.ShieldPhalanx && PlayerController.Instance != null)
            {
                Vector2 facing = ((Vector2)PlayerController.Instance.transform.position - (Vector2)transform.position).normalized;
                if (_shield > 0f && Vector2.Dot(hitDir.normalized, -facing) > 0.35f)
                {
                    _shield -= damage * 0.72f;
                    damage *= 0.28f;
                    if (_shield <= 0f) BreakShield(hitDir);
                    if (VfxManager.Instance != null)
                        VfxManager.Instance.SpawnFloatingText(transform.position, "格挡!", new Color(0.75f, 0.85f, 1f), 0.85f, 0.45f);
                }
            }

            float sunderMult = 1f + _sunderStacks * 0.08f;
            float finalDmg = damage * sunderMult;

            ApplyPayloadTag(p1, hitDir, knockback);
            if (p2 != PayloadEffect.None) ApplyPayloadTag(p2, hitDir, knockback * 0.4f);

            // 强力击退撞墙重创
            if (knockback > 0.05f && hitDir.sqrMagnitude > 0.001f)
            {
                Vector2 pushed = (Vector2)transform.position + hitDir.normalized * (knockback * 0.11f);
                if (OwnerRoom != null && OwnerRoom.IsWallAtWorld(pushed))
                {
                    if (p1 == PayloadEffect.WallSlam || p2 == PayloadEffect.WallSlam)
                    {
                        finalDmg *= 1.45f;
                        ApplyStun(0.8f);
                        if (VfxManager.Instance != null)
                            VfxManager.Instance.SpawnFloatingText(transform.position, "撞墙重创!", new Color(1f, 0.65f, 0.2f), 1.05f);
                    }
                }
                else
                {
                    _knock = Vector2.ClampMagnitude(_knock + hitDir.normalized * (knockback * 0.10f * KnockDrag), 16f);
                }
            }

            CurrentHp -= finalDmg;
            if (Marks.Shatters(_chillTimer > 0f, CurrentHp, MaxHp, IsElite)) { CurrentHp = 0f; ParticleField.Chunks(transform.position, Vector2.up, 12, 180f, 5f, new Color(0.7f, 0.95f, 1f), Color.white, 0.11f, 0.5f, 1.4f, 3.6f); }
            bool lethal = CurrentHp <= 0f;
            _blow = _blow * Mathf.Exp(-(Time.time - _blowAt) * 9f) + finalDmg / Mathf.Max(1f, MaxHp) * (isCrit ? 1.5f : 1f) + knockback * 0.006f;
            _blowAt = Time.time;
            HitFeedback(hitDir, finalDmg, isCrit, lethal);

            if (ProceduralAudioManager.Instance != null)
                {
                if (isCrit) ProceduralAudioManager.Instance.PlaySfx("crit_hit", 0.45f, Random.Range(0.92f, 1.10f));
                ProceduralAudioManager.Instance.PlayBody(Definition, isCrit ? 0.3f : 0.45f);
            }

            if (VfxManager.Instance != null)
            {
                Color txtCol = isCrit ? new Color(1f, 0.88f, 0.22f) : Color.white;
                VfxManager.Instance.SpawnFloatingText(transform.position, isCrit ? $"{finalDmg:F0}!" : $"{finalDmg:F0}", txtCol, isCrit ? 1.2f : 0.9f, 0.55f);
            }

            TryElementReaction(p1);
            if (p2 != p1) TryElementReaction(p2);

            if (CurrentHp <= 0f)
                Die(hitDir);
            else Badge?.Struck(hitDir);
        }

        /// <summary>打中的手感：闪白、被打歪、朝子弹来向喷出火花；暴击和击杀再加一瞬间的顿帧和镜头推力。</summary>
        private void HitFeedback(Vector2 hitDir, float dmg, bool crit, bool lethal)
        {
            Vector2 dir = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : Vector2.zero;
            float share = Mathf.Clamp01(dmg / Mathf.Max(1f, MaxHp * 0.35f));
            _motion.Hit(dir, 0.55f + share + (crit ? 0.6f : 0f));
            _rig.Hit(0.6f + share);
            _hitPause = Mathf.Max(_hitPause, IsElite ? 0.02f : 0.05f);

            Vector2 at = (Vector2)transform.position - dir * (HitRadius * 0.55f);
            Color spark = Color.Lerp(Definition.EyeOrCoreColor, new Color(1f, 0.9f, 0.6f), 0.5f);
            int n = Mathf.RoundToInt(Mathf.Lerp(3f, 8f, share)) + (crit ? 6 : 0);
            ParticleField.Sparks(at, dir == Vector2.zero ? Vector2.up : -dir, n, dir == Vector2.zero ? 180f : 58f, crit ? 9f : 6f, crit ? new Color(1f, 0.86f, 0.3f) : spark, crit ? 0.075f : 0.055f, crit ? 0.28f : 0.18f);
            if (dir != Vector2.zero) CameraRig2D.Instance?.Kick(dir, crit ? 0.07f : 0.018f);
            if (lethal) GameFeel.HitStop(IsElite ? 0.09f : 0.045f);
            else if (crit) GameFeel.HitStop(0.035f);
        }

        /// <summary>阵亡：白色剪影胀开消散，身体碎成带颜色的木屑飞向子弹去的方向，落地弹两下。</summary>
        private float _blow, _blowAt; // 眼前这一瞬间挨得有多重：散弹几颗一起算，连射攒不起来
        private bool _flung;

        /// <summary>最近一只倒下的怪在哪，清场的演出从那里散开。</summary>
        public static Vector2 LastFall { get; private set; }

        private void DeathBurst(Vector2 dir)
        {
            float big = IsElite ? 1.6f : 1f;
            Vector2 p = transform.position, d = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector2.up;
            float spread = dir.sqrMagnitude > 0.001f ? 62f : 180f;
            // 挨了重的一下就整个飞出去，落地再散架
            if (_blow > 0.42f && !IsElite && !Rooted && dir.sqrMagnitude > 0.001f && CorpseFling.Take(_rig, this, d, Mathf.Lerp(8.5f, 14.5f, Mathf.Clamp01(_blow - 0.42f))))
            {
                _flung = true;
                ParticleField.Sparks(p, d, 8, 40f, 9f, Definition.EyeOrCoreColor, 0.07f, 0.26f);
                CameraRig2D.Instance?.Kick(d, 0.08f);
                return;
            }
            MobStuff.Mark(Definition, p + Vector2.down * 0.34f, transform.lossyScale.x * (IsElite ? 1.35f : 1f));
            _rig.Shatter(d * (dir.sqrMagnitude > 0.001f ? 3.4f : 0.4f), IsElite ? 1.5f : 1f);
            ParticleField.Chunks(p, d, Mathf.RoundToInt(7 * big), spread, 5.2f * big, Definition.BodyColor, Color.Lerp(Definition.BodyColor, Color.black, 0.55f), 0.15f * big, 0.45f, 1.5f, 3.6f);
            ParticleField.Chunks(p, d, Mathf.RoundToInt(5 * big), spread, 4.4f, Definition.EyeOrCoreColor, Color.white, 0.09f, 0.55f, 1.0f, 4.2f);
            ParticleField.Sparks(p, d, Mathf.RoundToInt(9 * big), 180f, 8f, Definition.EyeOrCoreColor, 0.07f, 0.30f);
            ParticleField.Dust(p + Vector2.down * 0.4f, d, 6, 180f, 1.8f, new Color(0.45f, 0.42f, 0.46f, 0.8f), 0.15f);
            CameraRig2D.Instance?.Kick(d, 0.06f * big);
            if (IsElite) CameraRig2D.Instance?.AddShake(0.22f);
            AtmosphereController.Flash(p, Color.Lerp(Definition.EyeOrCoreColor, Color.white, 0.3f), 3.2f * big, 1.1f, 0.18f);
        }

        private float _shield; // 盾还能挡多少

        /// <summary>盾被打碎：愣一下，之后正面也打得动了。</summary>
        private void BreakShield(Vector2 dir)
        {
            ApplyStun(1.1f);
            _knock = dir.normalized * 6f;
            _rig.Hit(1.8f);
            ParticleField.Chunks((Vector2)transform.position - dir.normalized * 0.4f, -dir, 14, 80f, 5.4f, new Color(0.72f, 0.74f, 0.82f), new Color(0.40f, 0.36f, 0.44f), 0.15f, 0.55f, 1.6f, 3.8f);
            VfxManager.Instance?.SpawnShockwave(transform.position, 0.2f, 1.7f, new Color(0.85f, 0.9f, 1f), 0.24f, 0.1f);
            VfxManager.Instance?.SpawnFloatingText(transform.position, "破盾!", new Color(1f, 0.88f, 0.4f), 1.1f);
            ProceduralAudioManager.Instance?.PlaySfx("crit_hit", 0.7f, 0.6f);
            GameFeel.HitStop(0.04f);
        }

        private float _nextReactionAt;

        /// <summary>元素反应：两种状态在同一目标身上相遇时触发，让双枪、技能与圣物的元素互相配合。</summary>
        private void TryElementReaction(PayloadEffect incoming)
        {
            if (incoming == PayloadEffect.None || IsDead || Time.time < _nextReactionAt) return;
            ProjectileManager pm = ProjectileManager.Instance;
            if (pm == null) return;

            bool burn = _burnTimer > 0f, chill = _chillTimer > 0f, volt = incoming == PayloadEffect.VoltShock;
            float power = (PlayerController.Instance != null ? PlayerController.Instance.GetGlobalDamageMultiplier() : 1f) * Marks.ReactionPower, reach = Marks.ReactionReach;
            Vector2 pos = transform.position;
            string label;
            Color col;

            if (burn && chill)
            {
                label = "冰火迸裂"; col = new Color(1f, 0.72f, 0.45f);
                BeginReaction();
                _burnTimer = _chillTimer = 0f;
                pm.DamageEnemiesInRadius(pos, 2.0f * reach, 30f * power, PayloadEffect.None);
            }
            else if (burn && _sporeInfected)
            {
                label = "孢燃连爆"; col = new Color(0.72f, 1f, 0.35f);
                BeginReaction();
                _burnTimer = 0f; _sporeInfected = false;
                pm.DamageEnemiesInRadius(pos, 2.6f * reach, 42f * power, PayloadEffect.None);
            }
            else if (volt && chill)
            {
                label = "超导碎甲"; col = new Color(0.50f, 0.92f, 1f);
                BeginReaction();
                _sunderStacks = Mathf.Min(6, _sunderStacks + 3);
                ApplyStun(0.8f);
            }
            else if (volt && _blindTimer > 0f)
            {
                label = "墨雷敕令"; col = new Color(0.72f, 0.62f, 1f);
                BeginReaction();
                pm.TriggerChainLightning(pos, 22f * power, 4, col);
            }
            else return;

            VfxManager.Instance?.SpawnShockwave(pos, 0.2f, 2.2f, col, 0.28f, 0.16f);
            VfxManager.Instance?.SpawnFloatingText(pos + Vector2.up * 0.5f, label, col, 1.25f, 0.9f);
            AtmosphereController.Flash(pos, col, 4.5f, 1.6f, 0.3f);
        }

        private void BeginReaction() => _nextReactionAt = Time.time + 1f;

        private void ApplyPayloadTag(PayloadEffect p, Vector2 hitDir, float kb)
        {
            switch (p)
            {
                case PayloadEffect.IgniteBurn: _burnTimer = 3.0f; break;
                case PayloadEffect.FrostChill:
                case PayloadEffect.TimeDilation: _chillTimer = 3.0f; break;
                case PayloadEffect.InkBlind: _blindTimer = 3.5f; break;
                case PayloadEffect.ArmorSunder: _sunderStacks = Mathf.Min(6, _sunderStacks + 1); break;
                case PayloadEffect.SporeInfect: _sporeInfected = true; break;
                case PayloadEffect.TransmuteGold: _goldTransmute = true; break;
                case PayloadEffect.VampiricLeech: _vampiricMarked = true; break;
                case PayloadEffect.GravityPull:
                    if (ProjectileManager.Instance != null)
                    {
                        for (int i = 0; i < ActiveEnemies.Count; i++)
                        {
                            var o = ActiveEnemies[i];
                            if (o != null && o != this && ((Vector2)o.transform.position - (Vector2)transform.position).sqrMagnitude < 9f)
                                o.TryMove(o.transform.position, ((Vector2)transform.position - (Vector2)o.transform.position) * 0.18f);
                        }
                    }
                    break;
            }
        }

        private void Die(Vector2 lastHitDir)
        {
            if (IsDead) return;
            IsDead = true;
            ActiveEnemies.Remove(this);

            LastFall = transform.position;
            if (_plunged) _rig.Drop(lastHitDir);
            else DeathBurst(lastHitDir);
            if (_plunged) ProceduralAudioManager.Instance?.PlaySfx("mob_fall", 0.8f);
            else if (_flung) ProceduralAudioManager.Instance?.PlaySfx("fling", 0.6f, Random.Range(0.92f, 1.1f));
            else ProceduralAudioManager.Instance?.PlayDeath(Definition, 0.55f);
            Marks.FoeDied(this, _burnTimer > 0f, _plunged);
            GunPairs.FoeDied(this, _plunged);

            // 分裂母体亡语：分裂2只迅捷子体
            if (Definition.Archetype == MonsterArchetype.SplitterMother && !IsMiniSplit && OwnerRoom != null && !_plunged)
            {
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 sp = transform.position + new Vector3(k * 0.55f, 0.2f, 0f);
                    if (!OwnerRoom.IsMonsterBlockedAtWorld(sp))
                        Spawn(Definition, sp, OwnerRoom, false, true);
                }
            }

            // 晶爆狂徒亡语：八向弹幕环
            if (Definition.Archetype == MonsterArchetype.VolatileKamikaze && !_plunged)
                FireRing(transform.position, 8, Definition.BulletSpeed * 0.9f);

            // 击破狂暴图腾：反噬震晕全场怪物1.2秒！
            if (Definition.Archetype == MonsterArchetype.BufferTotem)
            {
                for (int i = 0; i < ActiveEnemies.Count; i++)
                    if (ActiveEnemies[i] != null) ActiveEnemies[i].ApplyStun(1.25f);
                if (VfxManager.Instance != null)
                    VfxManager.Instance.SpawnFloatingText(transform.position, "图腾反噬·全场震晕!", Color.yellow, 1.1f);
            }

            // 亡语追踪孢子
            if (_sporeInfected && ProjectileManager.Instance != null)
            {
                for (int s = 0; s < 3; s++)
                {
                    float a = s * 120f * Mathf.Deg2Rad;
                    ProjectileManager.Instance.SpawnPlayerProjectile(
                        transform.position, new Vector2(Mathf.Cos(a), Mathf.Sin(a)),
                        14f, 11f, PayloadEffect.SporeInfect, new Color(0.65f, 1f, 0.4f),
                        0, 0, true, FirePattern.HomingSwarm, 1f, 0.05f, true);
                }
            }

            // 寒冰碎裂破片
            if (_chillTimer > 0f && ProjectileManager.Instance != null)
            {
                for (int s = 0; s < 4; s++)
                {
                    float a = s * 90f * Mathf.Deg2Rad;
                    ProjectileManager.Instance.SpawnPlayerProjectile(
                        transform.position, new Vector2(Mathf.Cos(a), Mathf.Sin(a)),
                        15f, 9f, PayloadEffect.FrostChill, new Color(0.45f, 0.9f, 1f),
                        0, 0, false, FirePattern.SinglePrecision, 1f, 0f, true);
                }
            }

            // 掉落铸币与特殊战利品
            if (GameManager.Instance != null)
            {
                int shards = Balance.MobCoins(IsElite, IsMiniSplit, OwnerRoom != null ? OwnerRoom.Chamber : ChamberId.AshenFoundry) * (_goldTransmute ? 2 : 1);
                if (_goldTransmute && shards == 0 && Random.value < 0.35f) shards = 1;
                if (shards > 0) GameManager.Instance.AddCrucibleShards(shards, transform.position);
                GameManager.Instance.RecordMonsterKill(Definition.Id, transform.position);
                if (Badge != null) Codex.Light(Shelf.Mob, Codex.CrestBase + (int)Badge.Kind, transform.position + Vector3.up * 0.4f);

                if (_vampiricMarked && Random.value < 0.14f && PlayerController.Instance != null)
                {
                    PlayerController.Instance.AddArmor(1);
                    if (VfxManager.Instance != null)
                        VfxManager.Instance.SpawnFloatingText(transform.position, "+1 汲魂护甲!", Color.cyan, 1.05f);
                }

                // 老饕厨神被动：击杀精英怪有几率烹出热汤回半心
                if (IsElite && PlayerController.Instance != null && PlayerController.Instance.ClassDef.Id == 7 && Random.value < 0.45f)
                {
                    PlayerController.Instance.HealHalfHearts(1);
                    if (VfxManager.Instance != null)
                        VfxManager.Instance.SpawnFloatingText(transform.position, "鲜汤进补 +半心!", new Color(1f, 0.45f, 0.55f), 1.1f);
                }
            }

            if (OwnerRoom != null)
                OwnerRoom.NotifyEnemyCleared();

            Destroy(gameObject);
        }

        private static Vector2 RotateVec(Vector2 v, float rad)
        {
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
