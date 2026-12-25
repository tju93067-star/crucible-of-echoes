using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 120 种怪（10 层，每层 12 种，打法各不相同）和 12 位首领。
    /// </summary>
    public static class MonsterAndBossCatalog
    {
        private static List<MonsterDefinition> _monsters;
        private static Dictionary<ChamberId, List<MonsterDefinition>> _monstersByChamber;
        private static List<BossDefinition> _bosses;

        public static IReadOnlyList<MonsterDefinition> AllMonsters
        {
            get { EnsureInitialized(); return _monsters; }
        }

        public static IReadOnlyList<BossDefinition> AllBosses
        {
            get { EnsureInitialized(); return _bosses; }
        }

        public static List<MonsterDefinition> GetMonstersForChamber(ChamberId chamber)
        {
            EnsureInitialized();
            return _monstersByChamber.TryGetValue(chamber, out var list) ? list : _monsters;
        }

        public static MonsterDefinition GetMonster(int id)
        {
            EnsureInitialized();
            foreach (MonsterDefinition m in _monsters) if (m.Id == id) return m;
            return _monsters[0];
        }

        public static BossDefinition GetBoss(int id)
        {
            EnsureInitialized();
            int clamped = Mathf.Clamp(id, 0, _bosses.Count - 1);
            return _bosses[clamped];
        }

        /// <summary>
        /// 这一层由谁守着：只从住在本层的首领里挑，一趟里见过的不再来。
        /// 有两位可挑时，先派图鉴里还没点亮的那位。最终首领只在最后一层。
        /// </summary>
        public static int BossFor(ChamberId chamber, ICollection<int> met)
        {
            EnsureInitialized();
            var free = new List<int>();
            var fresh = new List<int>();
            foreach (BossDefinition b in _bosses)
            {
                if (b.NativeChamber != chamber || met.Contains(b.Id)) continue;
                free.Add(b.Id);
                if (!Codex.Lit(Shelf.Boss, b.Id)) fresh.Add(b.Id);
            }
            if (fresh.Count > 0) return fresh[Random.Range(0, fresh.Count)];
            if (free.Count > 0) return free[Random.Range(0, free.Count)];
            foreach (BossDefinition b in _bosses) if (b.NativeChamber == chamber) return b.Id; // 正常走不到这里
            return 0;
        }

        private static void EnsureInitialized()
        {
            if (_monsters != null) return;
            _monsters = new List<MonsterDefinition>(120);
            _monstersByChamber = new Dictionary<ChamberId, List<MonsterDefinition>>();
            _bosses = new List<BossDefinition>(12);

            Build120Monsters();
            Build12Bosses();
        }

        private static void Build120Monsters()
        {
            // 10层回廊 × 每层12种鲜明怪物 = 120种独特2D怪物
            string[][] chamberMobNames =
            {
                // 0: 灰烬锻坊
                new[] { "赤铜发条卒", "吹火熔渣童", "旋转汽笛塔", "红热膛线狙手", "铸魂唤火师", "重砧举盾卫", "沸铁史莱姆母", "煤烟闪现刃", "投煤迫击偶", "伪装工具箱怪", "鼓风狂暴图腾", "过载蒸汽自爆罐" },
                // 1: 沉渣暗渠 (秘密1.5)
                new[] { "腐水喷射蛙", "毒泥狂奔鳄", "排污漩涡眼", "暗渠毒针客", "唤蛆炼金尸", "锈铁井盖卫", "绿矾分裂软泥", "污水影袭蛭", "酸液抛投螺", "拟态破木桶", "瘴气增幅菌柱", "沼气膨胀爆虫" },
                // 2: 墨染书阁
                new[] { "折纸短铳卒", "狂草冲锋狼", "八卦转轮砚", "朱笔红外判官", "招魂书生灵", "石碑护法卫", "泼墨分裂团", "书页瞬移刺客", "掷砚投弹童", "拟态藏书匣", "文曲狂热笔架", "爆裂符纸人" },
                // 3: 禁断碑林 (秘密2.5)
                new[] { "断碑咒骨兵", "血契狂信徒", "绯红碑眼塔", "弑神弩碑灵", "黑幡招魂巫", "镇魂石棺卫", "血泥分裂魔", "残影断头鬼", "骨瓮投掷者", "拟态祭品箱", "叛誓诅咒方尖", "殉道晶爆傀儡" },
                // 4: 共鸣钟楼
                new[] { "发条吹号兵", "破音狂奔钟", "黄金八音旋塔", "高音激光歌姬", "唱诗唤灵主教", "巨钹格挡卫", "颤音共鸣凝胶", "静音影刃执事", "定音鼓轰炸手", "拟态乐器箱", "节拍加速指挥台", "尖啸玻璃自爆偶" },
                // 5: 发条鼠王窟 (秘密3.5)
                new[] { "盗宝火枪鼠", "黄金齿轮战车鼠", "捕鼠夹弹幕盘", "独眼狙击鼠匪", "吹笛唤鼠巫", "金币圆盾鼠卫", "奶酪分裂怪", "暗影扒手刺客鼠", "炸药桶投掷鼠", "拟态黄金宝箱怪", "鼠王战旗图腾", "背雷狂奔鼠" },
                // 6: 霜菌温室
                new[] { "霜针喷射菇", "冰甲冲锋螳螂", "雪花旋转冰莲", "极寒冰棱射手", "冬虫唤蝶师", "冻土树皮盾卫", "寒冰孢子母体", "幻蝶闪现猎手", "液氮瓶投弹灵", "拟态冰晶宝箱", "荧光狂化菌伞", "霜爆跳跳菇" },
                // 7: 磁暴星台
                new[] { "星尘巡逻机", "磁轨突进梭", "双极电弧旋仪", "天体激光观测者", "星图召唤祭司", "磁力偏转盾偶", "等离子分裂球", "折跃虚空星刃", "陨石曲射星官", "拟态星象圣匣", "超导增幅棱塔", "坍缩脉冲爆球" },
                // 8: 虚空星砧 (秘密5.5)
                new[] { "虚空残器灵", "断剑狂飙魂", "星砧剑轮塔", "因果穿刺之眼", "锻魂大祭司", "神铁壁垒巨像", "星渣分裂聚合体", "次元裂隙刺客", "星核抛射匠", "拟态曜星神龛", "母炉残响图腾", "反物质自爆核" },
                // 9: 万象母炉核
                new[] { "烬冕近卫铳兵", "熔星重装战骑", "万象概念旋轮", "终焉裁决狙神", "司炉执念唤灵官", "不朽神炉盾圣", "混沌原质母体", "逆时闪现处刑者", "毁灭炉渣巨臼", "终极彩虹拟态魔", "万象共鸣圣碑", "超新星殉爆使徒" }
            };

            MonsterArchetype[] cycleArchetypes =
            {
                MonsterArchetype.Skirmisher,
                MonsterArchetype.BerserkerCharger,
                MonsterArchetype.TurretSpinner,
                MonsterArchetype.SniperLaser,
                MonsterArchetype.SummonerCantor,
                MonsterArchetype.ShieldPhalanx,
                MonsterArchetype.SplitterMother,
                MonsterArchetype.BlinkAssassin,
                MonsterArchetype.MortarLobber,
                MonsterArchetype.MimicLurker,
                MonsterArchetype.BufferTotem,
                MonsterArchetype.VolatileKamikaze,
                MonsterArchetype.SpiralMage,
                MonsterArchetype.OrbitGuardian,
                MonsterArchetype.GravityWeaver,
                MonsterArchetype.MirrorTrickster
            };

            int id = 1;
            for (int c = 0; c < 10; c++)
            {
                ChamberId chamber = (ChamberId)c;
                var list = new List<MonsterDefinition>(12);
                _monstersByChamber[chamber] = list;
                PixelArtFactory.GetChamberPalette(chamber, out _, out Color accent, out Color wall, out Color trim);

                float floorScale = 1f + c * 0.24f;
                for (int m = 0; m < 12; m++)
                {
                    // 混合12基础战术定位+后4种高阶弹幕术士原型
                    MonsterArchetype arch = (c >= 3 && m == 2) ? MonsterArchetype.SpiralMage
                        : (c >= 4 && m == 5) ? MonsterArchetype.OrbitGuardian
                        : (c >= 5 && m == 8) ? MonsterArchetype.GravityWeaver
                        : (c >= 2 && m == 7 && c % 2 == 1) ? MonsterArchetype.MirrorTrickster
                        : cycleArchetypes[m];

                    float baseHp = arch switch
                    {
                        MonsterArchetype.ShieldPhalanx or MonsterArchetype.OrbitGuardian => 46f,
                        MonsterArchetype.SplitterMother or MonsterArchetype.SummonerCantor => 38f,
                        MonsterArchetype.VolatileKamikaze or MonsterArchetype.BlinkAssassin => 22f,
                        _ => 28f
                    };

                    float spd = arch switch
                    {
                        MonsterArchetype.BerserkerCharger or MonsterArchetype.VolatileKamikaze => 4.8f,
                        MonsterArchetype.TurretSpinner or MonsterArchetype.BufferTotem => 0.8f,
                        MonsterArchetype.BlinkAssassin => 3.8f,
                        _ => 2.7f + (m % 3) * 0.35f
                    };

                    Color bodyCol = Color.Lerp(wall, trim, 0.35f + (m % 4) * 0.15f);
                    Color eyeCol = Color.Lerp(trim, new Color(1f, 0.3f, 0.25f), (m % 3) * 0.3f);

                    var def = new MonsterDefinition
                    {
                        Id = id,
                        Code = $"MOB_{id:D3}",
                        NameCn = chamberMobNames[c][m],
                        NameEn = $"{chamber} {arch} #{m + 1}",
                        Chamber = chamber,
                        Archetype = arch,
                        MaxHp = Mathf.Round(baseHp * floorScale),
                        MoveSpeed = spd + c * 0.08f,
                        AttackCooldown = Mathf.Max(0.85f, 2.0f - c * 0.07f + (m % 3) * 0.2f),
                        BulletSpeed = 6.8f + c * 0.45f,
                        BulletCount = arch == MonsterArchetype.TurretSpinner || arch == MonsterArchetype.SpiralMage ? 6 + (c / 3) * 2 : (1 + (m % 3)),
                        ContactHalfHeartDamage = 1,
                        Scale = arch == MonsterArchetype.ShieldPhalanx || arch == MonsterArchetype.SplitterMother ? 1.2f : 1.0f,
                        BodyColor = bodyCol,
                        EyeOrCoreColor = eyeCol,
                        SpriteShapeType = (m + c) % 8,
                        LoreCn = MonsterLore.Of(id)
                    };

                    _monsters.Add(def);
                    list.Add(def);
                    id++;
                }
            }
        }

        private static void Build12Bosses()
        {
            var raw = new (int id, string cn, string title, string en, WeaponFamily fam, ChamberId ch, float hp, Color c1, Color c2, int pA, int pB, string lore)[]
            {
                (0, "赫菲斯", "赤铁巨匠司炉", "Hephaes the Forge Titan", WeaponFamily.PyroClockwork, ChamberId.AshenFoundry, 680f, new Color(0.92f, 0.36f, 0.16f), new Color(1f, 0.82f, 0.25f), 0, 1, "执掌第一熔坊的独眼巨匠，将自身左胸锻造成永不停歇的熔岩转轮炮。"),
                (1, "凛音", "霜咏断弦歌伶", "Rinyne the Frost Diva", WeaponFamily.CryoAlchemy, ChamberId.CryoMycelium, 660f, new Color(0.32f, 0.82f, 0.98f), new Color(0.92f, 0.96f, 1f), 2, 3, "被极寒冰封声带的钟楼首席歌伶，每一声叹息都会凝成漫天冰晶音刃。"),
                (2, "玄墨子", "狂草书圣残魂", "Xuanmo the Mad Calligrapher", WeaponFamily.InkSpirit, ChamberId.InkScriptorium, 650f, new Color(0.20f, 0.78f, 0.72f), new Color(0.95f, 0.25f, 0.35f), 1, 4, "以整座书阁地面为宣纸，挥毫泼洒封闭走位的致命水墨剑阵。"),
                (3, "维奥", "黄金钟楼大指挥", "Vio the Golden Maestro", WeaponFamily.HarmonicVox, ChamberId.ResonantBelfry, 700f, new Color(0.95f, 0.75f, 0.22f), new Color(0.95f, 0.32f, 0.52f), 3, 2, "挥舞节拍指挥棒操纵万钟齐鸣，强迫猎物在死亡四拍子中起舞。"),
                (4, "阿尔法", "北极雷枢机神", "Alpha the North Magnetar", WeaponFamily.VoltRail, ChamberId.MagnetarObservatory, 740f, new Color(0.45f, 0.95f, 0.30f), new Color(0.30f, 0.90f, 1f), 4, 0, "磁暴星台的正极守护神，以纵横交错的高压电网切割整片星空。"),
                (5, "欧米伽", "南极星轨观测王", "Omega the South Astrolabe", WeaponFamily.AstralLoom, ChamberId.VoidAstralForge, 760f, new Color(0.52f, 0.36f, 0.98f), new Color(1f, 0.75f, 0.98f), 2, 5, "磁暴星台的负极星象王，召来环绕黑洞与坍缩流星重塑重力场。"),
                (6, "孢皇摩罗", "腐殖万菌大主教", "Moro the Myco Pontiff", WeaponFamily.MycoBiotic, ChamberId.SunkenSlagSewers, 640f, new Color(0.68f, 0.28f, 0.84f), new Color(0.48f, 0.96f, 0.42f), 5, 1, "端坐于巨型荧光毒蕈王座之上，播撒无休无止的追踪孢子潮。"),
                (7, "铁厨饕叔", "暴食百味司膳长", "Chef Taoshu the Glutton", WeaponFamily.GourmetOddity, ChamberId.AshenFoundry, 690f, new Color(0.94f, 0.34f, 0.50f), new Color(1f, 0.86f, 0.30f), 0, 3, "挥舞两柄门板大的玄铁菜刀与沸腾鸳鸯大鼎，把闯入者当成火锅食材。"),
                (8, "吉尔伽", "发条黄金鼠大王", "Gilga the Clockwork Rat King", WeaponFamily.PyroClockwork, ChamberId.ClockworkRatVault, 720f, new Color(0.85f, 0.68f, 0.22f), new Color(0.95f, 0.25f, 0.22f), 4, 5, "驾驶盗来的黄金发条机甲，投掷漫天金币飞镖与延迟鼠夹炸弹！"),
                (9, "绯碑修罗", "禁断血契审判长", "Crimson Stele Inquisitor", WeaponFamily.InkSpirit, ChamberId.ForbiddenAbbey, 750f, new Color(0.88f, 0.18f, 0.30f), new Color(1f, 0.72f, 0.78f), 1, 3, "背负十二块叛誓罪碑，以十字血色激光与瞬移斩击审判一切生灵。"),
                (10, "逆晷公爵", "悖论时渊钟表王", "Duke Chronos of Paradox", WeaponFamily.AstralLoom, ChamberId.MagnetarObservatory, 800f, new Color(0.32f, 0.48f, 0.95f), new Color(0.98f, 0.88f, 0.35f), 2, 4, "操控快慢交替的时空指针弹幕，令闪避节奏陷入彻底混乱。"),
                (11, "司炉长", "点火的人", "The Chief Stoker", WeaponFamily.PyroClockwork, ChamberId.MyriadCrucibleCore, 980f, new Color(0.78f, 0.24f, 0.18f), new Color(1f, 0.72f, 0.28f), 5, 2, "算出数目的是他，点火的是他，听见敲门声说是故障的也是他。一百零七年里，他把自己一块一块添进了炉膛。")
            };

            foreach (var b in raw)
            {
                _bosses.Add(new BossDefinition
                {
                    Id = b.id,
                    Code = $"BOSS_{b.id:D2}",
                    NameCn = b.cn,
                    TitleCn = b.title,
                    NameEn = b.en,
                    AffinityFamily = b.fam,
                    NativeChamber = b.ch,
                    BaseHp = b.hp,
                    MoveSpeed = 2.6f + (b.id % 4) * 0.25f,
                    PrimaryColor = b.c1,
                    SecondaryColor = b.c2,
                    SignaturePatternA = b.pA,
                    SignaturePatternB = b.pB,
                    LoreCn = b.lore
                });
            }
        }
    }
}
