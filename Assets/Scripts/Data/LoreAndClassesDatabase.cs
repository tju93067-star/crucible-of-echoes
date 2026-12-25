using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 《万象熔炉：裂界回响》(Crucible of Myriad Echoes) 原创世界观叙事、10大裂界回廊设定与10名可选拾烬者职业。
    /// </summary>
    public static class LoreAndClassesDatabase
    {
        public const string GameTitleCn = "万象熔炉：裂界回响";
        public const string GameSubtitleCn = "CRUCIBLE OF MYRIAD ECHOES";

        public static readonly string[] WorldLoreChapters =
        {
            "【卷一·万象母炉】\n远古纪元，世界并非由泥土与岩石堆砌，而是由沉睡在地心深渊的巨型星象造物——「万象母炉」锻造万物概念而成。火焰的温度、乐曲的律动、笔墨的意境、星辰的引力乃至锅灶的烟火，皆在炉火中凝为有灵之器。",
            "【卷二·司炉叛誓】\n百年前，执掌母炉的十二位「司炉大宗匠」妄图铸造一件能够逆转因果的禁忌圣器「无铭终章」，导致母炉核心崩裂，折叠为十重颠倒错乱的地下迷宫——「失序回廊」。",
            "【卷三·百器苏醒与妄象孽物】\n外泄的概念炉渣吞噬了工匠、书生、乐师、药师与星象家，将他们异化为百余种荒诞而凶险的「妄象孽物」；而散落各层的三百余件古今奇器吸收了裂界回响，化作渴望战斗的「器灵武装」。",
            "【卷四·拾烬潜行者】\n唯有灵魂中带有裂隙的「拾烬者（Cinder-Diver）」，能在闪避折跃时剥离自身的「相位残影」，汲取漫天弹幕并将其折射为反击锋芒。潜入十重回廊，击碎双王共鸣的宿命枷锁，决定母炉的重燃或解放！"
        };

        public static readonly List<DiverClassDefinition> Classes = new List<DiverClassDefinition>
        {
            new DiverClassDefinition
            {
                Id = 0, NameCn = "拾烬浪人·烬川", TitleCn = "均衡潜行者",
                MaxHalfHearts = 6, StartingArmor = 1, StartingKeys = 1, StartingShards = 15,
                StarterInfiniteWeaponId = 1, StarterSecondaryWeaponId = 41, StarterRelicId = 1, StarterActiveRelicId = 211,
                MoveSpeedMult = 1.0f, EchoCooldownMult = 1.0f,
                CloakColor = new Color(0.85f, 0.34f, 0.22f), ScarfColor = new Color(1f, 0.78f, 0.28f),
                StartsUnlocked = true, UnlockSoulCinderCost = 0,
                PassiveTraitCn = "【余烬之心】装填速度+15%，完美主动装填额外提升30%暴击率。",
                BackstoryCn = "曾是灰烬锻坊的巡炉学徒，母炉崩裂之夜失去了右臂，却获得了徒手抚平暴走器灵的共鸣体质。"
            },
            new DiverClassDefinition
            {
                Id = 1, NameCn = "星轨织女·璇玑", TitleCn = "奥术折射师",
                MaxHalfHearts = 6, StartingArmor = 1, StartingKeys = 1, StartingShards = 10,
                StarterInfiniteWeaponId = 2, StarterSecondaryWeaponId = 38, StarterRelicId = 14, StarterActiveRelicId = 214,
                MoveSpeedMult = 1.04f, EchoCooldownMult = 0.85f,
                CloakColor = new Color(0.36f, 0.28f, 0.88f), ScarfColor = new Color(0.45f, 0.95f, 1f),
                StartsUnlocked = true, UnlockSoulCinderCost = 0,
                PassiveTraitCn = "【星梭残影】相位残影持续时间延长40%，残影折射反击弹幕自动附带微弱追踪。",
                BackstoryCn = "磁暴星台最后的观星侍女，为寻回被吸入炉核的星图罗盘，披上星纱只身跃入深渊。"
            },
            new DiverClassDefinition
            {
                Id = 2, NameCn = "断弦乐师·商羽", TitleCn = "音律暴击家",
                MaxHalfHearts = 6, StartingArmor = 0, StartingKeys = 2, StartingShards = 20,
                StarterInfiniteWeaponId = 3, StarterSecondaryWeaponId = 51, StarterRelicId = 26, StarterActiveRelicId = 218,
                MoveSpeedMult = 1.08f, EchoCooldownMult = 0.95f,
                CloakColor = new Color(0.88f, 0.68f, 0.18f), ScarfColor = new Color(0.98f, 0.32f, 0.45f),
                StartsUnlocked = true, UnlockSoulCinderCost = 0,
                PassiveTraitCn = "【余音绕梁】每四发里踩在拍子上的那一发会在墙上弹一次，清誉度+2（房间掉落率显著提高）。",
                BackstoryCn = "共鸣钟楼的首席琵琶手，拒绝演奏司炉长的催眠圣歌而自断琴弦，以杀伐之音破除妄念。"
            },
            new DiverClassDefinition
            {
                Id = 3, NameCn = "狂草墨客·青砚", TitleCn = "符箓画魂师",
                MaxHalfHearts = 6, StartingArmor = 1, StartingKeys = 1, StartingShards = 15,
                StarterInfiniteWeaponId = 4, StarterSecondaryWeaponId = 161, StarterRelicId = 38, StarterActiveRelicId = 222,
                MoveSpeedMult = 1.02f, EchoCooldownMult = 1.0f,
                CloakColor = new Color(0.18f, 0.62f, 0.58f), ScarfColor = new Color(0.92f, 0.95f, 0.96f),
                StartsUnlocked = true, UnlockSoulCinderCost = 0,
                PassiveTraitCn = "【落墨生花】命中被墨蚀或减速的敌人伤害提升25%，商店全部商品享有85折优惠。",
                BackstoryCn = "墨染书阁的疯癫画师，坚信世间一切怪物不过是写错的笔画，只需一管狼毫便可将其涂改抹去。"
            },
            new DiverClassDefinition
            {
                Id = 4, NameCn = "霜炼药师·白芷", TitleCn = "极寒炼金士",
                MaxHalfHearts = 8, StartingArmor = 0, StartingKeys = 1, StartingShards = 10,
                StarterInfiniteWeaponId = 5, StarterSecondaryWeaponId = 35, StarterRelicId = 52, StarterActiveRelicId = 225,
                MoveSpeedMult = 0.98f, EchoCooldownMult = 1.0f,
                CloakColor = new Color(0.26f, 0.72f, 0.92f), ScarfColor = new Color(0.85f, 0.96f, 1f),
                StartsUnlocked = true, UnlockSoulCinderCost = 0,
                PassiveTraitCn = "【寒髓护体】生命上限额外+1颗整心，免疫地面毒液/熔岩陷阱的首次接触伤害。",
                BackstoryCn = "霜菌温室的草药学者，随身携带液氮蒸馏瓶，试图从变异菌株中提炼拯救石化同伴的解药。"
            },
            new DiverClassDefinition
            {
                Id = 5, NameCn = "磁枢机兵·零号", TitleCn = "纯甲构装体",
                MaxHalfHearts = 2, StartingArmor = 6, StartingKeys = 1, StartingShards = 25,
                StarterInfiniteWeaponId = 6, StarterSecondaryWeaponId = 33, StarterRelicId = 66, StarterActiveRelicId = 230,
                MoveSpeedMult = 1.05f, EchoCooldownMult = 0.92f,
                CloakColor = new Color(0.45f, 0.82f, 0.24f), ScarfColor = new Color(0.25f, 0.95f, 0.88f),
                StartsUnlocked = true, UnlockSoulCinderCost = 0,
                PassiveTraitCn = "【超导装甲】仅有1心但初始拥有6层重型护甲；护甲破碎时释放全场感电新星震退弹幕！",
                BackstoryCn = "由雷枢工坊遗弃的自律守卫核心拼装苏醒，胸腔中跳动着一颗不肯熄灭的蓝白色电弧炉。"
            },
            new DiverClassDefinition
            {
                Id = 6, NameCn = "菌语猎手·蕈歌", TitleCn = "孢子唤灵师",
                MaxHalfHearts = 6, StartingArmor = 1, StartingKeys = 1, StartingShards = 10,
                StarterInfiniteWeaponId = 7, StarterSecondaryWeaponId = 281, StarterRelicId = 152, StarterActiveRelicId = 235,
                MoveSpeedMult = 1.06f, EchoCooldownMult = 1.0f,
                CloakColor = new Color(0.62f, 0.26f, 0.75f), ScarfColor = new Color(0.55f, 0.98f, 0.42f),
                StartsUnlocked = false, UnlockSoulCinderCost = 30,
                PassiveTraitCn = "【共生灵宠】开局携带一只自动协同射击的荧光孢子灵宠，击杀怪物有几率孵化追踪毒菇。",
                BackstoryCn = "在沉渣暗渠与菌群共生多年的孤儿猎手，能听懂孢子在黑暗中低语的秘宝方位。"
            },
            new DiverClassDefinition
            {
                Id = 7, NameCn = "铁锅厨神·老饕", TitleCn = "荒诞美食家",
                MaxHalfHearts = 8, StartingArmor = 1, StartingKeys = 1, StartingShards = 30,
                StarterInfiniteWeaponId = 8, StarterSecondaryWeaponId = 301, StarterRelicId = 84, StarterActiveRelicId = 240,
                MoveSpeedMult = 0.97f, EchoCooldownMult = 1.05f,
                CloakColor = new Color(0.92f, 0.34f, 0.48f), ScarfColor = new Color(1f, 0.90f, 0.36f),
                StartsUnlocked = false, UnlockSoulCinderCost = 45,
                PassiveTraitCn = "【食神百味】饕餮系与火焰系武器伤害+30%，击杀精英怪有几率烹出回复半心的热汤包！",
                BackstoryCn = "原本只是给司炉长做宵夜的御厨，得知母炉崩裂毁了他的百年老卤汤后，提着高压锅杀进了深渊。"
            },
            new DiverClassDefinition
            {
                Id = 8, NameCn = "悖论钟匠·逆晷", TitleCn = "熵咒赌徒",
                MaxHalfHearts = 6, StartingArmor = 2, StartingKeys = 2, StartingShards = 40,
                StarterInfiniteWeaponId = 18, StarterSecondaryWeaponId = 22, StarterRelicId = 182, StarterActiveRelicId = 245,
                MoveSpeedMult = 1.10f, EchoCooldownMult = 0.82f,
                CloakColor = new Color(0.22f, 0.22f, 0.30f), ScarfColor = new Color(0.95f, 0.22f, 0.38f),
                StartsUnlocked = false, UnlockSoulCinderCost = 60,
                PassiveTraitCn = "【逆时狂赌】初始自带2点熵值诅咒，每点熵值诅咒额外提供+8%全伤害与+5%移速。",
                BackstoryCn = "曾参与锻造禁忌圣器的叛逃钟表匠，灵魂被卡在死前最后一秒无限循环。"
            },
            new DiverClassDefinition
            {
                Id = 9, NameCn = "无铭器灵·万象", TitleCn = "混沌幻变体",
                MaxHalfHearts = 6, StartingArmor = 2, StartingKeys = 2, StartingShards = 25,
                StarterInfiniteWeaponId = -1, StarterSecondaryWeaponId = -1, StarterRelicId = -1, StarterActiveRelicId = -1,
                MoveSpeedMult = 1.08f, EchoCooldownMult = 0.88f,
                CloakColor = new Color(0.75f, 0.38f, 0.98f), ScarfColor = new Color(1f, 0.85f, 0.32f),
                StartsUnlocked = false, UnlockSoulCinderCost = 80,
                PassiveTraitCn = "【混沌降生】每局随机获得2把翠玉/绯金级武器、2件随机饰品与1件主动法器，每过一层自动触发全器灵潜能觉醒！",
                BackstoryCn = "万象母炉核心崩落的一枚纯粹概念碎片，没有过去，却能化作世间百器本身。"
            }
        };

        public static string GetChamberNameCn(ChamberId id)
        {
            return id switch
            {
                ChamberId.AshenFoundry => "第一层 · 灰烬锻坊",
                ChamberId.SunkenSlagSewers => "隐秘层1.5 · 沉渣暗渠",
                ChamberId.InkScriptorium => "第二层 · 墨染书阁",
                ChamberId.ForbiddenAbbey => "隐秘层2.5 · 禁断碑林",
                ChamberId.ResonantBelfry => "第三层 · 共鸣钟楼",
                ChamberId.ClockworkRatVault => "隐秘层3.5 · 发条鼠王窟",
                ChamberId.CryoMycelium => "第四层 · 霜菌温室",
                ChamberId.MagnetarObservatory => "第五层 · 磁暴星台",
                ChamberId.VoidAstralForge => "隐秘层5.5 · 虚空星砧",
                _ => "终焉层 · 万象母炉核"
            };
        }

        public static string GetChamberSubtitleCn(ChamberId id)
        {
            return id switch
            {
                ChamberId.AshenFoundry => "失控蒸汽与赤铁余烬轰鸣的初生熔坊",
                ChamberId.SunkenSlagSewers => "倾倒废弃炼金药剂与变异毒菌的地下暗河",
                ChamberId.InkScriptorium => "万千古籍活字与狂草画妖游荡的悬空书院",
                ChamberId.ForbiddenAbbey => "封印叛誓司炉残碑的绯红禁地",
                ChamberId.ResonantBelfry => "每一次钟鸣都会化作致命弹幕的黄金音塔",
                ChamberId.ClockworkRatVault => "囤积失窃奇珍与机械机关的黄金暗窟",
                ChamberId.CryoMycelium => "极寒液氮与荧光孢子交织的静谧生态穹顶",
                ChamberId.MagnetarObservatory => "引力扭曲、电弧横跨星空的深渊观星台",
                ChamberId.VoidAstralForge => "悬浮在因果裂隙之上的神匠断砧",
                _ => "万物概念诞生的终点，双王与三王共鸣的宿命炉心"
            };
        }

        public static string GetFamilyNameCn(WeaponFamily f)
        {
            return f switch
            {
                WeaponFamily.PyroClockwork => "烬火机关",
                WeaponFamily.AstralLoom => "星轨奥术",
                WeaponFamily.HarmonicVox => "律动音匣",
                WeaponFamily.InkSpirit => "墨魂画具",
                WeaponFamily.CryoAlchemy => "霜骸炼金",
                WeaponFamily.VoltRail => "雷枢磁轨",
                WeaponFamily.MycoBiotic => "菌生诡器",
                _ => "饕餮奇物"
            };
        }

        public static string GetRarityNameCn(RarityTier r)
        {
            return r switch
            {
                RarityTier.D_Ash => "D·灰铁",
                RarityTier.C_Cobalt => "C·青钢",
                RarityTier.B_Jade => "B·翠玉",
                RarityTier.A_Crimson => "A·绯金",
                _ => "S·曜星"
            };
        }
    }
}
