using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CrucibleOfEchoes
{
    [System.Serializable]
    public class WeaponRuntimeInstance
    {
        public WeaponDefinition Def;
        public int CurrentMag;
        public int ReserveAmmo; // -1 无限
        public int ForgeUpgradeLevel;

        public WeaponRuntimeInstance(WeaponDefinition def)
        {
            Def = def;
            CurrentMag = Mathf.Max(1, def.MagazineSize);
            ReserveAmmo = def.Reserve;
            ForgeUpgradeLevel = 0;
        }
    }

    /// <summary>
    /// 2D双摇杆/键鼠拾烬者角色控制器：
    /// 集成：多武器携行切换、双器宿命共鸣(Synergy)、相位折跃冲刺+残影汲弹折射、完美主动装填(Active Reload)、
    /// 280种被动饰品实时属性聚合、70种主动法器技能释放与伴生器灵宠自动护驾！
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        public DiverClassDefinition ClassDef;
        public int MaxHalfHearts = 6;
        public int CurrentHalfHearts = 6;
        public int ArmorPlates = 1;

        public float CinderCharge = 50f;
        public const float MaxCinderCharge = 100f;

        public readonly List<WeaponRuntimeInstance> Arsenal = new List<WeaponRuntimeInstance>();
        public int ActiveWeaponIndex;
        public SynergyDefinition ActiveSynergy;

        public readonly List<RelicDefinition> PassiveRelics = new List<RelicDefinition>();
        public RelicDefinition ActiveRelic;
        public float ActiveRelicCharge;
        public int JunkCount;

        // 永久神龛/祭坛增益
        public float BonusDamageMultiplier = 1f;
        public float BonusEchoDuration;
        public int BonusEchoShards;

        // 装填与冲刺状态
        public bool IsReloading;
        public float ReloadProgress;
        public bool ReloadAttemptedThisCycle;
        private float _perfectReloadBuffTimer;

        public bool IsDashing { get; private set; }
        /// <summary>踩空了，正在往下掉。</summary>
        public bool IsFalling => _fall > 0f;
        private float _fall, _leap = 1f;
        private Vector2 _ledge;
        private const float FallTime = 0.62f;

        public bool IsInvulnerable => IsDashing || IsFalling || _mercyInvulnTimer > 0f || GodModeSandbox;
        public bool GodModeSandbox;

        private const float DashDuration = 0.38f;
        private const float DashDistance = 3.7f;
        private const float DashBufferTime = 0.16f; // 提前按下翻滚也算数，落地立刻接上
        private float _dashBuffer;
        private Vector2 _moveVel;
        private float _dashTimer;
        private float _dashCooldownTimer;
        private Vector2 _dashDirection;
        private float _afterimageTimer;
        private float _mercyInvulnTimer;
        private float _fireCooldown;
        private float _gatlingSpinFactor;
        private int _rhythmShotCounter;
        private float _infiniteAmmoBuffTimer;
        private Vector2 _externalPush;

        private SpriteRenderer _shadowSr;
        /// <summary>角色的骨架动画：走跑、翻滚、持枪姿势都由它摆。</summary>
        public ActorRig Rig { get; private set; }
        private Light2D _muzzleLight;
        private float _muzzleGlow;

        private class FamiliarOrb
        {
            public GameObject Go;
            public int TypeId;
            public float FireTimer;
            public float BlockCooldown;
            public PetSprite Look;
        }
        private readonly List<FamiliarOrb> _familiars = new List<FamiliarOrb>();

        // 聚合饰品属性缓存
        private float _relicDmgPct;
        private float _relicFireRatePct;
        private float _relicMovePct;
        private float _relicReloadPct;
        private float _relicCritBonus;
        private int _relicExtraPellets;
        private int _relicExtraBounce;
        private int _relicExtraPierce;
        private float _relicProjSize = 1f;
        private float _relicEchoDur;
        private int _relicEchoShards;
        private int _relicCoolness;
        private bool _relicHoming;
        private PayloadEffect _relicBonusPayload;

        public WeaponRuntimeInstance CurrentWeapon => Arsenal.Count > 0 ? Arsenal[Mathf.Clamp(ActiveWeaponIndex, 0, Arsenal.Count - 1)] : null;
        /// <summary>背包里的搭档优先；没有就是下一把。</summary>
        public WeaponRuntimeInstance SecondaryWeapon => Partner() ?? (Arsenal.Count > 1 ? Arsenal[(ActiveWeaponIndex + 1) % Arsenal.Count] : null);

        private WeaponRuntimeInstance Partner()
        {
            int mate = CurrentWeapon != null ? GunPairs.Mate(CurrentWeapon.Def.Id) : 0;
            if (mate > 0) foreach (WeaponRuntimeInstance w in Arsenal) if (w.Def.Id == mate) return w;
            return null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // 脚下椭圆形像素投影（翻滚腾空时投影贴地缩放，角色身体产生真实抛物线腾空感！）
            GameObject shadowGo = new GameObject("FootShadow");
            shadowGo.transform.SetParent(transform);
            shadowGo.transform.localPosition = new Vector3(0f, -0.48f, 0f);
            _shadowSr = shadowGo.AddComponent<SpriteRenderer>();
            _shadowSr.sprite = PixelArtFactory.GetShadowOvalSprite();
            _shadowSr.sortingOrder = SortingOrders.Shadow;

            _muzzleLight = AtmosphereController.CreateCarried(transform, 3.4f);

            Skill = gameObject.AddComponent<HeroSkillController>();
            gameObject.AddComponent<HeroVoice>();
        }

        public HeroSkillController Skill { get; private set; }

        public void InitializeForClass(DiverClassDefinition cls, int metaBonusHalfHearts, float metaDmgBonus, int metaStartShards)
        {
            ClassDef = cls;
            Arsenal.Clear();
            PassiveRelics.Clear();
            ClearFamiliars();
            ActiveRelic = null;
            ActiveRelicCharge = 0f;
            JunkCount = 0;
            BonusDamageMultiplier = 1f + metaDmgBonus;
            BonusEchoDuration = 0f;
            BonusEchoShards = 0;
            CinderCharge = 50f;
            IsReloading = false;

            MaxHalfHearts = cls.MaxHalfHearts + metaBonusHalfHearts;
            CurrentHalfHearts = MaxHalfHearts;
            ArmorPlates = cls.StartingArmor;
            _fall = 0f;

            GameManager.Instance.AstralKeys = cls.StartingKeys;
            GameManager.Instance.CrucibleShards = cls.StartingShards + metaStartShards;
            GameManager.Instance.EntropyCurse = cls.Id == 8 ? 2 : 0;

            if (Rig != null) Destroy(Rig.gameObject);
            _shownWeapon = null;
            Rig = ActorRig.Create(transform, HeroRoster.Find(cls.Id) != null ? $"hero_{cls.Id}" : "hero_0", SortingOrders.ActorBase + 2);
            _moveVel = Vector2.zero;
            IsDashing = false;

            if (cls.Id == 9)
            {
                // 混沌幻变体：随机开局神装
                AcquireWeapon(WeaponCatalog.Get(Random.Range(1, 9)), true);
                AcquireWeapon(WeaponCatalog.RollByRarity(RarityTier.B_Jade, RarityTier.A_Crimson), true);
                AcquireRelic(RelicCatalog.RollRelic(RarityTier.C_Cobalt, RarityTier.A_Crimson, false), true);
                AcquireRelic(RelicCatalog.RollRelic(RarityTier.C_Cobalt, RarityTier.A_Crimson, true), true);
            }
            else
            {
                if (cls.StarterInfiniteWeaponId > 0)
                    AcquireWeapon(WeaponCatalog.Get(cls.StarterInfiniteWeaponId), true);
                if (cls.StarterSecondaryWeaponId > 0)
                    AcquireWeapon(WeaponCatalog.Get(cls.StarterSecondaryWeaponId), true);
                if (cls.StarterRelicId > 0)
                    AcquireRelic(RelicCatalog.Get(cls.StarterRelicId), true);
                if (cls.StarterActiveRelicId > 0)
                    AcquireRelic(RelicCatalog.Get(cls.StarterActiveRelicId), true);
            }

            if (cls.Id == 6) AddFamiliarCompanion(6); // 菌语猎手共生孢子宠

            ActiveWeaponIndex = 0;
            RecalculateStatsAndSynergy();
        }

        // ---------------------------------------------------------------- 存档
        [System.Serializable] public class PackedGun { public int Id, Mag, Reserve, Forge; }

        /// <summary>主角身上带着的一切。</summary>
        [System.Serializable]
        public class Pack
        {
            public int MaxHalf, Half, Armor, Junk, EchoShards, Gun, Relic = -1;
            public float Cinder, RelicCharge, Damage = 1f, EchoTime;
            public List<PackedGun> Guns = new List<PackedGun>();
            public List<int> Relics = new List<int>(), Pets = new List<int>();

            /// <summary>枪和法器都还认得出来，才算一份好档。</summary>
            public bool Sound()
            {
                if (MaxHalf <= 0 || Half <= 0 || Guns.Count == 0) return false;
                foreach (PackedGun g in Guns) if (WeaponCatalog.Get(g.Id).Id != g.Id) return false;
                foreach (int r in Relics) if (RelicCatalog.Get(r).Id != r) return false;
                return Relic < 0 || RelicCatalog.Get(Relic).Id == Relic;
            }
        }

        public Pack PackUp()
        {
            var k = new Pack
            {
                MaxHalf = MaxHalfHearts, Half = CurrentHalfHearts, Armor = ArmorPlates, Junk = JunkCount, EchoShards = BonusEchoShards, Gun = ActiveWeaponIndex,
                Relic = ActiveRelic != null ? ActiveRelic.Id : -1, Cinder = CinderCharge, RelicCharge = ActiveRelicCharge, Damage = BonusDamageMultiplier, EchoTime = BonusEchoDuration
            };
            foreach (WeaponRuntimeInstance w in Arsenal) k.Guns.Add(new PackedGun { Id = w.Def.Id, Mag = w.CurrentMag, Reserve = w.ReserveAmmo, Forge = w.ForgeUpgradeLevel });
            foreach (RelicDefinition r in PassiveRelics) k.Relics.Add(r.Id);
            foreach (FamiliarOrb f in _familiars) k.Pets.Add(f.TypeId);
            return k;
        }

        /// <summary>照原样放回去。拿到法器时加的心、护甲和熵咒都已经在数里，不能再加一遍。</summary>
        public void Unpack(Pack k)
        {
            MaxHalfHearts = k.MaxHalf;
            CurrentHalfHearts = k.Half;
            ArmorPlates = k.Armor;
            JunkCount = k.Junk;
            BonusEchoShards = k.EchoShards;
            BonusEchoDuration = k.EchoTime;
            BonusDamageMultiplier = k.Damage;
            CinderCharge = k.Cinder;
            Arsenal.Clear();
            foreach (PackedGun g in k.Guns)
            {
                WeaponDefinition def = WeaponCatalog.Get(g.Id);
                ProceduralAudioManager.Warm(def);
                Arsenal.Add(new WeaponRuntimeInstance(def) { CurrentMag = g.Mag, ReserveAmmo = g.Reserve, ForgeUpgradeLevel = g.Forge });
            }
            ActiveWeaponIndex = Mathf.Clamp(k.Gun, 0, Arsenal.Count - 1);
            PassiveRelics.Clear();
            foreach (int r in k.Relics) PassiveRelics.Add(RelicCatalog.Get(r));
            ActiveRelic = k.Relic < 0 ? null : RelicCatalog.Get(k.Relic);
            ActiveRelicCharge = k.RelicCharge;
            ClearFamiliars();
            foreach (int t in k.Pets) AddFamiliarCompanion(t);
            RecalculateStatsAndSynergy();
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.IsPaused)
                return;
            bool playableState = GameManager.Instance.IsInRun || GameManager.Instance.State == GameManager.AppScreenState.TitleSanctuary;
            if (!playableState) return;
            if (GameHUD.Instance != null && (GameHUD.Instance.IsDialogueOpen || GameHUD.Instance.IsSceneTransitioning || GameHUD.Instance.ShowCodexOverlay))
            {
                _moveVel = Vector2.zero;
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f || Rig == null) return;
            if (_mercyInvulnTimer > 0f)
            {
                _mercyInvulnTimer -= dt;
                Rig.TintColor = (Mathf.FloorToInt(_mercyInvulnTimer * 14f) % 2 == 0) ? new Color(1f, 0.62f, 0.62f, 0.55f) : Color.white;
            }
            else Rig.TintColor = Color.white;

            _muzzleGlow = Mathf.MoveTowards(_muzzleGlow, 0f, dt * 16f);
            if (_muzzleLight != null) _muzzleLight.intensity = _muzzleGlow;

            if (_perfectReloadBuffTimer > 0f) _perfectReloadBuffTimer -= dt;
            if (_infiniteAmmoBuffTimer > 0f) _infiniteAmmoBuffTimer -= dt;
            if (_dashCooldownTimer > 0f) _dashCooldownTimer -= dt;
            if (_fireCooldown > 0f) _fireCooldown -= dt;

            Rig.transform.localScale = Vector3.one * (Room != null ? Balance.HeroSize : 1f); // 圣所里和其他人站在一起，不缩
            if (IsFalling) { TickFall(dt); return; }
            HandleMovementAndDash(dt);
            if (IsFalling) return;
            Marks.Tick(this, dt);
            GunPairs.Tick(dt);
            HandleAimAndWeapons(dt);
            HandleActionHotkeys();
            UpdateFamiliars(dt);
        }

        private void HandleMovementAndDash(float dt)
        {
            Vector2 moveInput = ReadMoveInput();

            // 相位折跃冲刺 (Space 或 鼠标右键)；冷却没好时先记下按键，好了自动触发
            _dashBuffer = WasDashPressed() ? DashBufferTime : _dashBuffer - dt;
            if (!IsDashing && _dashCooldownTimer <= 0f && _dashBuffer > 0f)
            {
                _dashBuffer = 0f;
                StartPhaseDash(moveInput);
            }

            float curseBonusSpd = ClassDef.Id == 8 ? GameManager.Instance.EntropyCurse * 0.04f : 0f;
            float runSpeed = 6.2f * ClassDef.MoveSpeedMult * (1f + _relicMovePct + curseBonusSpd);

            Vector2 velocity;
            if (IsDashing)
            {
                float before = DashTravel(1f - _dashTimer / DashDuration);
                _dashTimer -= dt;
                float progress = Mathf.Clamp01(1f - _dashTimer / DashDuration);
                // 位移按一条平滑曲线走：起跳最快，落地前收住，没有突然变速；帧率高低走的距离都一样
                velocity = _dashDirection * ((DashTravel(progress) - before) * DashDistance * _leap / dt);
                Rig.SetRoll(progress);

                _afterimageTimer -= dt;
                if (_afterimageTimer <= 0f && progress < 0.8f)
                {
                    _afterimageTimer = 0.052f;
                    HeroKit kit = HeroRoster.Find(ClassDef.Id);
                    Color c = kit != null ? kit.Theme : new Color(0.55f, 0.95f, 1f);
                    c.a = 0.42f;
                    Rig.LeaveGhost(c, 0.24f);
                }

                if (_dashTimer <= 0f)
                {
                    IsDashing = false;
                    Rig.EndRoll();
                    if (Room != null && Room.HoleAt(Foot(transform.position)) && !Catch()) { StartFall(); return; }
                    Marks.Landed(this, EchoSeconds, _relicEchoShards + BonusEchoShards, CurrentWeapon?.Def);
                    // 落地后带着惯性滑进跑步，不会顿住
                    _moveVel = _dashDirection * runSpeed;
                    Vector2 foot = transform.position + Vector3.down * 0.46f;
                    var dust = new Color(0.55f, 0.50f, 0.50f, 0.85f);
                    ParticleField.Dust(foot, _dashDirection, 7, 55f, 2.4f, dust, 0.13f);
                    ParticleField.Dust(foot, -_dashDirection, 5, 80f, 1.4f, dust, 0.11f);
                    CameraRig2D.Instance?.Kick(Vector2.down, 0.05f);
                }
            }
            else
            {
                // 约 0.08 秒加到全速，0.06 秒刹住：跟手，但不再是瞬移式的起停
                bool pushing = moveInput.sqrMagnitude > 0.01f;
                _moveVel = Spring.Damp(_moveVel, moveInput * runSpeed, pushing ? 26f : 32f, dt);
                if (!pushing && _moveVel.sqrMagnitude < 0.01f) _moveVel = Vector2.zero;
                FloorRule rule = FloorRule.Now;
                velocity = rule == null ? _moveVel + _externalPush : _moveVel * rule.Pace(transform.position) + rule.Carry(transform.position) + _externalPush;
                _externalPush = Spring.Damp(_externalPush, Vector2.zero, 8f, dt);
            }

            if (_shadowSr != null) _shadowSr.transform.localScale = Vector3.one * (Rig.transform.localScale.x * (1f - Rig.JumpHeight * 0.75f));
            Vector2 from = transform.position;
            ApplyRoomConstrainedMove(velocity * dt);
            // 动画用实际走出的距离驱动，顶着墙跑时脚不会空转
            Rig.Drive(((Vector2)transform.position - from) / dt);
        }

        // ---------------------------------------------------------------- 破洞
        private static RoomController Room => DungeonGenerator.Instance != null && GameManager.Instance != null && GameManager.Instance.IsInRun ? DungeonGenerator.Instance.CurrentRoom : null;
        private static Vector2 Foot(Vector2 body) => body + Vector2.down * RoomController.FootDrop;

        /// <summary>翻滚距离按落点微调：差一点就能到对岸时多滚一点，差一点就冲进洞里时少滚一点。</summary>
        private float Leap(Vector2 dir)
        {
            RoomController r = Room;
            if (r == null) return 1f;
            Vector2 at = Foot(transform.position);
            float[] tries = { 0f, 0.25f, -0.25f, 0.5f, -0.5f, 0.75f, -0.75f, 1f, 1.25f, 1.5f };
            foreach (float d in tries)
            {
                Vector2 to = at + dir * (DashDistance + d);
                if (!r.HoleAt(to + dir * 0.12f) && !r.HoleAt(to - dir * 0.12f)) return (DashDistance + d) / DashDistance;
            }
            return 1f;
        }

        /// <summary>脚尖搭上了边，就站上去。</summary>
        private bool Catch()
        {
            Vector2 pos = transform.position;
            for (float r = 0.15f; r <= 0.62f; r += 0.15f)
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6f;
                    Vector2 to = pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    if (Room.HoleAt(Foot(to)) || DungeonGenerator.Instance.IsSolidAtWorld(to)) continue;
                    transform.position = to;
                    return true;
                }
            return false;
        }

        private void StartFall()
        {
            _fall = FallTime;
            _moveVel = Vector2.zero;
            _externalPush = Vector2.zero;
            IsReloading = false;
            if (_shadowSr != null) _shadowSr.enabled = false;
            Rig.Sink(0f);
            ProceduralAudioManager.Instance?.PlaySfx("hero_fall", 0.9f);
        }

        /// <summary>掉下去之后，从起跳时留下的残影那里回来，丢半颗心；只剩最后半颗时不再扣。</summary>
        private void TickFall(float dt)
        {
            _fall -= dt;
            Rig.Sink(Mathf.Clamp01(1f - _fall / FallTime));
            if (_fall > 0f) return;
            _fall = 0f;
            transform.position = _ledge;
            Rig.Sink(-1f);
            Rig.PopIn();
            if (_shadowSr != null) _shadowSr.enabled = true;
            ParticleField.Sparks(_ledge, Vector2.up, 18, 180f, 6f, new Color(0.5f, 0.95f, 1f), 0.07f, 0.4f);
            VfxManager.Instance?.SpawnShockwave(_ledge, 1.6f, 0.2f, new Color(0.45f, 0.92f, 1f), 0.28f, 0.12f);
            ProceduralAudioManager.Instance?.PlaySfx("dash_phase", 0.8f, 0.8f);
            if (CurrentHalfHearts > 1 || ArmorPlates > 0) TakeDamage(1);
            else _mercyInvulnTimer = 1.25f;
        }

        /// <summary>翻滚位移曲线：0~1 的进度对应走完的比例，斜率在两端之间连续变化。</summary>
        private static float DashTravel(float p)
        {
            p = Mathf.Clamp01(p);
            return 1.18f * p - 0.18f * p * p * p; // 末速约等于跑速，落地无缝接上
        }

        /// <summary>残影能留多久。</summary>
        private float EchoSeconds => (1.7f + _relicEchoDur + BonusEchoDuration) * (ClassDef.Id == 1 ? 1.4f : 1f);

        private void StartPhaseDash(Vector2 moveInput)
        {
            IsDashing = true;
            _dashTimer = DashDuration;
            _afterimageTimer = 0f;
            _dashCooldownTimer = 0.56f * ClassDef.EchoCooldownMult * (Vows.On(Vow.Heavy) ? 1.4f : 1f);

            Vector2 aimDir = GetAimDirection();
            _dashDirection = moveInput.sqrMagnitude > 0.04f ? moveInput.normalized : aimDir;
            _ledge = transform.position;
            _leap = Leap(_dashDirection);
            Rig.BeginRoll(_dashDirection);
            ParticleField.Dust(transform.position + Vector3.down * 0.46f, -_dashDirection, 8, 38f, 3.0f, new Color(0.55f, 0.50f, 0.50f, 0.85f), 0.12f);
            CameraRig2D.Instance?.Kick(_dashDirection, 0.06f);

            ProceduralAudioManager.Instance?.PlaySfx("dash_phase", 0.75f);

            // 在起跳原点剥离一具【相位残影信标 (Echo Husk)】！
            WeaponDefinition w = CurrentWeapon?.Def;
            int extra = _relicEchoShards + BonusEchoShards;
            EchoHusk.Spawn(transform.position, EchoSeconds, extra,
                w != null ? w.Family : WeaponFamily.AstralLoom,
                w != null ? w.Payload : PayloadEffect.EchoRefract);
        }

        private void ApplyRoomConstrainedMove(Vector2 delta)
        {
            DungeonGenerator dg = DungeonGenerator.Instance;
            Vector2 pos = transform.position;
            if (dg == null)
            {
                transform.position = pos + delta;
                return;
            }
            // 走路会在洞边停住，只有翻滚能越过去
            RoomController room = IsDashing ? null : Room;
            if (room != null && room.HoleAt(Foot(pos))) room = null;
            Vector2 tryX = new Vector2(pos.x + delta.x, pos.y);
            if (!dg.IsSolidAtWorld(tryX) && (room == null || !room.HoleAt(Foot(tryX)))) pos.x = tryX.x;
            Vector2 tryY = new Vector2(pos.x, pos.y + delta.y);
            if (!dg.IsSolidAtWorld(tryY) && (room == null || !room.HoleAt(Foot(tryY)))) pos.y = tryY.y;
            // 擦着柱角、门框、洞沿走时，自己往空的那边让一点，不会被一个角挂住
            if (!IsDashing)
            {
                float want = delta.magnitude, eps = want * 0.2f;
                bool stuckX = Mathf.Abs(delta.x) > eps && pos.x != tryX.x && Mathf.Abs(delta.y) < want * 0.35f;
                bool stuckY = Mathf.Abs(delta.y) > eps && pos.y != tryY.y && Mathf.Abs(delta.x) < want * 0.35f;
                if (stuckX != stuckY)
                {
                    Vector2 go = stuckX ? new Vector2(Mathf.Sign(delta.x) * 0.12f, 0f) : new Vector2(0f, Mathf.Sign(delta.y) * 0.12f), side = stuckX ? Vector2.up : Vector2.right;
                    for (float r = 0.12f; r <= CornerSlip; r += 0.1f)
                    {
                        float s = Free(dg, room, pos + side * r) && Free(dg, room, pos + side * r + go) ? 1f : Free(dg, room, pos - side * r) && Free(dg, room, pos - side * r + go) ? -1f : 0f;
                        if (s == 0f) continue;
                        Vector2 slip = pos + side * (s * Mathf.Min(want * 0.9f, r));
                        if (Free(dg, room, slip)) pos = slip;
                        break;
                    }
                }
            }
            transform.position = pos;
        }

        private const float CornerSlip = 0.42f;
        private static bool Free(DungeonGenerator dg, RoomController room, Vector2 at) => !dg.IsSolidAtWorld(at) && (room == null || !room.HoleAt(Foot(at)));

        private WeaponRuntimeInstance _shownWeapon;

        private void HandleAimAndWeapons(float dt)
        {
            Vector2 aimDir = GetAimDirection();
            WeaponRuntimeInstance wpn = CurrentWeapon;
            if (wpn != _shownWeapon)
            {
                Rig.SetWeapon(wpn?.Def, _shownWeapon != null);
                _shownWeapon = wpn;
            }
            Rig.AimDir = aimDir;
            Rig.Firing = wpn != null && IsFireHeld() && !IsReloading;
            Rig.Reload = IsReloading ? Mathf.Clamp01(ReloadProgress) : -1f;
            if (wpn == null) return;

            // 主动装填进度与黄金完美节点判定
            if (IsReloading)
            {
                float reloadSpd = (1f + _relicReloadPct + (ClassDef.Id == 0 ? 0.15f : 0f));
                ReloadProgress += (dt / Mathf.Max(0.25f, wpn.Def.ReloadTime)) * reloadSpd;

                if (WasReloadPressed() && !ReloadAttemptedThisCycle)
                {
                    ReloadAttemptedThisCycle = true;
                    if (ReloadProgress >= 0.34f && ReloadProgress <= 0.64f)
                    {
                        CompleteReload(wpn, true);
                        return;
                    }
                }

                if (ReloadProgress >= 1f)
                    CompleteReload(wpn, false);
                return;
            }

            if (WasReloadPressed() && wpn.CurrentMag < wpn.Def.MagazineSize && (wpn.ReserveAmmo != 0))
            {
                BeginReload();
                return;
            }

            bool firing = IsFireHeld();
            if (firing)
            {
                _gatlingSpinFactor = Mathf.MoveTowards(_gatlingSpinFactor, 1f, dt * 0.85f);
                if (_fireCooldown <= 0f)
                {
                    if (wpn.CurrentMag <= 0 && _infiniteAmmoBuffTimer <= 0f && !Skill.Overdriven)
                    {
                        if (wpn.ReserveAmmo == 0)
                        {
                            VfxManager.Instance?.SpawnFloatingText(transform.position, "弹药耗尽! 已切回配枪", Color.yellow, 0.9f, icon: "ammo!");
                            SwitchWeapon(0);
                        }
                        else
                        {
                            BeginReload();
                        }
                    }
                    else
                    {
                        FireCurrentWeapon(wpn, aimDir);
                    }
                }
            }
            else
            {
                _gatlingSpinFactor = Mathf.MoveTowards(_gatlingSpinFactor, 0f, dt * 1.5f);
            }
        }

        private void BeginReload()
        {
            IsReloading = true;
            ReloadProgress = 0f;
            ReloadAttemptedThisCycle = false;
        }

        private void CompleteReload(WeaponRuntimeInstance wpn, bool perfect)
        {
            IsReloading = false;
            int need = wpn.Def.MagazineSize - wpn.CurrentMag;
            if (wpn.ReserveAmmo < 0)
            {
                wpn.CurrentMag = wpn.Def.MagazineSize;
            }
            else
            {
                int take = Mathf.Min(need, wpn.ReserveAmmo);
                wpn.CurrentMag += take;
                wpn.ReserveAmmo -= take;
            }

            Marks.Reloaded(wpn, perfect);
            ProceduralAudioManager.Instance?.PlaySfx("reload_ok", 0.7f, perfect ? 1.25f : 1.0f);
            Rig?.Kick(perfect ? 0.55f : 0.3f, Color.clear);
            Reticle.Reloaded(perfect);
            if (perfect) { HeroVoice.Cry(HeroVoice.Cue.Perfect); Rig?.White(0.06f); ParticleField.Sparks(Rig.EjectWorld, Vector2.up, 10, 120f, 4.5f, new Color(1f, 0.86f, 0.3f), 0.06f, 0.3f); }
            if (perfect)
            {
                _perfectReloadBuffTimer = 4.0f;
                VfxManager.Instance?.SpawnFloatingText(transform.position, "★完美装填! 射速暴击提升!", new Color(1f, 0.9f, 0.25f), 1.05f);
            }
        }

        private void FireCurrentWeapon(WeaponRuntimeInstance wpn, Vector2 aimDir)
        {
            WeaponDefinition def = wpn.Def;
            bool spentLast = false;
            if (_infiniteAmmoBuffTimer <= 0f && !Skill.Overdriven)
            {
                spentLast = wpn.CurrentMag == 1;
                wpn.CurrentMag = Mathf.Max(0, wpn.CurrentMag - 1);
            }
            Marks.Volley mark = Marks.Fire(this, wpn, spentLast);

            float rateMult = (1f + _relicFireRatePct) * Skill.FireRateMultiplier * Marks.FireRateMult
                             * (_perfectReloadBuffTimer > 0f ? 1.25f : 1f)
                             * (ProjectileManager.Instance != null && ProjectileManager.Instance.EnemyBulletTimeScale < 0.8f ? 1.5f : 1f);
            if (def.Pattern == FirePattern.GatlingSpinUp)
                rateMult *= Mathf.Lerp(0.45f, 1.35f, _gatlingSpinFactor);

            _fireCooldown = 1f / Mathf.Max(0.4f, def.FireRate * rateMult);

            _rhythmShotCounter++;
            bool rhythmFinaleBeat = (def.Pattern == FirePattern.RhythmFinale && _rhythmShotCounter % 4 == 0);

            float dmg = def.BaseDamage * (1f + wpn.ForgeUpgradeLevel * 0.25f) * GetGlobalDamageMultiplier();
            if (rhythmFinaleBeat) dmg *= 2.15f;
            dmg *= mark.Damage;

            int pellets = def.ProjectilesPerShot + _relicExtraPellets + (ActiveSynergy != null ? ActiveSynergy.BonusProjectiles : 0) + mark.Extra;
            int pierce = def.PierceCount + _relicExtraPierce;
            // 普通子弹打到墙就没了。会弹的只有三种：弹射枪、弹射圣物、乐手踩在拍子上的那一发，最多弹两次
            int bounce = Mathf.Min(2, def.BounceCount + _relicExtraBounce + (ClassDef.Id == 2 && _rhythmShotCounter % 4 == 0 ? 1 : 0));
            float crit = def.CritChance + _relicCritBonus + (_perfectReloadBuffTimer > 0f && ClassDef.Id == 0 ? 0.28f : 0f) + Marks.CritBonus;
            bool homing = _relicHoming || def.Pattern == FirePattern.HomingSwarm;
            if (Skill.SureCrit) crit = 1f;
            // 双枪共鸣与元素圣物轮流附加，避免共鸣一激活就让圣物的元素失效
            PayloadEffect secPay = ActiveSynergy == null || (_relicBonusPayload != PayloadEffect.None && _rhythmShotCounter % 2 == 0)
                ? _relicBonusPayload : ActiveSynergy.BonusPayload;
            if (GunPairs.Active != null && GunPairs.Active.Kind == Finisher.Frostfire) secPay = _rhythmShotCounter % 2 == 0 ? PayloadEffect.IgniteBurn : PayloadEffect.FrostChill;
            if (Skill.Overdriven) secPay = PayloadEffect.IgniteBurn;
            float sizeMult = _relicProjSize * (rhythmFinaleBeat ? 1.65f : 1f) * mark.Size;

            Vector2 muzzle = MuzzlePoint(aimDir);
            float baseAng = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
            WeaponStyle style = WeaponStyle.For(def);
            string finale = rhythmFinaleBeat ? style.Finale : null;
            ProjectileManager.ActiveBullet mate = null;

            for (int i = 0; i < pellets; i++)
            {
                float spreadOffset = pellets == 1
                    ? Random.Range(-def.SpreadAngle * 0.5f, def.SpreadAngle * 0.5f)
                    : Mathf.Lerp(-def.SpreadAngle * 0.5f, def.SpreadAngle * 0.5f, i / (float)(pellets - 1));
                float rad = (baseAng + spreadOffset) * Mathf.Deg2Rad;
                Vector2 shotDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                float helixSign = ((pellets == 1 ? _rhythmShotCounter : i) % 2 == 0) ? 1f : -1f;
                float slot = pellets > 1 ? i / (pellets - 1f) * 2f - 1f : 0f; // -1 ~ 1，这一发在扇面里的位置
                int look = pellets >= style.Shots.Length ? i : _rhythmShotCounter + i;
                PayloadEffect pay = style.Alt != null ? style.Alt[look % style.Alt.Length] : def.Payload;
                float speed = def.ProjectileSpeed * (style.Ragged > 0f ? 1f + Random.Range(-style.Ragged, style.Ragged) : 1f + style.Ragged * Mathf.Abs(slot));
                Vector2 from = muzzle;
                if (style.Lane > 0f && pellets > 1)
                {
                    Vector2 lane = muzzle + new Vector2(-aimDir.y, aimDir.x) * (slot * style.Lane * (pellets - 1) * 0.5f);
                    if (DungeonGenerator.Instance == null || !DungeonGenerator.Instance.IsSolidAtWorld(lane)) { from = lane; shotDir = aimDir; }
                }

                ProjectileManager.ActiveBullet shot = ProjectileManager.Instance?.SpawnPlayerProjectile(
                    from, shotDir, speed, dmg, pay, def.PrimaryColor,
                    pierce, bounce, homing, def.Pattern, def.Knockback, crit,
                    false, helixSign, secPay, sizeMult, style, look, finale);
                if (shot != null) { shot.Mate = mate; mate = shot; shot.Boom = mark.Boom && i == pellets / 2; }
            }
            Marks.EchoFire(this, def, aimDir, dmg * def.ProjectilesPerShot, style);
            GunPairs.Fired(this, def, muzzle, aimDir, dmg * def.ProjectilesPerShot);

            // 后坐：越重的单发越猛，连射武器每发轻一些
            float power = Mathf.Clamp(0.30f + def.BaseDamage * pellets / 34f, 0.42f, 1.35f) * (rhythmFinaleBeat ? 1.5f : 1f);
            Rig.Kick(power, def.PrimaryColor, (int)def.Family);
            Reticle.Shot(power);
            _muzzleGlow = 0.9f + power * 0.7f;
            if (_muzzleLight != null)
            {
                _muzzleLight.color = Color.Lerp(def.PrimaryColor, Color.white, 0.25f);
                _muzzleLight.transform.position = Rig.MuzzleWorld;
            }
            ParticleField.Sparks(Rig.MuzzleWorld, aimDir, 2 + Mathf.RoundToInt(power * 3f), 20f, 7.5f, def.PrimaryColor, 0.05f, 0.13f);
            if (def.Family == WeaponFamily.PyroClockwork || def.Family == WeaponFamily.VoltRail || def.Family == WeaponFamily.GourmetOddity)
            {
                Vector2 side = new Vector2(-Rig.Facing, 0.35f);
                ParticleField.Chunks(Rig.EjectWorld, side, 1, 22f, 2.2f, new Color(0.95f, 0.76f, 0.36f), new Color(0.78f, 0.52f, 0.24f), 0.085f, 0.5f, 1.4f, 3.4f);
            }

            ProceduralAudioManager.Instance?.PlayWeaponShot(def, rhythmFinaleBeat);
            CameraRig2D.Instance?.Kick(-aimDir, 0.035f + 0.055f * power);
            if (rhythmFinaleBeat) { CameraRig2D.Instance?.AddShake(0.16f); GameFeel.HitStop(0.03f); }
            DungeonGenerator.Instance?.CurrentRoom?.NotifyPlayerFiredInRoom();
        }

        /// <summary>子弹从枪口出膛；枪口伸进墙里或怪物贴脸时退回身前，避免打空。</summary>
        private Vector2 MuzzlePoint(Vector2 aimDir)
        {
            Vector2 origin = transform.position;
            float want = Mathf.Clamp(Rig.MuzzleDistance(origin), 0.55f, 1.25f);
            DungeonGenerator dg = DungeonGenerator.Instance;
            for (float d = 0.55f; d < want; d += 0.15f)
            {
                Vector2 p = origin + aimDir * d;
                if (dg != null && dg.IsSolidAtWorld(p)) return origin + aimDir * Mathf.Max(0.35f, d - 0.15f);
                foreach (EnemyController e in EnemyController.ActiveEnemies)
                    if (e != null && ((Vector2)e.transform.position - p).sqrMagnitude < (e.HitRadius + 0.12f) * (e.HitRadius + 0.12f)) return origin + aimDir * Mathf.Max(0.35f, d - 0.15f);
            }
            // 顺着枪口的实际高度出膛，弹道和枪管对得上
            Vector2 side = new Vector2(-aimDir.y, aimDir.x);
            return origin + aimDir * want + side * Mathf.Clamp(Vector2.Dot(Rig.MuzzleWorld - origin, side), -0.16f, 0.16f);
        }

        private void HandleActionHotkeys()
        {
            // E键交互（地牢房间内由Player触发；主城圣所内由SanctuaryHubController触发NPC对话）
            if (GameManager.Instance.IsInRun && Keys.Down(KeyCode.E))
            {
                RoomController room = DungeonGenerator.Instance?.CurrentRoom;
                InteractableProp prop = room?.FindNearestInteractable(transform.position);
                prop?.Interact(this);
            }

            // X键或鼠标中键：引爆相位残影信标 / 释放余烬折射震爆（同时可炸开紧邻隐藏密室裂纹墙！）
            if (Keys.Down(KeyCode.X) || Input.GetMouseButtonDown(2))
            {
                TriggerEchoResonanceBlast();
            }

            // F键释放充能主动法器
            if (Keys.Down(KeyCode.F))
            {
                TryUseActiveRelic();
            }

            // 武器切换：滚轮 / Q键 / 数字键1~9
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.05f && Arsenal.Count > 0)
            {
                int delta = scroll > 0f ? 1 : -1;
                SwitchWeapon((ActiveWeaponIndex + delta + Arsenal.Count) % Arsenal.Count);
            }
            if (Keys.PadPrev && Arsenal.Count > 1)
            {
                SwitchWeapon((ActiveWeaponIndex + Arsenal.Count - 1) % Arsenal.Count);
            }
            if (Keys.Down(KeyCode.Q) && Arsenal.Count > 1)
            {
                SwitchWeapon((ActiveWeaponIndex + 1) % Arsenal.Count);
            }
            for (int i = 0; i < 9 && i < Arsenal.Count; i++)
            {
                if (Keys.Down(KeyCode.Alpha1 + i))
                    SwitchWeapon(i);
            }
        }

        public void TriggerEchoResonanceBlast()
        {
            bool detonatedAny = false;
            for (int i = EchoHusk.ActiveHusks.Count - 1; i >= 0; i--)
            {
                if (EchoHusk.ActiveHusks[i] != null)
                {
                    EchoHusk.ActiveHusks[i].Detonate(CinderCharge >= 50f);
                    detonatedAny = true;
                }
            }

            if (!detonatedAny && CinderCharge >= 45f)
            {
                CinderCharge -= 45f;
                WeaponDefinition w = CurrentWeapon?.Def;
                EchoHusk instant = EchoHusk.Spawn(transform.position, 0.1f, _relicEchoShards + BonusEchoShards + 3,
                    w != null ? w.Family : WeaponFamily.AstralLoom,
                    w != null ? w.Payload : PayloadEffect.VoltShock);
                instant.Detonate(true);
                detonatedAny = true;
            }

            if (detonatedAny)
            {
                DungeonGenerator.Instance?.CurrentRoom?.RevealSecretWallsNear(transform.position, 4.5f);
                CameraRig2D.Instance?.AddShake(0.22f);
            }
        }

        private void TryUseActiveRelic()
        {
            if (ActiveRelic == null) return;
            if (ActiveRelicCharge < ActiveRelic.ActiveChargeNeeded)
            {
                VfxManager.Instance?.SpawnFloatingText(transform.position, "主动法器充能中...", Color.gray, 0.9f, icon: "echo!");
                return;
            }
            ActiveRelicCharge = 0f;
            ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.9f, 1.15f);
            VfxManager.Instance?.SpawnFloatingText(transform.position, $"释放：{ActiveRelic.NameCn}!", Color.yellow, 1.15f);

            switch (ActiveRelic.ActiveEffectKey)
            {
                case "chrono_bell":
                    ProjectileManager.Instance?.TriggerBulletTime(5.0f, 0.30f);
                    break;
                case "echo_supernova":
                    ProjectileManager.Instance?.ConvertAllEnemyProjectilesToFriendlyShards(18f * GetGlobalDamageMultiplier());
                    VfxManager.Instance?.SpawnShockwave(transform.position, 0.3f, 8f, Color.cyan, 0.4f, 0.2f);
                    break;
                case "fate_dice":
                    GameManager.Instance.AddCrucibleShards(Random.Range(6, 15), transform.position);
                    if (Random.value < 0.5f) GameManager.Instance.AstralKeys++;
                    break;
                case "healing_pot":
                    HealHalfHearts(2);
                    ProjectileManager.Instance?.DamageEnemiesInRadius(transform.position, 3.5f, 40f, PayloadEffect.IgniteBurn);
                    break;
                case "meteor_anvil":
                    Vector2 aimPos = (Vector2)transform.position + GetAimDirection() * 3.8f;
                    VfxManager.Instance?.SpawnShockwave(aimPos, 0.2f, 3.8f, new Color(1f, 0.5f, 0.2f), 0.35f, 0.22f);
                    ProjectileManager.Instance?.DamageEnemiesInRadius(aimPos, 3.8f, 95f * GetGlobalDamageMultiplier(), PayloadEffect.WallSlam);
                    for (int i = 0; i < EnemyController.ActiveEnemies.Count; i++)
                        if (EnemyController.ActiveEnemies[i] != null) EnemyController.ActiveEnemies[i].ApplyStun(1.5f);
                    break;
                case "decoy_mirror":
                    EchoHusk.Spawn(transform.position, 5.0f, 8, WeaponFamily.AstralLoom, PayloadEffect.VoltShock, true);
                    break;
                case "berserk_horn":
                    _infiniteAmmoBuffTimer = 8.0f;
                    _perfectReloadBuffTimer = 8.0f;
                    break;
                case "shield_aegis":
                    AddArmor(2);
                    ProjectileManager.Instance?.ClearEnemyProjectilesInRadius(transform.position, 4.5f);
                    break;
                case "key_transmute":
                    InteractableProp near = DungeonGenerator.Instance?.CurrentRoom?.FindNearestInteractable(transform.position, 4.5f);
                    if (near != null && near.Kind == InteractableKind.TreasureChest && !near.IsOpened)
                        near.OpenChest(this, true);
                    else
                        GameManager.Instance.AstralKeys++;
                    break;
                default: // star_barrage
                    for (int i = 0; i < 20; i++)
                    {
                        float r = (i * 18f) * Mathf.Deg2Rad;
                        ProjectileManager.Instance?.SpawnPlayerProjectile(
                            transform.position, new Vector2(Mathf.Cos(r), Mathf.Sin(r)),
                            18f, 16f * GetGlobalDamageMultiplier(), PayloadEffect.EchoRefract, Color.yellow,
                            1, 0, true, FirePattern.HomingSwarm);
                    }
                    break;
            }
        }

        public void SwitchWeapon(int newIndex)
        {
            if (Arsenal.Count == 0) return;
            IsReloading = false;
            Marks.Switched(newIndex != ActiveWeaponIndex);
            ActiveWeaponIndex = Mathf.Clamp(newIndex, 0, Arsenal.Count - 1);
            RecalculateStatsAndSynergy();
        }

        public void AcquireWeapon(WeaponDefinition def, bool silent = false)
        {
            if (def == null) return;
            GameManager.Instance?.RecordWeaponDiscovered(def.Id);

            for (int i = 0; i < Arsenal.Count; i++)
            {
                if (Arsenal[i].Def.Id == def.Id)
                {
                    Arsenal[i].ReserveAmmo = def.Reserve;
                    Arsenal[i].ForgeUpgradeLevel++;
                    if (!silent)
                        GameHUD.Instance?.ShowToast($"神兵进阶：{def.NameCn} +{Arsenal[i].ForgeUpgradeLevel}", def.LoreCn, PixelArtFactory.GetRarityColor(def.Rarity));
                    return;
                }
            }

            // 搭档来了就挨着放，按一下换枪就能轮着用
            int beside = Arsenal.FindIndex(w => w.Def.Id == GunPairs.Mate(def.Id));
            int slot = beside >= 0 ? beside + 1 : Arsenal.Count;
            Arsenal.Insert(slot, new WeaponRuntimeInstance(def));
            ProceduralAudioManager.Warm(def);
            ActiveWeaponIndex = slot;
            if (beside >= 0) Codex.Light(Shelf.Pair, System.Array.IndexOf(GunPairs.All, GunPairs.Of(def.Id)));
            if (beside >= 0 && !silent) PairClash.Show(Arsenal[beside].Def, def);
            if (def.CurseBonus > 0 && GameManager.Instance != null)
                GameManager.Instance.EntropyCurse += def.CurseBonus;

            RecalculateStatsAndSynergy();
            if (!silent)
            {
                ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.85f);
                GameHUD.Instance?.ShowToast($"获得武器：【{def.NameCn}】", def.LoreCn, PixelArtFactory.GetRarityColor(def.Rarity), PixelArtFactory.GetWeaponSprite(def));
            }
        }

        public void AcquireRelic(RelicDefinition relic, bool silent = false)
        {
            if (relic == null) return;
            GameManager.Instance?.RecordRelicDiscovered(relic.Id);

            if (relic.IsActive)
            {
                // 若已有旧主动法器，将旧法器掉落在地上可供随时换回！
                if (ActiveRelic != null && !silent && DungeonGenerator.Instance?.CurrentRoom != null)
                {
                    var dropped = InteractableProp.CreateRelicDrop(DungeonGenerator.Instance.CurrentRoom, transform.position + Vector3.down * 0.7f, ActiveRelic);
                    DungeonGenerator.Instance.CurrentRoom.RegisterDynamicProp(dropped);
                }
                ActiveRelic = relic;
                ActiveRelicCharge = relic.ActiveChargeNeeded; // 拾取即满充能立即可用！
            }
            else
            {
                PassiveRelics.Add(relic);
                if (relic.MaxHpHalfHeartsBonus > 0)
                    AddMaxHeartContainer(relic.MaxHpHalfHeartsBonus, true);
                if (relic.ArmorGrant > 0)
                    AddArmor(relic.ArmorGrant);
                if (relic.CurseDelta != 0 && GameManager.Instance != null)
                    GameManager.Instance.EntropyCurse = Mathf.Max(0, GameManager.Instance.EntropyCurse + relic.CurseDelta);
                if (relic.GrantsFamiliar)
                    AddFamiliarCompanion(relic.FamiliarType);
            }

            RecalculateStatsAndSynergy();
            if (!silent)
            {
                ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.85f);
                Sprite rSpr = PixelArtFactory.GetRelicSprite(relic);
                GameHUD.Instance?.ShowToast($"获得{(relic.IsActive ? "主动法器" : "秘宝饰品")}：【{relic.NameCn}】", relic.DescriptionCn, PixelArtFactory.GetRarityColor(relic.Rarity), rSpr);
            }
        }

        public void AddFamiliarCompanion(int typeId)
        {
            GameObject go = new GameObject($"Familiar_{typeId}");
            go.transform.SetParent(transform);
            _familiars.Add(new FamiliarOrb { Go = go, TypeId = typeId, FireTimer = 0.8f, Look = PetSprite.Attach(go, typeId) });
        }

        private void ClearFamiliars()
        {
            foreach (var f in _familiars) if (f.Go != null) Destroy(f.Go);
            _familiars.Clear();
        }

        private void UpdateFamiliars(float dt)
        {
            if (_familiars.Count == 0) return;
            for (int i = 0; i < _familiars.Count; i++)
            {
                var f = _familiars[i];
                if (f.Go == null) continue;
                if (f.BlockCooldown > 0f) f.BlockCooldown -= dt;

                f.Look.Follow(transform.position, Time.time * 1.7f + (Mathf.PI * 2f / _familiars.Count) * i, dt);

                f.FireTimer -= dt;
                if (f.FireTimer <= 0f)
                {
                    f.FireTimer = 1.05f;
                    Transform target = ProjectileManager.FindNearestTarget(f.Go.transform.position, 8.5f);
                    if (target != null)
                    {
                        Vector2 dir = ((Vector2)target.position - (Vector2)f.Go.transform.position).normalized;
                        WeaponFamily fam = (WeaponFamily)(f.TypeId % 8);
                        f.Look.Shoot(dir);
                        ProjectileManager.Instance?.SpawnPlayerProjectile(
                            f.Go.transform.position, dir, 15f, 7.5f * GetGlobalDamageMultiplier(),
                            (PayloadEffect)((f.TypeId % 6) + 1), PixelArtFactory.GetFamilyColor(fam),
                            0, 0, true, FirePattern.SinglePrecision, 1f, 0.05f, true);
                    }
                }
            }
        }

        public bool TryBlockBulletWithFamiliar(Vector2 bulletPos)
        {
            for (int i = 0; i < _familiars.Count; i++)
            {
                var f = _familiars[i];
                if (f.Go == null || f.BlockCooldown > 0f) continue;
                if (((Vector2)f.Go.transform.position - bulletPos).sqrMagnitude <= 0.42f * 0.42f)
                {
                    f.BlockCooldown = 2.5f;
                    VfxManager.Instance?.SpawnFloatingText(f.Go.transform.position, "器灵护主!", Color.cyan, 0.8f);
                    return true;
                }
            }
            return false;
        }

        public void RecalculateStatsAndSynergy()
        {
            _relicDmgPct = 0f; _relicFireRatePct = 0f; _relicMovePct = 0f; _relicReloadPct = 0f;
            _relicCritBonus = 0f; _relicExtraPellets = 0; _relicExtraBounce = 0; _relicExtraPierce = 0;
            _relicProjSize = 1f; _relicEchoDur = 0f; _relicEchoShards = 0;
            _relicCoolness = ClassDef != null && ClassDef.Id == 2 ? 2 : 0;
            _relicHoming = false; _relicBonusPayload = PayloadEffect.None;

            for (int i = 0; i < PassiveRelics.Count; i++)
            {
                var r = PassiveRelics[i];
                _relicDmgPct += r.DamageBonusPct;
                _relicFireRatePct += r.FireRateBonusPct;
                _relicMovePct += r.MoveSpeedBonusPct;
                _relicReloadPct += r.ReloadSpeedBonusPct;
                _relicCritBonus += r.CritChanceBonus;
                _relicExtraPellets += r.ExtraProjectiles;
                _relicExtraBounce += r.ExtraBounce;
                _relicExtraPierce += r.ExtraPierce;
                _relicProjSize += r.ProjectileSizeMult;
                _relicEchoDur += r.EchoDurationBonus;
                _relicEchoShards += r.EchoExtraShards;
                _relicCoolness += r.CoolnessDelta;
                if (r.GrantsHoming) _relicHoming = true;
                if (r.GrantedPayload != PayloadEffect.None) _relicBonusPayload = r.GrantedPayload;
            }

            if (ActiveRelic != null) _relicCoolness += ActiveRelic.CoolnessDelta;

            WeaponDefinition cur = CurrentWeapon?.Def;

            SynergyDefinition prevSyn = ActiveSynergy;
            ActiveSynergy = WeaponCatalog.CheckSynergy(CurrentWeapon?.Def, SecondaryWeapon?.Def);
            GunPairs.Use(ActiveSynergy?.Pair);
            if (ActiveSynergy != null && (prevSyn == null || prevSyn.Id != ActiveSynergy.Id))
            {
                GameHUD.Instance?.ShowBanner($"{ActiveSynergy.NameCn} 已激活！", new Color(1f, 0.88f, 0.3f));
            }
        }

        public float GetGlobalDamageMultiplier()
        {
            float mult = BonusDamageMultiplier * (1f + _relicDmgPct + JunkCount * 0.04f);
            if (ActiveSynergy != null) mult *= ActiveSynergy.DamageMultiplier;

            int curse = GameManager.Instance != null ? GameManager.Instance.EntropyCurse : 0;
            if (ClassDef != null && ClassDef.Id == 8) mult *= (1f + curse * 0.08f);
            if (CurrentWeapon != null && CurrentWeapon.Def.Payload == PayloadEffect.CursedFury)
                mult *= (1f + curse * 0.12f);
            if (ClassDef != null && ClassDef.Id == 7 && CurrentWeapon != null &&
                (CurrentWeapon.Def.Family == WeaponFamily.GourmetOddity || CurrentWeapon.Def.Family == WeaponFamily.PyroClockwork))
                mult *= 1.30f;
            if (_infiniteAmmoBuffTimer > 0f) mult *= 1.45f;

            return Balance.Soften(mult * Marks.DamageMult(this) * GunPairs.DamageMult);
        }

        public int GetCoolness() => _relicCoolness;

        public void NotifyDamageDealt(float dmg)
        {
            AddCinderCharge(dmg * 0.12f);
            if (ActiveRelic != null)
            {
                float coolFactor = (1f + _relicCoolness * 0.05f) * (Vows.On(Vow.Slow) ? 0.5f : 1f);
                ActiveRelicCharge = Mathf.Min(ActiveRelic.ActiveChargeNeeded, ActiveRelicCharge + dmg * coolFactor);
            }
        }

        public void AddCinderCharge(float amount)
        {
            CinderCharge = Mathf.Clamp(CinderCharge + amount, 0f, MaxCinderCharge);
        }

        public void TakeHazardTouch(string by = null)
        {
            if (by != null && !IsInvulnerable) RunMemory.Hurt(by, -1, -1);
            if (ClassDef != null && ClassDef.Id == 4 && Random.value < 0.5f) return; // 白芷寒髓抗性
            TakeDamage(1);
        }

        /// <summary>倒下的演出由脱离出来的骨架去演，本体随后隐藏；下一趟开始时会重新造一副骨架。</summary>
        public void FallDown(Color ember)
        {
            if (Rig == null) return;
            Rig.Fall(ember);
            Rig = null;
        }

        public void TakeDamage(int halfHearts)
        {
            if (IsInvulnerable || CurrentHalfHearts <= 0 || Ending.Pending || BossFall.On) return;

            _mercyInvulnTimer = 1.25f;
            if (DungeonGenerator.Instance?.CurrentRoom != null)
                DungeonGenerator.Instance.CurrentRoom.PlayerTookDamageInRoom = true;

            ProceduralAudioManager.Instance?.PlaySfx("player_hurt", 0.9f);
            CameraRig2D.Instance?.AddShake(0.34f);
            GameFeel.HeavyStop(0.09f, 0.35f, 0.22f);
            Rig.White(0.12f);
            Rig.Punch(-3.4f);
            ParticleField.Sparks(transform.position, Vector2.up, 14, 180f, 6f, ArmorPlates > 0 ? new Color(0.45f, 0.92f, 1f) : new Color(1f, 0.32f, 0.36f), 0.07f, 0.34f);
            GameHUD.Instance?.FlashHurt();
            HeroVoice.Cry(HeroVoice.Cue.Hurt);

            // 护甲优先抵挡伤害，且碎甲时释放全屏消弹震波（致敬挺进枪牢护甲Blank震波机制，零号机兵更附带感电新星！）
            if (ArmorPlates > 0)
            {
                ArmorPlates--;
                ProjectileManager.Instance?.ClearEnemyProjectilesInRadius(transform.position, 5.5f);
                VfxManager.Instance?.SpawnShockwave(transform.position, 0.3f, 5.2f, new Color(0.35f, 0.9f, 1f), 0.32f, 0.18f);
                VfxManager.Instance?.SpawnFloatingText(transform.position, "护甲震爆消弹!", Color.cyan, 1.1f);
                if (ClassDef != null && ClassDef.Id == 5)
                    ProjectileManager.Instance?.DamageEnemiesInRadius(transform.position, 5.0f, 38f, PayloadEffect.VoltShock);
                return;
            }

            CurrentHalfHearts = Mathf.Max(0, CurrentHalfHearts - halfHearts);
            if (CurrentHalfHearts <= 0)
            {
                GameManager.Instance?.TriggerPlayerDefeat();
            }
        }

        public void HealHalfHearts(int amount)
        {
            CurrentHalfHearts = Mathf.Min(MaxHalfHearts, CurrentHalfHearts + amount);
            VfxManager.Instance?.SpawnFloatingText(transform.position, $"+{amount * 0.5f:F1}心", new Color(1f, 0.35f, 0.45f), 1.0f, icon: "heart_full");
        }

        public void AddArmor(int count)
        {
            ArmorPlates += count;
            VfxManager.Instance?.SpawnFloatingText(transform.position, $"+{count} 护甲", new Color(0.38f, 0.9f, 1f), 1.0f, icon: "armor");
        }

        public void AddMaxHeartContainer(int halfHearts, bool healToo)
        {
            MaxHalfHearts += halfHearts;
            CurrentHalfHearts = Mathf.Min(CurrentHalfHearts, MaxHalfHearts);
            if (healToo) CurrentHalfHearts = Mathf.Min(MaxHalfHearts, CurrentHalfHearts + halfHearts);
        }

        public void RefillCurrentWeaponAmmo()
        {
            var w = CurrentWeapon;
            if (w == null) return;
            if (w.ReserveAmmo >= 0) w.ReserveAmmo = w.Def.Reserve;
            w.CurrentMag = w.Def.MagazineSize;
            VfxManager.Instance?.SpawnFloatingText(transform.position, "弹药补满!", Color.green, 1.0f, icon: "ammo");
        }

        /// <summary>弹药箱：给当前武器补上几成备弹，不再一箱补满。</summary>
        public void TopUpCurrentWeapon(float share)
        {
            var w = CurrentWeapon;
            if (w == null) return;
            int got = 0;
            if (w.ReserveAmmo >= 0)
            {
                got = Mathf.Min(w.Def.Reserve - w.ReserveAmmo, Mathf.Max(w.Def.MagazineSize, Mathf.RoundToInt(w.Def.Reserve * share)));
                w.ReserveAmmo += Mathf.Max(0, got);
            }
            VfxManager.Instance?.SpawnFloatingText(transform.position, got > 0 ? $"弹药 +{got}" : "弹药已满", Color.green, 1.0f, icon: "ammo");
        }

        /// <summary>有没有哪把枪的备弹掉到八成以下。</summary>
        public bool WantsAmmo => Arsenal.Exists(w => w.ReserveAmmo >= 0 && w.ReserveAmmo < w.Def.Reserve * 0.8f);

        public void RefillAllWeaponsAmmo()
        {
            foreach (var w in Arsenal)
            {
                if (w.ReserveAmmo >= 0) w.ReserveAmmo = w.Def.Reserve;
                w.CurrentMag = w.Def.MagazineSize;
            }
        }

        public void UpgradeCurrentWeaponAtAnvil()
        {
            var w = CurrentWeapon;
            if (w == null) return;
            w.ForgeUpgradeLevel++;
            if (w.ReserveAmmo >= 0) w.ReserveAmmo = w.Def.Reserve;
            w.CurrentMag = w.Def.MagazineSize;
            ProceduralAudioManager.Instance?.PlaySfx("chest_open", 0.8f, 1.15f);
            VfxManager.Instance?.SpawnFloatingText(transform.position, $"{w.Def.NameCn} 淬火+{w.ForgeUpgradeLevel}!", new Color(1f, 0.72f, 0.22f), 1.15f, icon: "gun");
        }

        public void ApplyExternalPush(Vector2 push) => _externalPush += push;

        private static Vector2 ReadMoveInput()
        {
            if (ScriptedInput.On) return ScriptedInput.Move;
            Vector2 v = Vector2.zero;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v.y -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) v.x += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) v.x -= 1f;
            if (v.sqrMagnitude < 0.01f) v = Keys.PadMove;

            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        private Vector2 GetAimDirection()
        {
            if (ScriptedInput.On) return ScriptedInput.Aim.normalized;
            if (Keys.UsingPad) return Keys.Aim(transform.position);
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 screen = Input.mousePosition;
                Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
                Vector2 diff = (Vector2)world - (Vector2)transform.position;
                if (diff.sqrMagnitude > 0.001f) return diff.normalized;
            }
            return Vector2.right;
        }

        private static bool IsFireHeld()
        {
            if (GameHUD.Instance != null && GameHUD.Instance.IsPointerOverInteractiveOverlay) return false;
            if (ScriptedInput.On) return ScriptedInput.Fire;
            return Input.GetMouseButton(0) || Input.GetKey(KeyCode.J) || Keys.PadFire;
        }

        private static bool WasDashPressed()
        {
            if (ScriptedInput.On) return ScriptedInput.Take(ref ScriptedInput.Dash);
            return Keys.DashKey || Input.GetMouseButtonDown(1) || Keys.PadDash;
        }

        private static bool WasReloadPressed()
        {
            if (ScriptedInput.On) return ScriptedInput.Take(ref ScriptedInput.Reload);
            return Keys.Down(KeyCode.R);
        }
    }
}
