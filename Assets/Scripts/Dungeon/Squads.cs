using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 每波敌人按一套打法来搭配，不是随便抓几只。
    /// 字母是怪的类型，后面的符号是站位：^ 顶在前面，_ 躲在远处，&lt; 从侧面和背后来，+ 守在房间中间。
    /// 从左往右取，人数不够时先舍掉后面的，所以前四个就要能成一套。
    /// </summary>
    public static class Squads
    {
        public enum Spot { Front, Back, Flank, Middle }

        private struct Squad
        {
            public string Name, Line;
            public float Plain, Pits; // 没有洞的房间和有洞的房间里各有多容易出现
            public int From;          // 第几层开始出现
            public int Home;          // 只属于第几层（从 1 数），0 是哪层都能来
        }

        private static readonly Squad[] All =
        {
            new Squad { Name = "巡逻队", Line = "K^ K< B^ L_ K< S^ K_ A< K^", Plain = 1.0f, Pits = 0.8f },
            new Squad { Name = "盾墙",   Line = "S^ L_ S^ K< M_ K< S^ L_ K<", Plain = 1.0f, Pits = 1.2f },
            new Squad { Name = "狼群",   Line = "B< A< B^ K^ V< B< K< A< B^", Plain = 1.4f, Pits = 0.8f },
            new Squad { Name = "炮阵",   Line = "T+ M_ K^ S^ M_ K< L_ K< T_", Plain = 1.0f, Pits = 1.0f },
            new Squad { Name = "祭坛",   Line = "O+ S^ C_ K^ K< S^ B^ K< C_", Plain = 1.0f, Pits = 0.7f },
            new Squad { Name = "自爆队", Line = "V^ P^ V< L_ V< K^ V^ K< P^", Plain = 1.0f, Pits = 1.0f },
            new Squad { Name = "母巢",   Line = "P^ C_ K< P^ V< K^ C_ B^ K<", Plain = 0.9f, Pits = 0.8f, From = 1 },
            new Squad { Name = "戏法班", Line = "R< W+ K^ A< K_ R< V< W_ K^", Plain = 1.0f, Pits = 0.8f, From = 2 },
            new Squad { Name = "埋伏",   Line = "Q+ A< K^ Q+ L_ B< K< V< A<", Plain = 0.7f, Pits = 0.5f, From = 1 },
            new Squad { Name = "隔岸",   Line = "L_ K_ M_ B^ K_ L_ S^ K< T_", Plain = 0.4f, Pits = 1.8f },
            new Squad { Name = "拽人",   Line = "G+ B^ V^ K_ M_ B< K^ V< K_", Plain = 0.5f, Pits = 1.8f, From = 4 },

            // 每层一套专属的，和这一层的机关配着来
            new Squad { Name = "风箱队", Line = "B< V^ S^ B^ V< K_ B< V^ K<", Plain = 6.2f, Pits = 6.2f, Home = 1 }, // 往蒸汽阀上赶人
            new Squad { Name = "顺流", Line = "V^ L_ V^ B< M_ V< L_ B< V^", Plain = 6.2f, Pits = 6.2f, Home = 2 }, // 炸弹跟着水流漂过来
            new Squad { Name = "抄经班", Line = "M_ L_ A< K^ M_ A< S^ L_ K<", Plain = 6.2f, Pits = 6.2f, Home = 3 }, // 专等人陷进墨潭
            new Squad { Name = "守陵人", Line = "W+ S^ S^ C_ W_ K^ S^ C_ K<", Plain = 6.2f, Pits = 6.2f, Home = 4 }, // 弹幕很密，留着石碑来解
            new Squad { Name = "合奏", Line = "W+ W_ K^ L_ A< K_ W_ L_ K<", Plain = 6.2f, Pits = 6.2f, Home = 5 }, // 等钟响再穿过去
            new Squad { Name = "鼠群", Line = "B< P^ B< K^ P^ B^ V< K< B<", Plain = 6.2f, Pits = 6.2f, Home = 6 }, // 多得数不清，上转盘绕着打
            new Squad { Name = "孢群", Line = "P^ M_ P< V^ C_ P^ V< K_ B<", Plain = 6.2f, Pits = 6.2f, Home = 7 }, // 挤在一起，正好引爆孢子
            new Squad { Name = "对极", Line = "G+ D^ G_ L_ D^ K< G_ L_ B<", Plain = 6.2f, Pits = 6.2f, Home = 8 }, // 牵引和磁柱一起扯
            new Squad { Name = "裂隙客", Line = "A< R< L_ A< W+ R_ L_ A< K^", Plain = 6.2f, Pits = 6.2f, Home = 9 }, // 神出鬼没，隔着裂隙也能打
            new Squad { Name = "近卫", Line = "D^ D^ W+ L_ R< G_ B< C_ K^", Plain = 6.2f, Pits = 6.2f, Home = 10 }, // 母炉最后的一班守卫
        };

        private const string Letters = "KBTLCSPAMQOVWDGR"; // 顺序和 MonsterArchetype 一致
        private static string _last;

        /// <summary>上一波用的是哪一套，测试时看。</summary>
        public static string Last => _last;

        /// <summary>测试用：指定打法。</summary>
        public static string Force;

        public static List<(MonsterDefinition def, Spot at)> Pick(ChamberId chamber, int count, bool pits)
        {
            Squad squad = Choose((int)chamber, pits);
            _last = squad.Name;
            List<MonsterDefinition> pool = MonsterAndBossCatalog.GetMonstersForChamber(chamber);
            string[] line = squad.Line.Split(' ');
            var wave = new List<(MonsterDefinition, Spot)>(count);
            for (int i = 0; i < count; i++)
            {
                string s = line[i % line.Length];
                Spot at = s[1] == '^' ? Spot.Front : s[1] == '_' ? Spot.Back : s[1] == '<' ? Spot.Flank : Spot.Middle;
                wave.Add((Find(pool, (MonsterArchetype)Letters.IndexOf(s[0])), at));
            }
            return wave;
        }

        private static Squad Choose(int depth, bool pits)
        {
            float sum = 0f;
            foreach (Squad s in All)
            {
                if (s.Name == Force) return s;
                sum += Weight(s, depth, pits);
            }
            float roll = Random.value * sum;
            foreach (Squad s in All)
            {
                roll -= Weight(s, depth, pits);
                if (roll <= 0f && Weight(s, depth, pits) > 0f) return s;
            }
            return All[0];
        }

        // 同一套不连着来两次
        private static float Weight(Squad s, int depth, bool pits) => depth < s.From || (s.Home != 0 && s.Home != depth + 1) || s.Name == _last ? 0f : (pits ? s.Pits : s.Plain);

        /// <summary>这一层没有这种怪，就找打法最像的顶上。</summary>
        private static MonsterDefinition Find(List<MonsterDefinition> pool, MonsterArchetype want)
        {
            MonsterDefinition hit = One(pool, want);
            if (hit != null) return hit;
            MonsterArchetype near = want switch
            {
                MonsterArchetype.TurretSpinner => MonsterArchetype.SpiralMage,
                MonsterArchetype.SpiralMage => MonsterArchetype.TurretSpinner,
                MonsterArchetype.ShieldPhalanx => MonsterArchetype.OrbitGuardian,
                MonsterArchetype.OrbitGuardian => MonsterArchetype.ShieldPhalanx,
                MonsterArchetype.BlinkAssassin => MonsterArchetype.MirrorTrickster,
                MonsterArchetype.MirrorTrickster => MonsterArchetype.BlinkAssassin,
                MonsterArchetype.GravityWeaver => MonsterArchetype.MortarLobber,
                MonsterArchetype.MortarLobber => MonsterArchetype.GravityWeaver,
                _ => MonsterArchetype.Skirmisher
            };
            return One(pool, near) ?? One(pool, MonsterArchetype.Skirmisher) ?? pool[Random.Range(0, pool.Count)];
        }

        private static MonsterDefinition One(List<MonsterDefinition> pool, MonsterArchetype kind)
        {
            MonsterDefinition hit = null;
            int seen = 0;
            foreach (MonsterDefinition m in pool)
                if (m.Archetype == kind && Random.Range(0, ++seen) == 0) hit = m;
            return hit;
        }
    }
}
