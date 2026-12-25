using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 120种独特怪物类型（10层秘境 × 每层12种生态与战术AI各异的妄象孽物，超越《挺进枪牢》~110种怪物规模）
    /// + 12位核心司炉首领 + 66种双王宿命组合技（Dual-Boss Pact Combinations & 二阶段吞噬融合狂暴）。
    /// </summary>
    public static class MonsterAndBossCatalog
    {
        private static List<MonsterDefinition> _monsters;
        private static Dictionary<ChamberId, List<MonsterDefinition>> _monstersByChamber;
        private static List<BossDefinition> _bosses;
        private static List<BossComboDefinition> _combos;
        private static Dictionary<string, BossComboDefinition> _comboLookup;

        public static IReadOnlyList<MonsterDefinition> AllMonsters
        {
            get { EnsureInitialized(); return _monsters; }
        }

        public static IReadOnlyList<BossDefinition> AllBosses
        {
            get { EnsureInitialized(); return _bosses; }
        }

        public static IReadOnlyList<BossComboDefinition> AllCombos
        {
            get { EnsureInitialized(); return _combos; }
        }

        public static List<MonsterDefinition> GetMonstersForChamber(ChamberId chamber)
        {
            EnsureInitialized();
            return _monstersByChamber.TryGetValue(chamber, out var list) ? list : _monsters;
        }

        public static BossDefinition GetBoss(int id)
        {
            EnsureInitialized();
            int clamped = Mathf.Clamp(id, 0, _bosses.Count - 1);
            return _bosses[clamped];
        }

        public static BossComboDefinition GetCombo(int bossA, int bossB)
        {
            EnsureInitialized();
            int min = Mathf.Min(bossA, bossB);
            int max = Mathf.Max(bossA, bossB);
            if (min == max) max = (min + 1) % _bosses.Count;
            string key = $"{min}_{max}";
            return _comboLookup.TryGetValue(key, out var c) ? c : _combos[0];
        }

        public static BossComboDefinition RollComboForChamber(ChamberId chamber, System.Random rng = null)
        {
            EnsureInitialized();
            // 根据当前楼层挑选具有生态关联的首领A，并搭配任意另一名首领B形成双王组合战！
            int primaryBoss = (int)chamber % _bosses.Count;
            int partnerOffset = 1 + (rng != null ? rng.Next(_bosses.Count - 1) : Random.Range(0, _bosses.Count - 1));
            int secondaryBoss = (primaryBoss + partnerOffset) % _bosses.Count;
            return GetCombo(primaryBoss, secondaryBoss);
        }

        private static void EnsureInitialized()
        {
            if (_monsters != null) return;
            _monsters = new List<MonsterDefinition>(120);
            _monstersByChamber = new Dictionary<ChamberId, List<MonsterDefinition>>();
            _bosses = new List<BossDefinition>(12);
            _combos = new List<BossComboDefinition>(66);
            _comboLookup = new Dictionary<string, BossComboDefinition>(66);

            Build120Monsters();
            Build12Bosses();
            Build66BossCombinations();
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
                        LoreCn = $"栖息于【{LoreAndClassesDatabase.GetChamberNameCn(chamber)}】的妄象孽物，以【{arch}】战法猎杀潜入回廊的拾烬者。"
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
                (11, "无铭母炉心", "万象概念终焉体", "The Nameless Crucible Core", WeaponFamily.AstralLoom, ChamberId.MyriadCrucibleCore, 980f, new Color(0.98f, 0.45f, 0.22f), new Color(0.75f, 0.38f, 1f), 5, 2, "万象母炉最深处暴走的创世炉心，能轮番拟态八大器系的终极弹幕。")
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

        private static void Build66BossCombinations()
        {
            // 12位首领两两组合 C(12,2) = 66种不重复双王宿命组合战！
            // 每组拥有专属称号、联携合击技(ComboMechanicKey)与「先斩其一后存活者吞噬余魂」的二阶段狂暴形态！
            string[] comboMechanics =
            {
                "tether_beam",      // 双王之间拉出旋转切割电弧/火链连接线
                "crossfire_nova",   // 双王同步向场地中心与四周交替释放交叉螺旋弹幕海
                "gravity_vortex",   // 一王制造向心黑洞牵引，另一王朝黑洞倾泻高爆集束弹
                "mirror_dash",      // 双王对角线同步高速冲锋，留下X形烈焰/寒霜封锁墙
                "harmonic_echo",    // 双王弹幕彼此碰撞时分裂出双色共鸣追踪子弹
                "summon_ritual"     // 双王周期共鸣护盾并召唤精英眷属助战
            };

            Dictionary<string, (string title, string sub, string mech, string enrage, string desc)> famousCombos =
                new Dictionary<string, (string, string, string, string, string)>
            {
                ["0_1"] = ("冰火同炉·极温双煞", "赤铁巨匠 × 霜咏歌伶", "crossfire_nova", "极温日珥·赫菲凛音融合态",
                    "熔岩火环与极寒冰刃在战场交织蒸腾；先倒下者的炉芯将被另一人吞噬，化作冰火双螺旋狂暴终章！"),
                ["2_3"] = ("琴书双绝·墨律杀阵", "狂草书圣 × 钟楼大指挥", "harmonic_echo", "绝响狂草·音墨合一",
                    "玄墨子泼墨成谱，维奥挥棒奏杀，音符沿墨迹分裂折射；残存者将执掌声墨双重风暴！"),
                ["4_5"] = ("星磁双子·南北极暴", "北极雷枢 × 南极星轨", "tether_beam", "超新星磁暴·太一机神",
                    "双子首领之间始终连着一道致命超导磁暴切割束，随两人走位横扫整座星台！"),
                ["6_7"] = ("菌厨盛宴·毒膳双王", "万菌主教 × 暴食铁厨", "gravity_vortex", "饕餮菌皇·万毒盛宴",
                    "饕叔架起漩涡汤鼎牵引全场，孢皇向鼎内播撒剧毒爆裂菌群！"),
                ["8_9"] = ("盗圣与判官·血金死斗", "黄金鼠王 × 绯碑修罗", "mirror_dash", "血金修罗·劫火审判",
                    "鼠王机甲与血碑审判长展开眼花缭乱的X形交叉突袭与金币血刃齐射！"),
                ["10_11"] = ("时空创世·终焉双神", "悖论钟王 × 万象炉心", "tether_beam", "因果归零·太初母炉神",
                    "时间停滞波与创世八系弹幕同台降临，万象熔炉最高难度的终极试炼！")
            };

            int idx = 0;
            for (int i = 0; i < _bosses.Count; i++)
            {
                for (int j = i + 1; j < _bosses.Count; j++)
                {
                    idx++;
                    string pairKey = $"{i}_{j}";
                    BossDefinition bA = _bosses[i];
                    BossDefinition bB = _bosses[j];

                    BossComboDefinition combo;
                    if (famousCombos.TryGetValue(pairKey, out var sp))
                    {
                        combo = new BossComboDefinition
                        {
                            ComboId = $"CMB_{idx:D2}",
                            BossAId = i,
                            BossBId = j,
                            ComboTitleCn = sp.title,
                            ComboSubtitleCn = sp.sub,
                            ComboMechanicKey = sp.mech,
                            FusionEnrageTitleCn = sp.enrage,
                            DescriptionCn = sp.desc
                        };
                    }
                    else
                    {
                        string mech = comboMechanics[(i + j) % comboMechanics.Length];
                        string mechCn = mech switch
                        {
                            "tether_beam" => "双王磁火锁链切割",
                            "crossfire_nova" => "双色交叉螺旋弹幕海",
                            "gravity_vortex" => "引力聚拢集束轰炸",
                            "mirror_dash" => "对角幻影封锁冲锋",
                            "harmonic_echo" => "双器碰撞分裂共鸣",
                            _ => "双王护盾唤灵仪式"
                        };
                        combo = new BossComboDefinition
                        {
                            ComboId = $"CMB_{idx:D2}",
                            BossAId = i,
                            BossBId = j,
                            ComboTitleCn = $"裂界双王·{bA.NameCn.Substring(0, Mathf.Min(2, bA.NameCn.Length))}×{bB.NameCn.Substring(0, Mathf.Min(2, bB.NameCn.Length))}盟约",
                            ComboSubtitleCn = $"{bA.TitleCn} & {bB.TitleCn}",
                            ComboMechanicKey = mech,
                            FusionEnrageTitleCn = $"噬魂暴走·{bA.NameCn[0]}{bB.NameCn[0]}极态",
                            DescriptionCn = $"【{bA.NameCn}】与【{bB.NameCn}】联袂镇守炉心，施展联携绝技「{mechCn}」；击败其一后，存活首领将吞噬伙伴核心进入二阶段全屏狂暴！"
                        };
                    }

                    _combos.Add(combo);
                    _comboLookup[pairKey] = combo;
                }
            }
        }
    }
}
