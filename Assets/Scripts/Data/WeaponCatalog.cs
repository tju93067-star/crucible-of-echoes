using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 320种不重复可玩武器库（超越《挺进枪牢》~240把武器体量）+ 36 种器系共鸣 + 28 对合璧。
    /// 包含：8把职业初始无限弹药配枪 + 56把手工传奇签名神器 + 256把八大器系×16弹道×16元素词缀精调武器。
    /// </summary>
    public static class WeaponCatalog
    {
        private static List<WeaponDefinition> _all;
        private static Dictionary<int, WeaponDefinition> _byId;
        private static List<SynergyDefinition> _synergies;

        public static IReadOnlyList<WeaponDefinition> All
        {
            get { EnsureInitialized(); return _all; }
        }

        public static IReadOnlyList<SynergyDefinition> Synergies
        {
            get { EnsureInitialized(); return _synergies; }
        }

        public static WeaponDefinition Get(int id)
        {
            EnsureInitialized();
            return _byId.TryGetValue(id, out WeaponDefinition w) ? w : _all[0];
        }

        public static WeaponDefinition RollByRarity(RarityTier minTier, RarityTier maxTier, System.Random rng = null)
        {
            EnsureInitialized();
            List<WeaponDefinition> pool = new List<WeaponDefinition>();
            var odds = new List<float>();
            float sum = 0f;
            for (int i = 0; i < _all.Count; i++)
            {
                WeaponDefinition w = _all[i];
                if (w.MaxAmmo == -1) continue; // 不在宝箱掉落初始无限副武器
                if (w.Rarity < minTier || w.Rarity > maxTier) continue;
                float o = Odds(w);
                pool.Add(w);
                odds.Add(o);
                sum += o;
            }
            if (pool.Count == 0) return _all[Random.Range(0, _all.Count)];
            float roll = (rng != null ? (float)rng.NextDouble() : Random.value) * sum;
            for (int i = 0; i < pool.Count; i++) if ((roll -= odds[i]) <= 0f) return pool[i];
            return pool[pool.Count - 1];
        }

        /// <summary>名器比量产枪好抽得多；身上有一把，它的搭档更容易出现；已经有的很少再出。</summary>
        private static float Odds(WeaponDefinition w)
        {
            float o = w.IsSignature ? 6f : 1f;
            PlayerController p = PlayerController.Instance;
            if (p == null || GameManager.Instance == null || !GameManager.Instance.IsInRun) return o;
            int mate = GunPairs.Mate(w.Id);
            foreach (WeaponRuntimeInstance g in p.Arsenal)
            {
                if (g.Def.Id == w.Id) return o * 0.12f;
                if (mate > 0 && g.Def.Id == mate) o *= 5f;
            }
            return o;
        }

        public static SynergyDefinition CheckSynergy(WeaponDefinition a, WeaponDefinition b)
        {
            if (a == null || b == null || a.Id == b.Id) return null;
            EnsureInitialized();
            // 优先匹配专属神器组合，其次匹配八大流派跨系共鸣
            for (int i = 0; i < _synergies.Count; i++)
            {
                SynergyDefinition s = _synergies[i];
                if (s.SpecificWeaponA > 0 && s.SpecificWeaponB > 0)
                {
                    if ((a.Id == s.SpecificWeaponA && b.Id == s.SpecificWeaponB) ||
                        (a.Id == s.SpecificWeaponB && b.Id == s.SpecificWeaponA))
                        return s;
                }
            }
            for (int i = 0; i < _synergies.Count; i++)
            {
                SynergyDefinition s = _synergies[i];
                if (s.SpecificWeaponA < 0)
                {
                    if ((a.Family == s.FamilyA && b.Family == s.FamilyB) ||
                        (a.Family == s.FamilyB && b.Family == s.FamilyA))
                        return s;
                }
            }
            return null;
        }

        private static void EnsureInitialized()
        {
            if (_all != null) return;
            _all = new List<WeaponDefinition>(320);
            _byId = new Dictionary<int, WeaponDefinition>(320);
            _synergies = new List<SynergyDefinition>(128);

            BuildStarterWeapons();      // ID 1..8 (8把职业初始无限弹药武器)
            BuildSignatureWeapons();    // ID 9..64 (56把手工传奇与特色签名神器)
            BuildArchetypeMatrix();     // ID 65..320 (256把八大流派×16弹道×16特效独特组合武器)
            BuildSynergyCatalog();      // 36 种器系共鸣 + 28 对合璧
        }

        private static void Register(WeaponDefinition def)
        {
            _all.Add(def);
            _byId[def.Id] = def;
        }

        private static void BuildStarterWeapons()
        {
            AddSig(1, "余烬燧发铳", "Ember Flintlock", WeaponFamily.PyroClockwork, RarityTier.D_Ash,
                FirePattern.SinglePrecision, PayloadEffect.IgniteBurn, 9.5f, 4.2f, 8, -1, 1, 3f,
                "巡炉学徒标配的赤铜短铳，永不枯竭的炉芯火种能稳定点燃目标。", 1.0f, 17f);
            AddSig(2, "织星梭短杖", "Starshuttle Wand", WeaponFamily.AstralLoom, RarityTier.D_Ash,
                FirePattern.AlternatingWave, PayloadEffect.EchoRefract, 8.2f, 4.8f, 10, -1, 1, 4f,
                "穿过自身相位残影时，星梭弹会自动一分为三折射追敌。", 0.95f, 18f);
            AddSig(3, "断弦短笛铳", "Broken Piccolo", WeaponFamily.HarmonicVox, RarityTier.D_Ash,
                FirePattern.RicochetPrism, PayloadEffect.CritChain, 8.8f, 4.5f, 9, -1, 1, 2f,
                "以裂铜短笛改装的音律手铳，音符可在石墙间清脆弹跳。", 0.9f, 19f);
            AddSig(4, "青锋狼毫管", "Wolfhair Brushgun", WeaponFamily.InkSpirit, RarityTier.D_Ash,
                FirePattern.RapidStream, PayloadEffect.InkBlind, 7.6f, 5.4f, 12, -1, 1, 5f,
                "甩出凌厉墨滴使怪物视线模糊、弹幕偏航。", 1.0f, 16.5f);
            AddSig(5, "寒露滴管枪", "Frostdew Pipette", WeaponFamily.CryoAlchemy, RarityTier.D_Ash,
                FirePattern.SinglePrecision, PayloadEffect.FrostChill, 9.2f, 4.0f, 8, -1, 1, 2f,
                "炼金学徒防身用的恒温冷凝滴管，命中附带霜缓效果。", 1.05f, 17.5f);
            AddSig(6, "脉冲铆钉枪", "Pulse Riveter", WeaponFamily.VoltRail, RarityTier.D_Ash,
                FirePattern.PiercingBeam, PayloadEffect.VoltShock, 10.0f, 3.8f, 7, -1, 1, 1f,
                "磁枢机兵腕部内置的高速电磁铆钉发射器，具备1层穿透。", 1.0f, 23f);
            AddSig(7, "荧菌吹箭筒", "Glowspore Blowpipe", WeaponFamily.MycoBiotic, RarityTier.D_Ash,
                FirePattern.HomingSwarm, PayloadEffect.SporeInfect, 7.8f, 4.6f, 9, -1, 1, 6f,
                "吹出微弧追踪的毒蕈刺针，击杀目标后爆出孢子微粒。", 0.9f, 15f);
            AddSig(8, "老卤胡椒研磨铳", "Pepper Mill Blaster", WeaponFamily.GourmetOddity, RarityTier.D_Ash,
                FirePattern.SpreadFan, PayloadEffect.WallSlam, 5.2f, 3.4f, 6, -1, 3, 18f,
                "拧动握把即可喷出三粒呛鼻爆裂黑胡椒，近身击退极强。", 1.1f, 15.5f);
        }

        private static void BuildSignatureWeapons()
        {
            var sigs = new (int id, string cn, string en, WeaponFamily fam, RarityTier rar, FirePattern pat, PayloadEffect pay, float dmg, float rate, int mag, int ammo, int pellets, float spread, string lore)[]
            {
                (9, "万有引力怀表", " Newtonian Pocketwatch", WeaponFamily.AstralLoom, RarityTier.S_Mythic, FirePattern.GravitySingularity, PayloadEffect.GravityPull, 34f, 1.4f, 4, 80, 1, 0f, "射出停滞时间的微型黑洞，将周围孽物强行拽入奇点碾碎。"),
                (10, "断弦琵琶·裂霜", "Frost-Shatter Pipa", WeaponFamily.HarmonicVox, RarityTier.S_Mythic, FirePattern.RhythmFinale, PayloadEffect.FrostChill, 22f, 4.5f, 12, 240, 2, 10f, "每三拍急促冰弦音后，第四拍迸发冰封全场的巨型裂霜和弦！"),
                (11, "麻辣鸳鸯高压锅", "Twin-Broth Pressure Pot", WeaponFamily.GourmetOddity, RarityTier.A_Crimson, FirePattern.AlternatingWave, PayloadEffect.IgniteBurn, 18f, 5.2f, 20, 320, 2, 14f, "左管喷射红油烈焰，右管泼洒骨汤冰雾，令敌人冰火两重天。"),
                (12, "墨鸦诏书", "Edict of Ink Crows", WeaponFamily.InkSpirit, RarityTier.A_Crimson, FirePattern.HomingSwarm, PayloadEffect.InkBlind, 13.5f, 6.0f, 18, 360, 3, 28f, "展开古卷放飞三只啼鸣墨鸦，自动寻猎房间内一切活物。"),
                (13, "司炉的失落吹管", "Archwarden's Blowtorch", WeaponFamily.PyroClockwork, RarityTier.S_Mythic, FirePattern.GatlingSpinUp, PayloadEffect.ArmorSunder, 11.5f, 12.5f, 60, 600, 1, 7f, "按住扳机越久炉温越高，射速飙升至狂暴赤白火流并融化护甲。"),
                (14, "超新星八音盒", "Supernova Musicbox", WeaponFamily.AstralLoom, RarityTier.S_Mythic, FirePattern.OrbitingBlades, PayloadEffect.EchoRefract, 19f, 3.2f, 10, 180, 3, 36f, "摇动发条放出环绕周身旋转的璀璨星辰音符，抵消并粉碎近身敌人。"),
                (15, "雷帝磁暴狙击轨", "Emperor's Gauss Rail", WeaponFamily.VoltRail, RarityTier.S_Mythic, FirePattern.PiercingBeam, PayloadEffect.VoltShock, 58f, 1.2f, 5, 75, 1, 0f, "贯穿整座房间的超高速电磁浆束，在所有命中者之间拉出耀眼电网。"),
                (16, "噬梦菌伞大炮", "Dream-Eater Sporocarp", WeaponFamily.MycoBiotic, RarityTier.A_Crimson, FirePattern.ClusterMortar, PayloadEffect.SporeInfect, 28f, 1.8f, 6, 110, 1, 4f, "发射巨型发光菌球，落地炸裂成八颗四散弹跳的嗜血孢子。"),
                (17, "极昼液氮喷雾器", "Polar Nitrogen Sprayer", WeaponFamily.CryoAlchemy, RarityTier.B_Jade, FirePattern.RapidStream, PayloadEffect.FrostChill, 8.5f, 11f, 45, 500, 2, 16f, "持续喷吐零下两百度的极寒白雾，瞬间将冲锋怪冻成冰雕。"),
                (18, "悖论逆时左轮", "Paradox Chrono-Revolver", WeaponFamily.AstralLoom, RarityTier.A_Crimson, FirePattern.RicochetPrism, PayloadEffect.TimeDilation, 24f, 3.6f, 6, 150, 1, 2f, "子弹每次反弹都会张开局部时间减速泡，随熵值诅咒暴涨威力。"),
                (19, "赤铁圆锯发射器", "Red-Iron Buzzsaw Launcher", WeaponFamily.PyroClockwork, RarityTier.B_Jade, FirePattern.RicochetPrism, PayloadEffect.ArmorSunder, 19f, 3.0f, 8, 160, 1, 3f, "高速旋转的烧红齿轮锯片，在墙壁间疯狂弹射切割。"),
                (20, "兰亭狂草泼墨炮", "Wild Cursive Cannon", WeaponFamily.InkSpirit, RarityTier.S_Mythic, FirePattern.SpreadFan, PayloadEffect.SplitOnHit, 16f, 2.4f, 8, 140, 5, 32f, "一笔挥出五道浓墨剑气，命中后如笔锋炸裂般再次绽开十字墨花。"),
                (21, "回旋爆椒飞去来", "Chili Boomerang", WeaponFamily.GourmetOddity, RarityTier.B_Jade, FirePattern.BoomerangReturn, PayloadEffect.IgniteBurn, 16.5f, 3.8f, 10, 220, 2, 18f, "烤到焦脆的魔鬼椒回旋镖，飞出与折返可造成双重灼烧切割。"),
                (22, "禁忌噬魂骨笛", "Cursed Bone Flute", WeaponFamily.HarmonicVox, RarityTier.A_Crimson, FirePattern.DoubleHelix, PayloadEffect.CursedFury, 17f, 4.8f, 16, 260, 2, 8f, "吹奏幽冥双螺旋音波，持有者背负的熵值诅咒越深，音刃越致命。"),
                (23, "双极特斯拉线圈铳", "Bipolar Tesla Coil", WeaponFamily.VoltRail, RarityTier.A_Crimson, FirePattern.ChainLightning, PayloadEffect.VoltShock, 15f, 5.5f, 20, 300, 1, 5f, "无需精确瞄准，高压电弧会自动咬住视野内最近的金属与血肉。"),
                (24, "翡翠荆棘鞭铳", "Jade Bramble Lash", WeaponFamily.MycoBiotic, RarityTier.B_Jade, FirePattern.DoubleHelix, PayloadEffect.VampiricLeech, 13f, 5.0f, 18, 280, 2, 10f, "两条交缠抽击的活体毒藤弹道，击倒猎物时有几率反哺护盾微粒。"),
                (25, "冰棱万花筒", "Icicle Kaleidoscope", WeaponFamily.CryoAlchemy, RarityTier.A_Crimson, FirePattern.SpreadFan, PayloadEffect.EchoRefract, 12f, 2.8f, 10, 180, 6, 38f, "透过六棱冰晶折射出绚丽冰锥扇面，穿过残影时化作漫天暴风雪。"),
                (26, "蒸汽风琴火箭排", "Steam Calliope Pod", WeaponFamily.PyroClockwork, RarityTier.A_Crimson, FirePattern.HomingSwarm, PayloadEffect.IgniteBurn, 14f, 3.5f, 12, 200, 4, 35f, "每扣扳机便伴随汽笛轰鸣齐射四枚微型蒸汽追踪火箭！"),
                (27, "爆米花集束迫击筒", "Popcorn Cluster Mortar", WeaponFamily.GourmetOddity, RarityTier.B_Jade, FirePattern.ClusterMortar, PayloadEffect.WallSlam, 22f, 2.0f, 6, 120, 1, 5f, "焦糖玉米粒受热轰然爆开，炸出满屋乱蹦的高温爆米花弹！"),
                (28, "星象仪浮游棱镜", "Orrery Prism Rifle", WeaponFamily.AstralLoom, RarityTier.B_Jade, FirePattern.PiercingBeam, PayloadEffect.CritChain, 21f, 3.2f, 12, 200, 1, 0f, "模拟星辰连珠的细密紫晶射线，一旦暴击便自动折向下一名敌人。"),
                (29, "碑拓镇魂大印", "Stele Seal Launcher", WeaponFamily.InkSpirit, RarityTier.B_Jade, FirePattern.SinglePrecision, PayloadEffect.WallSlam, 36f, 1.5f, 5, 95, 1, 1f, "轰出沉重如山的朱砂石印，将怪物狠狠拍在石墙上震晕重创！"),
                (30, "黄金炼金点金铳", "Auric Transmuter", WeaponFamily.CryoAlchemy, RarityTier.S_Mythic, FirePattern.RapidStream, PayloadEffect.TransmuteGold, 15.5f, 7.5f, 28, 420, 1, 3f, "禁忌水银凝练的黄金弹流，被击毙的孽物有高概率化作满地璀璨铸币。"),
                (31, "镇墓铜钟震波炮", "Gravebell Woofer", WeaponFamily.HarmonicVox, RarityTier.B_Jade, FirePattern.SpreadFan, PayloadEffect.WallSlam, 11f, 2.6f, 8, 150, 5, 45f, "敲响古钟震出半圆形金色音浪，能把整群扑来的怪物推回墙角。"),
                (32, "深渊腐殖布雷器", "Humus Spore-Miner", WeaponFamily.MycoBiotic, RarityTier.C_Cobalt, FirePattern.HazardMine, PayloadEffect.SporeInfect, 27f, 2.5f, 8, 140, 1, 8f, "在地面播撒隐形感应菌雷，踩中的敌人会被剧毒孢子云吞没。"),
                (33, "磁悬浮飞轮切割机", "Mag-Lev Disc Thrower", WeaponFamily.VoltRail, RarityTier.B_Jade, FirePattern.BoomerangReturn, PayloadEffect.VoltShock, 18f, 3.6f, 10, 200, 1, 2f, "高速磁浮圆盘穿透整列敌人后受磁力召回手中。"),
                (34, "熔核重型火枪", "Magma Core Arquebus", WeaponFamily.PyroClockwork, RarityTier.C_Cobalt, FirePattern.SinglePrecision, PayloadEffect.IgniteBurn, 26f, 1.9f, 6, 120, 1, 2f, "灰烬锻坊督军的制式重火器，朴实无华却一枪入魂。"),
                (35, "霜花手里剑匣", "Frostpetal Shuriken Box", WeaponFamily.CryoAlchemy, RarityTier.C_Cobalt, FirePattern.SpreadFan, PayloadEffect.FrostChill, 9.5f, 4.2f, 12, 240, 3, 20f, "连甩三枚六角冰花飞镖，轻巧迅捷。"),
                (36, "回音壁双管猎铳", "Echo-Wall Coachgun", WeaponFamily.HarmonicVox, RarityTier.C_Cobalt, FirePattern.SpreadFan, PayloadEffect.EchoRefract, 8.5f, 2.2f, 4, 110, 6, 30f, "双管齐鸣震耳欲聋，弹丸在狭小走廊中威力惊人。"),
                (37, "朱砂符箓连发匣", "Cinnabar Talisman Repeater", WeaponFamily.InkSpirit, RarityTier.C_Cobalt, FirePattern.AlternatingWave, PayloadEffect.IgniteBurn, 11f, 5.8f, 16, 280, 1, 4f, "急速射出贴满爆炎咒文的黄纸符剑。"),
                (38, "星尘散射猎弓", "Stardust Scatterbow", WeaponFamily.AstralLoom, RarityTier.C_Cobalt, FirePattern.SpreadFan, PayloadEffect.EchoRefract, 10f, 3.1f, 10, 180, 4, 22f, "拉满无形星弦，一次射出四支流光星矢。"),
                (39, "电鳗生物脉冲枪", "Eel Bio-Pulser", WeaponFamily.MycoBiotic, RarityTier.C_Cobalt, FirePattern.ChainLightning, PayloadEffect.VoltShock, 13f, 4.4f, 14, 240, 1, 4f, "共生电鳗在透明营养腔中放电，激发出跳跃生物电流。"),
                (40, "糖葫芦穿刺长铳", "Candied Hawthorn Skewer", WeaponFamily.GourmetOddity, RarityTier.C_Cobalt, FirePattern.PiercingBeam, PayloadEffect.FrostChill, 20f, 2.7f, 8, 150, 1, 1f, "裹满晶莹冰糖壳的山楂串，能一串穿起三个倒霉怪物！"),
                (41, "赤铜齿轮冲锋铳", "Brass Gear SMG", WeaponFamily.PyroClockwork, RarityTier.C_Cobalt, FirePattern.RapidStream, PayloadEffect.None, 7.2f, 9.5f, 32, 420, 1, 8f, "高射速齿轮供弹冲锋枪，近中距离压制利器。"),
                (42, "天枢星轨激光笔", "Celestial Laser Stylus", WeaponFamily.AstralLoom, RarityTier.A_Crimson, FirePattern.PiercingBeam, PayloadEffect.ArmorSunder, 16f, 8.0f, 30, 380, 1, 0f, "观星长老用以在铁板上刻印星图的极细高能光束。"),
                (43, "葬礼管风琴重炮", "Requiem Pipe-Organ", WeaponFamily.HarmonicVox, RarityTier.S_Mythic, FirePattern.SpreadFan, PayloadEffect.CritChain, 15f, 2.5f, 10, 180, 7, 42f, "七根黄金音管同时轰鸣，奏响埋葬司炉长的恢弘安魂曲。"),
                (44, "水墨锦鲤跃龙门", "Ink Koi Launcher", WeaponFamily.InkSpirit, RarityTier.A_Crimson, FirePattern.DoubleHelix, PayloadEffect.SplitOnHit, 17f, 4.0f, 14, 220, 2, 10f, "黑白双色水墨锦鲤在空中盘旋交跃，撞击目标时化作浪花飞溅。"),
                (45, "绝对零度寂灭炮", "Absolute Zero Singularity", WeaponFamily.CryoAlchemy, RarityTier.S_Mythic, FirePattern.GravitySingularity, PayloadEffect.FrostChill, 38f, 1.2f, 4, 72, 1, 0f, "冻结空间本身的苍白冰球，将周围一切牵引并永恒冰封。"),
                (46, "雷神之锤磁轨霰弹", "Mjolnir Rail-Shotgun", WeaponFamily.VoltRail, RarityTier.S_Mythic, FirePattern.SpreadFan, PayloadEffect.VoltShock, 13.5f, 2.4f, 8, 140, 6, 28f, "六发超导电磁弹丸落地瞬间彼此拉出狂暴电网！"),
                (47, "万菌之母巢穴炮", "Hive-Mother Launcher", WeaponFamily.MycoBiotic, RarityTier.S_Mythic, FirePattern.HomingSwarm, PayloadEffect.VampiricLeech, 12.5f, 5.5f, 24, 360, 4, 40f, "释放饥渴难耐的荧光噬灵蜂群，吞噬敌军生命反哺宿主。"),
                (48, "满汉全席旋转餐盘", "Imperial Banquet Spinner", WeaponFamily.GourmetOddity, RarityTier.S_Mythic, FirePattern.OrbitingBlades, PayloadEffect.IgniteBurn, 21f, 3.5f, 14, 220, 4, 45f, "四道滚烫名菜化作高速旋转的护身飞碟，碰谁烫谁！"),
                (49, "余烬地雷投掷器", "Cinder Mine Layer", WeaponFamily.PyroClockwork, RarityTier.B_Jade, FirePattern.HazardMine, PayloadEffect.IgniteBurn, 32f, 2.4f, 8, 130, 1, 6f, "布置高热蒸汽感应雷，诱敌深入后连环引爆。"),
                (50, "折光星棱三叉戟", "Refractor Trident", WeaponFamily.AstralLoom, RarityTier.B_Jade, FirePattern.SpreadFan, PayloadEffect.EchoRefract, 13f, 3.4f, 12, 210, 3, 16f, "三道平行星光齐射，穿过相位残影可化作九星连珠。"),
                (51, "节拍器精准步枪", "Metronome Carbine", WeaponFamily.HarmonicVox, RarityTier.B_Jade, FirePattern.RhythmFinale, PayloadEffect.ArmorSunder, 15f, 5.0f, 16, 260, 1, 1.5f, "严格遵循四四拍律动的机械卡宾枪，第四发必定重创破甲。"),
                (52, "判官夺命朱笔", "Judge's Verdict Brush", WeaponFamily.InkSpirit, RarityTier.A_Crimson, FirePattern.SinglePrecision, PayloadEffect.CursedFury, 44f, 1.6f, 6, 100, 1, 0.5f, "一勾断生死，背负诅咒时可一笔勾销精英孽物半数生机。"),
                (53, "冰雹加特林机炮", "Hailstorm Gatling", WeaponFamily.CryoAlchemy, RarityTier.A_Crimson, FirePattern.GatlingSpinUp, PayloadEffect.FrostChill, 9.5f, 13.5f, 70, 650, 1, 9f, "预热完毕后倾泻暴风雪般的尖锐冰雹弹幕！"),
                (54, "超导浮游磁极匣", "Mag-Bit Drone Dispenser", WeaponFamily.VoltRail, RarityTier.B_Jade, FirePattern.OrbitingBlades, PayloadEffect.VoltShock, 14.5f, 3.8f, 12, 220, 2, 20f, "释放环绕周身的电磁浮游子机，持续电击靠近的威胁。"),
                (55, "腐毒爆浆迫击炮", "Blight Glob Mortar", WeaponFamily.MycoBiotic, RarityTier.B_Jade, FirePattern.ClusterMortar, PayloadEffect.InkBlind, 24f, 1.9f, 6, 120, 1, 5f, "抛射粘稠菌团炸成漫天致盲毒雾。"),
                (56, "冰镇柠檬气泡水枪", "Fizzy Limonade Blaster", WeaponFamily.GourmetOddity, RarityTier.C_Cobalt, FirePattern.RapidStream, PayloadEffect.FrostChill, 8.0f, 8.8f, 30, 400, 1, 6f, "摇晃越猛气压越足，清爽气泡暗藏刺骨寒意。"),
                (57, "熔炉铁砧重锤炮", "Anvil Slug Cannon", WeaponFamily.PyroClockwork, RarityTier.A_Crimson, FirePattern.SinglePrecision, PayloadEffect.WallSlam, 52f, 1.1f, 4, 68, 1, 0f, "直接把整块烧红铁砧轰出去的莽夫重炮，撞墙即碎骨！"),
                (58, "群星陨落召唤杖", "Starfall Scepter", WeaponFamily.AstralLoom, RarityTier.A_Crimson, FirePattern.ClusterMortar, PayloadEffect.GravityPull, 30f, 1.8f, 6, 110, 1, 4f, "引落微型陨星砸向敌阵，余波产生向心引力坍缩。"),
                (59, "回旋战鼓飞盘", "Tambourine Chakram", WeaponFamily.HarmonicVox, RarityTier.C_Cobalt, FirePattern.BoomerangReturn, PayloadEffect.CritChain, 14f, 3.8f, 10, 210, 1, 3f, "边缘镶满锋利铜钹的回旋环刃，每次命中都发出清脆镲音。"),
                (60, "拓印活字散弹匣", "Movable-Type Blunderbuss", WeaponFamily.InkSpirit, RarityTier.B_Jade, FirePattern.SpreadFan, PayloadEffect.InkBlind, 9.2f, 2.5f, 8, 160, 6, 34f, "抓起一把铅铸活字塞进炮管轰出，字字珠玑、字字见血。"),
                (61, "寒霜折返冰轮", "Glacier Boomerang", WeaponFamily.CryoAlchemy, RarityTier.B_Jade, FirePattern.BoomerangReturn, PayloadEffect.SplitOnHit, 16f, 3.3f, 10, 190, 1, 3f, "寒冰凝铸的锯齿飞轮，命中敌人时迸溅十字冰渣。"),
                (62, "电磁折线弹球枪", "Pinball Volt Launcher", WeaponFamily.VoltRail, RarityTier.B_Jade, FirePattern.RicochetPrism, PayloadEffect.VoltShock, 16.5f, 4.0f, 12, 220, 1, 3f, "把整座地牢房间变成狂暴电光弹球台！"),
                (63, "寄生藤蔓陷阱铳", "Vine Snare Gun", WeaponFamily.MycoBiotic, RarityTier.C_Cobalt, FirePattern.HazardMine, PayloadEffect.TimeDilation, 21f, 2.8f, 8, 150, 1, 5f, "布下缠绕菌丝陷阱，大幅拖慢踏入区域的一切猎物。"),
                (64, "火焰回转寿司铳", "Flaming Sushi Conveyor", WeaponFamily.GourmetOddity, RarityTier.A_Crimson, FirePattern.RhythmFinale, PayloadEffect.IgniteBurn, 16f, 5.2f, 16, 280, 2, 10f, "炙烤三文鱼与芥末炸弹轮番上阵，第四拍奉上主厨特制烈焰重击！")
            };

            foreach (var x in sigs)
            {
                AddSig(x.id, x.cn, x.en, x.fam, x.rar, x.pat, x.pay, x.dmg, x.rate, x.mag, x.ammo, x.pellets, x.spread, x.lore);
            }
        }

        private static void AddSig(int id, string cn, string en, WeaponFamily fam, RarityTier rar,
            FirePattern pat, PayloadEffect pay, float dmg, float rate, int mag, int ammo, int pellets, float spread, string lore,
            float reload = 1.15f, float projSpd = 18.5f)
        {
            Color baseCol = PixelArtFactory.GetFamilyColor(fam);
            Color accCol = Color.Lerp(PixelArtFactory.GetRarityColor(rar), Color.white, 0.25f);
            Register(new WeaponDefinition
            {
                Id = id,
                Code = $"WPN_{id:D3}",
                NameCn = cn,
                NameEn = en,
                Family = fam,
                Rarity = rar,
                Pattern = pat,
                Payload = pay,
                BaseDamage = dmg,
                FireRate = rate,
                MagazineSize = mag,
                MaxAmmo = ammo,
                ReloadTime = reload,
                ProjectileSpeed = projSpd,
                ProjectilesPerShot = pellets,
                SpreadAngle = spread,
                PierceCount = pat == FirePattern.PiercingBeam || pat == FirePattern.BoomerangReturn ? 3 : 0,
                BounceCount = pat == FirePattern.RicochetPrism ? 2 : 0,
                Knockback = pat == FirePattern.SpreadFan || pay == PayloadEffect.WallSlam ? 5.5f : 2.2f,
                CritChance = 0.08f + (int)rar * 0.03f,
                CurseBonus = pay == PayloadEffect.CursedFury ? 1 : 0,
                PrimaryColor = baseCol,
                AccentColor = accCol,
                PixelShapeSeed = id * 37 + (int)pat * 7,
                IsSignature = true,
                LoreCn = lore
            });
        }

        private static void BuildArchetypeMatrix()
        {
            // 256把系统化独创组合武器 (ID 65..320)：8大器系 × 32种不重复(弹道×特效×枪身形制)
            string[][] familyPrefixes =
            {
                new[] { "赤炉", "蒸汽", "熔铁", "焦炭", "火锻", "炽轮", "铜釜", "烬脉" },
                new[] { "星璇", "天穹", "虚光", "曜石", "月蚀", "星渊", "极光", "宿命" },
                new[] { "金钟", "银弦", "狂想", "颤音", "天籁", "破阵", "回响", "夜曲" },
                new[] { "玄墨", "丹青", "狂草", "拓碑", "竹简", "狼毫", "朱砂", "画魂" },
                new[] { "凛霜", "寒髓", "冰魄", "雪暴", "凝露", "极寒", "雾凇", "冻土" },
                new[] { "雷枢", "磁暴", "电弧", "超导", "紫电", "脉冲", "阳极", "震雷" },
                new[] { "腐殖", "荧光", "荆棘", "毒蕈", "共生", "蚀骨", "孢云", "幽菌" },
                new[] { "爆炒", "浓汤", "蜜汁", "炭烤", "椒麻", "冰糖", "铁板", "秘卤" }
            };

            string[] patternNouns =
            {
                "长铳", "连发枪", "转管机炮", "散弹铳",
                "双管猎枪", "双螺旋杖", "回旋飞刃", "护身星环",
                "折光棱镜", "电弧发射器", "坍缩球炮", "子母臼炮",
                "贯通射线仪", "蜂群发射匣", "布雷投射器", "四拍奏鸣铳"
            };

            string[] payloadTag =
            {
                "制式", "焚炎", "凝霜", "惊雷", "墨蚀", "噬孢", "折影", "碎甲",
                "汲魂", "牵引", "滞时", "撼山", "连暴", "裂星", "咒怨", "点金"
            };

            int nextId = 65;
            for (int f = 0; f < 8; f++)
            {
                WeaponFamily fam = (WeaponFamily)f;
                for (int k = 0; k < 32; k++)
                {
                    int patIdx = (k + f * 3) % 16;
                    int payIdx = (k * 5 + f * 2 + 1) % 16;
                    FirePattern pat = (FirePattern)patIdx;
                    PayloadEffect pay = (PayloadEffect)payIdx;
                    RarityTier rar = (RarityTier)Mathf.Clamp((k / 7) + (k % 5 == 4 ? 1 : 0), 0, 4);

                    string prefix = familyPrefixes[f][k % 8];
                    string pTag = payloadTag[payIdx];
                    string noun = patternNouns[patIdx];
                    string nameCn = $"{prefix}·{pTag}{noun}";
                    string nameEn = $"{fam} {pat} Mk.{k + 1}";

                    int pellets = pat switch
                    {
                        FirePattern.SpreadFan => 4 + (k % 3),
                        FirePattern.AlternatingWave => 2,
                        FirePattern.DoubleHelix => 2,
                        FirePattern.OrbitingBlades => 2 + (k % 2),
                        FirePattern.HomingSwarm => 2 + (k % 3),
                        _ => 1
                    };

                    float rate = pat switch
                    {
                        FirePattern.GatlingSpinUp => 10.5f + (k % 4),
                        FirePattern.RapidStream => 7.5f + (k % 3),
                        FirePattern.GravitySingularity => 1.35f,
                        FirePattern.ClusterMortar => 1.75f,
                        FirePattern.SinglePrecision => 2.6f + (k % 3) * 0.4f,
                        _ => 3.6f + (k % 4) * 0.45f
                    };

                    float tierMult = 1f + (int)rar * 0.22f;
                    float baseDmg = (24f / Mathf.Max(1f, pellets * 0.72f)) * (3.8f / Mathf.Max(1.3f, rate)) * tierMult;
                    baseDmg = Mathf.Clamp(Mathf.Round(baseDmg * 10f) / 10f, 4.5f, 56f);

                    int mag = Mathf.Clamp(Mathf.RoundToInt(rate * 3.2f), 4, 64);
                    int maxAmmo = Mathf.Clamp(mag * (14 + (int)rar * 2), 60, 720);
                    float spread = pat == FirePattern.SpreadFan ? 26f + (k % 3) * 6f : (pat == FirePattern.RapidStream || pat == FirePattern.GatlingSpinUp ? 6f : 3f);

                    Color c1 = Color.Lerp(PixelArtFactory.GetFamilyColor(fam), new Color(((k * 53) % 255) / 255f, ((k * 97) % 255) / 255f, ((k * 149) % 255) / 255f), 0.25f);
                    Color c2 = Color.Lerp(PixelArtFactory.GetRarityColor(rar), Color.white, 0.2f);

                    Register(new WeaponDefinition
                    {
                        Id = nextId,
                        Code = $"WPN_{nextId:D3}",
                        NameCn = nameCn,
                        NameEn = nameEn,
                        Family = fam,
                        Rarity = rar,
                        Pattern = pat,
                        Payload = pay,
                        BaseDamage = baseDmg,
                        FireRate = rate,
                        MagazineSize = mag,
                        MaxAmmo = maxAmmo,
                        ReloadTime = Mathf.Clamp(1.45f - (int)rar * 0.08f, 0.85f, 1.5f),
                        ProjectileSpeed = pat == FirePattern.PiercingBeam ? 27f : (pat == FirePattern.GravitySingularity ? 9.5f : 16.5f + (k % 5) * 1.3f),
                        ProjectilesPerShot = pellets,
                        SpreadAngle = spread,
                        PierceCount = (pat == FirePattern.PiercingBeam || pat == FirePattern.BoomerangReturn) ? 2 + (int)rar / 2 : (pay == PayloadEffect.ArmorSunder ? 1 : 0),
                        BounceCount = pat == FirePattern.RicochetPrism ? ((int)rar >= 3 ? 2 : 1) : 0,
                        Knockback = pay == PayloadEffect.WallSlam ? 6.5f : 2.0f + (int)rar * 0.3f,
                        CritChance = 0.06f + (int)rar * 0.03f + (pay == PayloadEffect.CritChain ? 0.08f : 0f),
                        CurseBonus = pay == PayloadEffect.CursedFury ? 1 : 0,
                        PrimaryColor = c1,
                        AccentColor = c2,
                        PixelShapeSeed = nextId * 19 + patIdx * 11 + payIdx,
                        IsSignature = false,
                        LoreCn = $"由【{LoreAndClassesDatabase.GetFamilyNameCn(fam)}】工坊锻造的{LoreAndClassesDatabase.GetRarityNameCn(rar)}器灵，兼具【{noun}】弹道与【{pTag}】回响特性。"
                    });
                    nextId++;
                }
            }
        }

        private static void BuildSynergyCatalog()
        {
            // 36 种器系共鸣：手里这把和下一把属于哪两系，就得哪种加成
            string[,] pairNames =
            {
                { "双炉过载", "星火燎原", "烈焰战歌", "火墨丹青", "冰火两仪", "雷火交加", "菌火焚原", "猛火爆炒" },
                { "星火燎原", "群星归位", "天球交响", "星图画卷", "极光星霜", "脉冲星暴", "虚空菌毯", "星空夜宴" },
                { "烈焰战歌", "天球交响", "万籁俱寂", "琴棋书画", "凛冬咏叹", "电音狂潮", "森林絮语", "饕餮战鼓" },
                { "火墨丹青", "星图画卷", "琴棋书画", "笔走龙蛇", "寒江独钓", "雷霆敕令", "枯木逢春", "食谱真传" },
                { "冰火两仪", "极光星霜", "凛冬咏叹", "寒江独钓", "永冻冰河", "超导零度", "冬虫夏草", "冰镇刺身" },
                { "雷火交加", "脉冲星暴", "电音狂潮", "雷霆敕令", "超导零度", "万钧雷池", "生物电脉冲", "电磁火锅" },
                { "菌火焚原", "虚空菌毯", "森林絮语", "枯木逢春", "冬虫夏草", "生物电脉冲", "万菌狂潮", "鲜菇浓汤" },
                { "猛火爆炒", "星空夜宴", "饕餮战鼓", "食谱真传", "冰镇刺身", "电磁火锅", "鲜菇浓汤", "满汉神威" }
            };

            int synCount = 0;
            for (int i = 0; i < 8; i++)
            {
                for (int j = i; j < 8; j++)
                {
                    synCount++;
                    string title = pairNames[i, Mathf.Min(j, 7)];
                    PayloadEffect bonusPay = (PayloadEffect)((i + j + 1) % 15 + 1);
                    _synergies.Add(new SynergyDefinition
                    {
                        Id = $"SYN_{synCount:D3}",
                        NameCn = $"【共鸣·{title}】",
                        FamilyA = (WeaponFamily)i,
                        FamilyB = (WeaponFamily)j,
                        SpecificWeaponA = -1,
                        SpecificWeaponB = -1,
                        DamageMultiplier = i == j ? 1.18f : 1.24f,
                        BonusProjectiles = (i + j) % 3 == 0 ? 1 : 0,
                        BonusPayload = bonusPay,
                        DescriptionCn = $"主副武器达成{title}共鸣：伤害提升{(i == j ? 18 : 24)}%，射击附加额外元素回响！"
                    });
                }
            }

            // 28 对合璧，写在 GunPairs 里
            foreach (GunPairs.Pair p in GunPairs.All)
            {
                synCount++;
                _synergies.Add(new SynergyDefinition
                {
                    Id = $"SYN_{synCount:D3}",
                    NameCn = $"【合璧·{p.NameCn}】",
                    FamilyA = _byId[p.A].Family,
                    FamilyB = _byId[p.B].Family,
                    SpecificWeaponA = p.A,
                    SpecificWeaponB = p.B,
                    DamageMultiplier = 1.25f,
                    BonusProjectiles = 0,
                    BonusPayload = p.Pay,
                    Pair = p,
                    DescriptionCn = $"《{_byId[p.A].NameCn}》与《{_byId[p.B].NameCn}》合璧：伤害+25%，{p.Text}！"
                });
            }
        }
    }
}
