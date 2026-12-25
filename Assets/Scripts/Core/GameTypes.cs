using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    public enum WeaponFamily
    {
        PyroClockwork = 0,   // 烬火机关：蒸汽齿轮、熔岩火铳、过热锯刃
        AstralLoom = 1,      // 星轨奥术：引力奇点、星辰射线、折线棱镜
        HarmonicVox = 2,     // 律动音匣：声波冲击、节拍音符、共鸣琴弦
        InkSpirit = 3,       // 墨魂画具：泼墨画笔、符箓飞燕、碑拓印章
        CryoAlchemy = 4,     // 霜骸炼金：冰晶裂片、液氮喷壶、极寒药剂
        VoltRail = 5,        // 雷枢磁轨：电磁轨道、连锁闪电、浮游磁极
        MycoBiotic = 6,      // 菌生诡器：寄生孢子、腐蚀荆棘、分裂活体
        GourmetOddity = 7    // 饕餮奇物：高压汤锅、爆椒回旋镖、荒诞奇物
    }

    public enum RarityTier
    {
        D_Ash = 0,       // 灰铁级 (木灰箱)
        C_Cobalt = 1,    // 青钢级 (青铜箱)
        B_Jade = 2,      // 翠玉级 (翡翠箱)
        A_Crimson = 3,   // 绯金级 (绯红圣柜)
        S_Mythic = 4     // 曜星级 (黑曜神龛)
    }

    public enum FirePattern
    {
        SinglePrecision = 0,    // 精准单发高伤
        RapidStream = 1,        // 高速连射弹流
        GatlingSpinUp = 2,      // 渐进预热加特林
        SpreadFan = 3,          // 扇形霰弹散射
        AlternatingWave = 4,    // 奇偶交错弹幕
        DoubleHelix = 5,        // 正弦双螺旋弹道
        BoomerangReturn = 6,    // 折返回旋飞刃
        OrbitingBlades = 7,     // 环绕护身星刃
        RicochetPrism = 8,      // 墙壁多次反弹增伤
        ChainLightning = 9,     // 多目标跳跃电弧
        GravitySingularity = 10,// 牵引奇点坍缩球
        ClusterMortar = 11,     // 定点爆裂子母弹
        PiercingBeam = 12,      // 贯通脉冲射线
        HomingSwarm = 13,       // 弧线追踪蜂群
        HazardMine = 14,        // 延迟感应陷阱雷
        RhythmFinale = 15       // 三连节拍+重击终章弹
    }

    public enum PayloadEffect
    {
        None = 0,
        IgniteBurn = 1,         // 灼烧持续伤害
        FrostChill = 2,         // 霜缓与冰碎破片
        VoltShock = 3,          // 感电连锁麻痹
        InkBlind = 4,           // 墨蚀偏航(降低怪物弹速与精度)
        SporeInfect = 5,        // 亡语炸裂追踪孢子
        EchoRefract = 6,        // 穿过残影信标一分为三
        ArmorSunder = 7,        // 破甲易伤叠层
        VampiricLeech = 8,      // 击杀几率汲取护盾微粒
        GravityPull = 9,        // 命中微牵引聚怪
        TimeDilation = 10,      // 局部减速泡
        WallSlam = 11,          // 强击退撞墙眩晕重创
        CritChain = 12,         // 暴击自动弹射下一目标
        SplitOnHit = 13,        // 命中分裂十字子弹
        CursedFury = 14,        // 随熵值诅咒提升巨额伤害
        TransmuteGold = 15      // 击杀几率点化额外铸币
    }

    public enum ChamberId
    {
        AshenFoundry = 0,           // 第1主层：灰烬锻坊
        SunkenSlagSewers = 1,       // 隐藏1.5层：沉渣暗渠 (秘密层)
        InkScriptorium = 2,         // 第2主层：墨染书阁
        ForbiddenAbbey = 3,         // 隐藏2.5层：禁断碑林 (秘密层)
        ResonantBelfry = 4,         // 第3主层：共鸣钟楼
        ClockworkRatVault = 5,      // 隐藏3.5层：发条鼠王窟 (秘密层)
        CryoMycelium = 6,           // 第4主层：霜菌温室
        MagnetarObservatory = 7,    // 第5主层：磁暴星台
        VoidAstralForge = 8,        // 隐藏5.5层：虚空星砧 (秘密层)
        MyriadCrucibleCore = 9      // 第6终层：万象母炉核
    }

    public enum RoomType
    {
        StartSanctuary = 0,
        Combat = 1,
        EliteArena = 2,
        TreasureChest = 3,
        ShopEmporium = 4,
        MysteryShrine = 5,
        ForgeAnvil = 6,
        SecretRoom = 7,
        BossCrucible = 8
    }

    public enum MonsterArchetype
    {
        Skirmisher = 0,         // 游走预判单点/双连射
        BerserkerCharger = 1,   // 预警红线高速猛冲+尾迹
        TurretSpinner = 2,      // 旋转十字/风车弹幕塔
        SniperLaser = 3,        // 红外瞄准锁定高速狙击
        SummonerCantor = 4,     // 召唤自爆仆从与护盾祝福
        ShieldPhalanx = 5,      // 正面举盾格挡反弹，需绕后或折射
        SplitterMother = 6,     // 死亡分裂为多只迅捷子体
        BlinkAssassin = 7,      // 瞬移背刺扇形剑气
        MortarLobber = 8,       // 抛投预警范围爆炸与元素泥潭
        MimicLurker = 9,        // 拟态潜伏暴起环形弹幕
        BufferTotem = 10,       // 图腾增益光环(击破震晕全场)
        VolatileKamikaze = 11,  // 低血狂奔+亡语八向爆弹
        SpiralMage = 12,        // 斐波那契螺旋弹幕术士
        OrbitGuardian = 13,     // 自带旋转护卫球推进压制
        GravityWeaver = 14,     // 牵引/排斥立场操控手
        MirrorTrickster = 15    // 幻象分身换位齐射怪
    }

    public enum RelicCategory
    {
        BulletMod = 0,      // 弹道异变饰品
        EchoUpgrade = 1,    // 残影相位饰品
        Vitality = 2,       // 生机护甲饰品
        Fortune = 3,        // 财运钥匙赌徒饰品
        Elemental = 4,      // 元素催化饰品
        Familiar = 5,       // 伴生器灵宠
        CursedPact = 6,     // 禁忌契约饰品
        ActiveCatalyst = 7  // 主动充能法器
    }

    public enum ShrineType
    {
        BloodPact = 0,       // 献祭1心换取强力绯金武器/饰品
        DiceOfFate = 1,      // 命运骰子：随机祝福+随机代价(重铸全身武器、翻倍铸币或+诅咒)
        SerenitySpring = 2,  // 净烬泉：净化诅咒并恢复生命，代价是献出铸币
        GlassCannon = 3,     // 琉璃誓约：伤害+65%，但受到双倍伤害或失去1点上限换3护甲
        ChallengeTrial = 4,  // 试炼战碑：立即刷出2波黯蚀精英怪，存活必掉翠玉以上宝箱
        Keymaster = 5,       // 锁匠神龛：用生命或铸币批量置换灵钥
        CompanionAltar = 6,  // 器灵祭坛：唤醒一只永久跟随战斗的伴生器灵
        BlankEcho = 7,       // 回响共鸣碑：永久强化相位残影范围与折射弹数
        AmmoReforge = 8,     // 百器熔铸台：消耗副武器，永久强化主武器等级与全属性+25%
        EntropyObelisk = 9   // 熵裂方尖碑：+3熵值诅咒，立即获得大量铸币与暴击率
    }

    [Serializable]
    public class WeaponDefinition
    {
        public int Id;
        public string Code;
        public string NameCn;
        public string NameEn;
        public WeaponFamily Family;
        public RarityTier Rarity;
        public FirePattern Pattern;
        public PayloadEffect Payload;
        public float BaseDamage;
        public float FireRate;          // 每秒发射次数
        public int MagazineSize;        // 弹匣容量 (0 = 无限弹药副武器)
        public int MaxAmmo;             // 面板备弹 (-1 = 无限备弹)
        /// <summary>实际带多少备弹。</summary>
        public int Reserve => MaxAmmo < 0 ? MaxAmmo : UnityEngine.Mathf.RoundToInt(MaxAmmo * Balance.Ammo);
        public float ReloadTime;
        public float ProjectileSpeed;
        public int ProjectilesPerShot;
        public float SpreadAngle;
        public int PierceCount;
        public int BounceCount;
        public float Knockback;
        public float CritChance;
        public int CurseBonus;
        public Color PrimaryColor;
        public Color AccentColor;
        public int PixelShapeSeed;
        public bool IsSignature;
        public string LoreCn;
    }

    [Serializable]
    public class SynergyDefinition
    {
        public string Id;
        public string NameCn;
        public WeaponFamily FamilyA;
        public WeaponFamily FamilyB;
        public int SpecificWeaponA; // -1 表示任意该系武器
        public int SpecificWeaponB;
        public float DamageMultiplier;
        public int BonusProjectiles;
        public PayloadEffect BonusPayload;
        public string DescriptionCn;
        [NonSerialized] public GunPairs.Pair Pair; // 合璧才有
    }

    [Serializable]
    public class RelicDefinition
    {
        public int Id;
        public string Code;
        public string NameCn;
        public string NameEn;
        public RelicCategory Category;
        public RarityTier Rarity;
        public bool IsActive;
        public float ActiveChargeNeeded; // 主动法器充能所需伤害量
        public string ActiveEffectKey;
        // 被动属性加成
        public float DamageBonusPct;
        public float FireRateBonusPct;
        public float MoveSpeedBonusPct;
        public float ReloadSpeedBonusPct;
        public float CritChanceBonus;
        public int MaxHpHalfHeartsBonus;
        public int ArmorGrant;
        public int ExtraProjectiles;
        public int ExtraBounce;
        public int ExtraPierce;
        public float ProjectileSizeMult;
        public float EchoDurationBonus;
        public int EchoExtraShards;
        public int CurseDelta;
        public int CoolnessDelta;
        public PayloadEffect GrantedPayload;
        public bool GrantsHoming;
        public bool GrantsFamiliar;
        public int FamiliarType;
        public Color PrimaryColor;
        public Color AccentColor;
        public string DescriptionCn;
    }

    [Serializable]
    public class MonsterDefinition
    {
        public int Id;
        public string Code;
        public string NameCn;
        public string NameEn;
        public ChamberId Chamber;
        public MonsterArchetype Archetype;
        public float MaxHp;
        public float MoveSpeed;
        public float AttackCooldown;
        public float BulletSpeed;
        public int BulletCount;
        public int ContactHalfHeartDamage;
        public float Scale;
        public Color BodyColor;
        public Color EyeOrCoreColor;
        public int SpriteShapeType;
        public string LoreCn;
    }

    [Serializable]
    public class BossDefinition
    {
        public int Id;
        public string Code;
        public string NameCn;
        public string TitleCn;
        public string NameEn;
        public WeaponFamily AffinityFamily;
        public ChamberId NativeChamber;
        public float BaseHp;
        public float MoveSpeed;
        public Color PrimaryColor;
        public Color SecondaryColor;
        public int SignaturePatternA;
        public int SignaturePatternB;
        public string LoreCn;
    }

    [Serializable]
    public class BossComboDefinition
    {
        public string ComboId;
        public int BossAId;
        public int BossBId;
        public string ComboTitleCn;
        public string ComboSubtitleCn;
        public string ComboMechanicKey; // 联携组合技类型
        public string FusionEnrageTitleCn;
        public string DescriptionCn;
    }

    [Serializable]
    public class DiverClassDefinition
    {
        public int Id;
        public string NameCn;
        public string TitleCn;
        public int MaxHalfHearts;       // 6 = 3颗心
        public int StartingArmor;
        public int StartingKeys;
        public int StartingShards;
        public int StarterInfiniteWeaponId;
        public int StarterSecondaryWeaponId; // -1 表示无第二把初始武器
        public int StarterRelicId;
        public int StarterActiveRelicId;     // -1 表示无
        public float MoveSpeedMult;
        public float EchoCooldownMult;
        public Color CloakColor;
        public Color ScarfColor;
        public bool StartsUnlocked;
        public int UnlockSoulCinderCost;
        public string PassiveTraitCn;
        public string BackstoryCn;
    }

    public static class SortingOrders
    {
        public const int VoidBg = -120;
        public const int Floor = -100;
        public const int FloorDecal = -90;
        public const int Puddle = -80;
        public const int WallBase = -50;
        public const int Shadow = -25;
        public const int Prop = 0;
        public const int ActorBase = 15;
        public const int Weapon = 28;
        public const int WallTop = 34;
        public const int Projectile = 45;
        public const int BeamAndVfx = 60;
        public const int FoeShot = 80;      // 敌人的子弹压在所有特效和己方子弹上面，永远看得清
        public const int FloatingText = 95;
    }
}
