using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 280种被动饰品与主动法器目录（超越《挺进枪牢》~260件被动/主动道具规模）。
    /// 210件被动饰品（涵盖7大维度：弹道异变、残影进化、护甲生机、财运锁钥、元素圣物、伴生器灵宠、禁忌契约）
    /// + 70件主动法器（Q键释放，造成伤害充能：时停、重铸骰子、引力铁砧、空投浓汤、残影棱镜、流星钟鸣等）。
    /// </summary>
    public static class RelicCatalog
    {
        private static List<RelicDefinition> _all;
        private static Dictionary<int, RelicDefinition> _byId;

        public static IReadOnlyList<RelicDefinition> All
        {
            get { EnsureInitialized(); return _all; }
        }

        public static RelicDefinition Get(int id)
        {
            EnsureInitialized();
            return _byId.TryGetValue(id, out RelicDefinition r) ? r : _all[0];
        }

        public static RelicDefinition RollRelic(RarityTier minTier, RarityTier maxTier, bool? forceActive = null, System.Random rng = null)
        {
            EnsureInitialized();
            List<RelicDefinition> pool = new List<RelicDefinition>();
            for (int i = 0; i < _all.Count; i++)
            {
                RelicDefinition r = _all[i];
                if (r.Rarity < minTier || r.Rarity > maxTier) continue;
                if (forceActive.HasValue && r.IsActive != forceActive.Value) continue;
                pool.Add(r);
            }
            if (pool.Count == 0) pool.AddRange(_all);
            int idx = rng != null ? rng.Next(pool.Count) : Random.Range(0, pool.Count);
            return pool[idx];
        }

        private static void EnsureInitialized()
        {
            if (_all != null) return;
            _all = new List<RelicDefinition>(280);
            _byId = new Dictionary<int, RelicDefinition>(280);

            BuildPassiveRelics(); // ID 1..210
            BuildActiveRelics();  // ID 211..280
        }

        private static void Register(RelicDefinition r)
        {
            _all.Add(r);
            _byId[r.Id] = r;
        }

        private static void BuildPassiveRelics()
        {
            // 7大类 × 30件不重复被动饰品 = 210件被动饰品
            string[][] catNouns =
            {
                // 0: BulletMod 弹道异变
                new[] { "重铅弹芯", "分形棱镜", "跳弹马刺", "穿云箭羽", "追踪罗盘", "巨化透镜", "双子撞针", "暴击鹰眼", "旋风膛线", "超速火药" },
                // 1: EchoUpgrade 残影进化
                new[] { "残影沙漏", "折光水晶", "虚空披风", "回响音叉", "幻影靴扣", "汲弹磁石", "星梭印记", "裂界折扇", "相位怀表", "双生镜片" },
                // 2: Vitality 生机护甲
                new[] { "赤金炉心", "玄铁护心镜", "不灭余烬", "白芷药囊", "龙鳞甲片", "凤凰火羽", "磐石徽章", "圣泉玉瓶", "再生菌丝", "督军肩铠" },
                // 3: Fortune 财运锁钥
                new[] { "万能灵钥胚", "招财金蟾", "行商契约书", "幸运骰子坠", "清誉玉佩", "寻宝鼠须", "点金指环", "密室罗盘", "赌徒筹码", "丰饶号角" },
                // 4: Elemental 元素催化
                new[] { "熔火火镰", "极寒冰晶核", "雷神鼓槌", "千年墨锭", "剧毒菌囊", "引力陨铁", "滞时琥珀", "碎甲铁锤", "噬魂血玉", "烈椒香囊" },
                // 5: Familiar 伴生灵宠
                new[] { "发条小火鸦", "星光浮游球", "八音小铜人", "水墨纸灵燕", "霜晶小雪鸮", "磁浮闪电灵", "荧光孢子宝", "铁锅小汤灵", "守墓小石狮", "迷途剑匣灵" },
                // 6: CursedPact 禁忌契约
                new[] { "叛誓司炉戒", "血祭断刃", "熵裂魔眼", "深渊骨冠", "狂怒烙印", "无铭残页", "噬心魔镜", "修罗战面", "黑曜邪铃", "逆命血契" }
            };

            string[] tierAdjectives = { "微光", "精铸", "秘传", "皇室", "万象神铸" };

            int id = 1;
            for (int cat = 0; cat < 7; cat++)
            {
                RelicCategory rc = (RelicCategory)cat;
                for (int i = 0; i < 30; i++)
                {
                    int tierIdx = Mathf.Clamp(i / 6, 0, 4);
                    RarityTier rar = (RarityTier)tierIdx;
                    string noun = catNouns[cat][i % 10];
                    string adj = tierAdjectives[tierIdx];
                    int sub = (i / 10) + 1;
                    string suffix = sub == 1 ? "" : (sub == 2 ? "·改" : "·极");
                    string nameCn = $"{adj}{noun}{suffix}";

                    RelicDefinition def = new RelicDefinition
                    {
                        Id = id,
                        Code = $"RLC_{id:D3}",
                        NameCn = nameCn,
                        NameEn = $"{rc} Relic {i + 1}",
                        Category = rc,
                        Rarity = rar,
                        IsActive = false,
                        PrimaryColor = PixelArtFactory.GetRarityColor(rar),
                        AccentColor = Color.white
                    };

                    float mult = 1f + tierIdx * 0.45f;
                    switch (rc)
                    {
                        case RelicCategory.BulletMod:
                            if (i % 5 == 0) { def.DamageBonusPct = 0.12f * mult; def.ProjectileSizeMult = 0.2f; def.DescriptionCn = $"弹幕体积增大，全武器伤害提升{Mathf.RoundToInt(def.DamageBonusPct * 100)}%。"; }
                            else if (i % 10 == 6) { def.FireRateBonusPct = 0.13f * mult; def.DescriptionCn = $"射速+{Mathf.RoundToInt(def.FireRateBonusPct * 100)}%。"; }
                            else if (i % 10 == 1) { def.ExtraBounce = 1; def.FireRateBonusPct = 0.08f * mult; def.DescriptionCn = $"子弹打到墙上会再弹{def.ExtraBounce}次，射速+{Mathf.RoundToInt(def.FireRateBonusPct * 100)}%。"; }
                            else if (i % 5 == 2) { def.ExtraPierce = 1 + tierIdx / 2; def.CritChanceBonus = 0.05f * mult; def.DescriptionCn = $"所有弹幕穿透+{def.ExtraPierce}，暴击率+{Mathf.RoundToInt(def.CritChanceBonus * 100)}%。"; }
                            else if (i % 5 == 3) { def.GrantsHoming = true; def.DamageBonusPct = 0.08f * mult; def.DescriptionCn = $"赋予所有弹幕自动微追踪能力，伤害+{Mathf.RoundToInt(def.DamageBonusPct * 100)}%。"; }
                            else { def.ExtraProjectiles = tierIdx >= 3 ? 2 : 1; def.ReloadSpeedBonusPct = 0.12f * mult; def.DescriptionCn = $"每次开火额外多射出+{def.ExtraProjectiles}发弹丸，装填速度+{Mathf.RoundToInt(def.ReloadSpeedBonusPct * 100)}%。"; }
                            break;

                        case RelicCategory.EchoUpgrade:
                            def.EchoDurationBonus = 0.35f * mult;
                            def.EchoExtraShards = 2 + tierIdx;
                            def.MoveSpeedBonusPct = 0.05f + tierIdx * 0.02f;
                            def.DescriptionCn = $"相位残影持续时间+{def.EchoDurationBonus:F1}秒，引爆残影额外折射+{def.EchoExtraShards}枚追踪裂片，移速+{Mathf.RoundToInt(def.MoveSpeedBonusPct * 100)}%。";
                            break;

                        case RelicCategory.Vitality:
                            def.MaxHpHalfHeartsBonus = (i % 2 == 0) ? 2 + (tierIdx >= 3 ? 2 : 0) : 0;
                            def.ArmorGrant = (i % 2 == 1) ? 1 + tierIdx : (tierIdx >= 2 ? 1 : 0);
                            def.ReloadSpeedBonusPct = 0.08f;
                            def.DescriptionCn = $"生命上限+{def.MaxHpHalfHeartsBonus / 2}颗心，立即获得+{def.ArmorGrant}层护甲，装填+8%。";
                            break;

                        case RelicCategory.Fortune:
                            def.CoolnessDelta = 1 + tierIdx;
                            def.MoveSpeedBonusPct = 0.06f * mult;
                            def.CritChanceBonus = 0.04f * mult;
                            def.DescriptionCn = $"清誉度+{def.CoolnessDelta}（大幅提升房间钥匙/宝箱掉落率并缩短法器冷却），移速+{Mathf.RoundToInt(def.MoveSpeedBonusPct * 100)}%。";
                            break;

                        case RelicCategory.Elemental:
                            PayloadEffect pay = (PayloadEffect)((i % 15) + 1);
                            def.GrantedPayload = pay;
                            def.DamageBonusPct = 0.10f * mult;
                            def.DescriptionCn = $"为所有武器附加额外【{pay}】元素回响特效，全伤害+{Mathf.RoundToInt(def.DamageBonusPct * 100)}%。";
                            break;

                        case RelicCategory.Familiar:
                            def.GrantsFamiliar = true;
                            def.FamiliarType = i % 10;
                            def.FireRateBonusPct = 0.06f * mult;
                            def.DescriptionCn = $"召唤一只【{noun}】伴随玩家飞行协同射击，并拦截偶发敌弹，主人射速+{Mathf.RoundToInt(def.FireRateBonusPct * 100)}%。";
                            break;

                        case RelicCategory.CursedPact:
                            def.CurseDelta = 1 + (tierIdx >= 3 ? 1 : 0);
                            def.DamageBonusPct = 0.24f + tierIdx * 0.08f;
                            def.CritChanceBonus = 0.08f + tierIdx * 0.03f;
                            def.DescriptionCn = $"禁忌之力：熵值诅咒+{def.CurseDelta}，但全武器伤害暴涨+{Mathf.RoundToInt(def.DamageBonusPct * 100)}%，暴击率+{Mathf.RoundToInt(def.CritChanceBonus * 100)}%！";
                            break;
                    }

                    Register(def);
                    id++;
                }
            }
        }

        private static void BuildActiveRelics()
        {
            // 70件主动法器 (ID 211..280)，拥有10大鲜明主动技能原型×7阶变体
            (string key, string baseName, string desc)[] archetypes =
            {
                ("chrono_bell", "逆时停滞怀表", "展开全场子弹时间5秒：敌方移速与弹速降低70%，自身射速翻倍！"),
                ("echo_supernova", "万象折射圣棱", "立即清除全场敌方弹幕，并将其100%转化为追踪全屏怪物的友方星辰裂片！"),
                ("fate_dice", "欺诈命运骰", "重铸当前房间内所有掉落物/宝箱品质，并随机获赠铸币或灵钥！"),
                ("healing_pot", "老饕沸腾药膳锅", "在脚下架起药膳汤锅：回复1颗整心或护甲，并释放灼烧冲击波！"),
                ("meteor_anvil", "天降司炉神砧", "在准星区域召唤巨型赤铁神砧砸落，造成巨额范围重创并眩晕周围全部敌人！"),
                ("decoy_mirror", "幻象替身铜镜", "在原地召唤一具吸引全场仇恨的高能残影分身，持续吸收弹幕并连环爆炸！"),
                ("berserk_horn", "破阵狂想号角", "吹响黄金战号：8秒内无限弹药（不消耗备弹且无需装填）、伤害提升45%！"),
                ("shield_aegis", "超导磁暴护盾仪", "立即生成2层临时护甲并释放感电新星，麻痹房间内所有敌人！"),
                ("key_transmute", "炼金开锁秘匣", "无需消耗灵钥直接震开附近上锁宝箱，或将地面废渣点化为补给！"),
                ("star_barrage", "周天星雨令旗", "召唤24枚追踪星辰飞剑围绕自身齐射倾泻，横扫整座房间！")
            };

            string[] prefixes = { "青铜", "白银", "翡翠", "绯金", "黑曜", "星铸", "太古" };

            int id = 211;
            for (int k = 0; k < 70; k++)
            {
                var arch = archetypes[k % 10];
                int variant = k / 10;
                RarityTier rar = (RarityTier)Mathf.Clamp(variant * 5 / 7, 0, 4);
                float charge = Mathf.Max(140f, 360f - (int)rar * 40f);

                Register(new RelicDefinition
                {
                    Id = id,
                    Code = $"RLC_{id:D3}",
                    NameCn = $"{prefixes[variant]}·{arch.baseName}",
                    NameEn = $"Active {arch.key} Mk.{variant + 1}",
                    Category = RelicCategory.ActiveCatalyst,
                    Rarity = rar,
                    IsActive = true,
                    ActiveChargeNeeded = charge,
                    ActiveEffectKey = arch.key,
                    CoolnessDelta = variant >= 4 ? 1 : 0,
                    PrimaryColor = PixelArtFactory.GetRarityColor(rar),
                    AccentColor = new Color(1f, 0.9f, 0.35f),
                    DescriptionCn = $"【主动法器·F/Q键释放】{arch.desc}（充能需求：{charge:F0}伤害）"
                });
                id++;
            }
        }
    }
}
