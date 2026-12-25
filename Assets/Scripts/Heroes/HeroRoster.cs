using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    public enum HeroSkillKind { FurnaceOverdrive, TriStarEchoes, BreakerCadenza, FrostSanctum, PolarityFlip }

    /// <summary>选角界面与专属技能的唯一数据来源。文案里的数值必须与 HeroSkillController / PlayerController 中的实现一致。</summary>
    public class HeroKit
    {
        public int ClassId;
        public string Role;
        public string Tagline;
        public string PairingTip;
        public string Secret;
        public HeroSkillKind Skill;
        public string SkillName;
        public string SkillDesc;
        public float SkillCooldown;
        public string SpecialtyName;
        public string SpecialtyDesc;
        public int Firepower, Survival, Mobility, Control;
        public Color Theme;

        public DiverClassDefinition Class => LoreAndClassesDatabase.Classes[ClassId];
        public string ShortName => Class.NameCn.Substring(Class.NameCn.IndexOf('·') + 1);
        public string Epithet => Class.NameCn.Substring(0, Class.NameCn.IndexOf('·'));
    }

    public static class HeroRoster
    {
        public static readonly List<HeroKit> Kits = new List<HeroKit>
        {
            new HeroKit
            {
                Secret = "「封炉那夜，炉门压住了我的右臂。门里有个声音说：松手，你就能活。我松了手，师父没有。\n母炉底下还留着师父的锤声。我得下去，亲口告诉师父，那天我听见了。」",
                ClassId = 0, Role = "突击手", Tagline = "失去右臂的巡炉学徒，如今用黄铜义肢握枪。",
                PairingTip = "燧发铳先点燃，冲锋铳贴近压制。过载期间，冲锋铳的每一发都带火。",
                Skill = HeroSkillKind.FurnaceOverdrive, SkillName = "炉心过载", SkillCooldown = 14f,
                SkillDesc = "5 秒内射速 +60%，不消耗弹药，所有子弹附带点燃。",
                SpecialtyName = "余烬之心", SpecialtyDesc = "装填速度 +15%。完美装填后的 4 秒内，暴击率 +28%。",
                Firepower = 4, Survival = 3, Mobility = 3, Control = 2, Theme = new Color(1f, 0.52f, 0.22f)
            },
            new HeroKit
            {
                Secret = "「星图不是被偷走的，是我亲手撕碎的。司炉长要用它算出点燃母炉需要多少器灵，我算出来了，数字是全部。\n我想找回残片，看看有没有另一种算法。」",
                ClassId = 1, Role = "折射术士", Tagline = "最后的观星侍女，为寻回星图跃入深渊。",
                PairingTip = "猎弓一次射出四支箭，穿过残影后还会分裂。先布下残影，再从后方开火。",
                Skill = HeroSkillKind.TriStarEchoes, SkillName = "三星折影", SkillCooldown = 12f,
                SkillDesc = "在身边布下三座残影，持续 3.5 秒：吸收敌弹，并让穿过的己方子弹一分为三。",
                SpecialtyName = "星梭残影", SpecialtyDesc = "翻滚留下的残影，持续时间 +40%。",
                Firepower = 3, Survival = 3, Mobility = 4, Control = 4, Theme = new Color(0.48f, 0.46f, 1f)
            },
            new HeroKit
            {
                Secret = "「我给司炉长弹过最后一曲。曲子一停，十二座炉同时落锁，后来我才知道，那是封炉的信号。\n弦是我自己扯断的。这一次，曲子怎么收尾，由我来定。」",
                ClassId = 2, Role = "暴击乐手", Tagline = "自断琴弦的首席琵琶手，只奏杀伐之音。",
                PairingTip = "节拍器每第四发是重击，还会在墙上弹一次。把绝响留给那一拍。",
                Skill = HeroSkillKind.BreakerCadenza, SkillName = "破阵绝响", SkillCooldown = 13f,
                SkillDesc = "震碎身边的敌弹并重创敌人，随后 4 秒内每一发都必定暴击。",
                SpecialtyName = "余音绕梁", SpecialtyDesc = "踩在拍子上的第四发会弹墙 1 次，清誉度 +2（法器充能更快）。",
                Firepower = 5, Survival = 2, Mobility = 4, Control = 2, Theme = new Color(0.95f, 0.36f, 0.48f)
            },
            new HeroKit
            {
                Secret = "「那些菌株会说话，用的是我病人的声音。大家说它们只是怪物，可我给它们换药时，它们会往后缩，像怕疼的人。\n解药要么救下所有人，要么证明早就没人可救。」",
                ClassId = 4, Role = "控场药师", Tagline = "在变异菌株里，寻找拯救同伴的解药。",
                PairingTip = "滴管枪减速，剑匣三连补刀。被冻住的敌人倒下时，会碎成四片冰刃。",
                Skill = HeroSkillKind.FrostSanctum, SkillName = "寒髓结界", SkillCooldown = 15f,
                SkillDesc = "清除脚下的敌弹并展开 6 秒冰域，持续减速和伤害敌人，自己回复半颗心。",
                SpecialtyName = "寒髓护体", SpecialtyDesc = "生命上限 4 颗心。踩到毒液或熔岩时，有一半几率不受伤。",
                Firepower = 2, Survival = 4, Mobility = 3, Control = 5, Theme = new Color(0.36f, 0.80f, 1f)
            },
            new HeroKit
            {
                Secret = "「指令记录 0001：守住炉门，不许任何人出来。注意，是出来，不是进去。\n门里关着的不是灾祸，是求救的人。本机执行错误指令一百零七年，现申请更正。」",
                ClassId = 5, Role = "重装机兵", Tagline = "被遗弃的守卫核心，胸口的电弧炉不肯熄灭。",
                PairingTip = "铆钉枪穿透单线，飞轮切开整排敌人再飞回手中。让敌人先开火，再反转弹幕。",
                Skill = HeroSkillKind.PolarityFlip, SkillName = "磁极反转", SkillCooldown = 13f,
                SkillDesc = "把周围的敌弹变成自己的追踪电弹，麻痹附近敌人 1.2 秒，护甲不足 6 层时补 1 层。",
                SpecialtyName = "超导装甲", SpecialtyDesc = "只有 1 颗心，但有 6 层护甲。每层碎裂时清除近处敌弹并放电。",
                Firepower = 4, Survival = 5, Mobility = 3, Control = 3, Theme = new Color(0.62f, 0.92f, 0.32f)
            }
        };

        public static HeroKit Find(int classId)
        {
            for (int i = 0; i < Kits.Count; i++)
                if (Kits[i].ClassId == classId) return Kits[i];
            return null;
        }
    }

    /// <summary>手绘主角素材读取。没有素材的职业返回 null，由 PixelArtFactory 回退到程序化小人。</summary>
    public static class HeroArt
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Load(string path)
        {
            if (Cache.TryGetValue(path, out Sprite s) && s != null) return s;
            s = Resources.Load<Sprite>(path);
            if (s != null) Cache[path] = s;
            return s;
        }

        /// <summary>选角页预览某一套墨色时，临时盖过身上穿的。</summary>
        public static int TryHero = -1, TryInk;
        public static int InkOf(int classId) => classId == TryHero ? TryInk : Inks.Worn(classId);
        private static Sprite Dyed(int classId, string path) => Inks.Print(Load(path), classId, InkOf(classId));

        public static Sprite Portrait(int classId) => Dyed(classId, $"Heroes/hero_{classId}_portrait");
        /// <summary>对话框用的半身裁切。</summary>
        public static Sprite Bust(int classId) => Dyed(classId, $"Heroes/hero_{classId}_portrait_bust");
        /// <summary>血条旁用的脸部裁切。</summary>
        public static Sprite Face(int classId) => Dyed(classId, $"Heroes/hero_{classId}_portrait_face");
        public static Sprite SkillIcon(int classId) => Load($"UI/skill_{classId}");

        public static Sprite Body(int classId, int frame, int rollFrame, bool shooting)
        {
            if (HeroRoster.Find(classId) == null) return null;
            if (rollFrame >= 0) return Dyed(classId, $"Heroes/hero_{classId}_r{Mathf.Clamp(rollFrame, 0, 5)}");
            return Dyed(classId, $"Heroes/hero_{classId}_{((frame % 4) + 4) % 4}{(shooting ? "s" : "")}");
        }
    }
}
