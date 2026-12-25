using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>上一趟的结局，存进档里。圣所里的人和首领都记得它。</summary>
    [Serializable]
    public class RunRecord
    {
        public int Run;                 // 第几趟；0 表示还没有
        public bool Won;
        public int Stop;                // 走到第几站（从 0 数）
        public int Chamber;
        public string Killer = "";
        public int KillerBoss = -1, KillerMob = -1;
        public int Coins, Vows;
        public int Ending;              // 凯旋时选了哪条路：1 重燃，2 开门
        public string Pair = "";
        public List<string> Heard = new List<string>(); // 已经跟你说过的人
    }

    /// <summary>
    /// 记住是谁把主角打倒的，并据此给出台词：圣所里每个人对上一趟说一句，首领也认得赢过或输过的你。
    /// </summary>
    public static class RunMemory
    {
        // ------------------------------------------------------------ 谁干的
        public static string FromName = "";
        public static int FromBoss = -1, FromMob = -1;
        public static string HurtName { get; private set; } = "";
        public static int HurtBoss { get; private set; } = -1;
        public static int HurtMob { get; private set; } = -1;

        /// <summary>轮到这只怪行动；它这一帧打出的子弹都记在它名下。</summary>
        public static void Acting(EnemyController e) { FromName = e.Definition.NameCn; FromMob = e.Definition.Id; FromBoss = -1; }
        public static void Acting(BossController b) { FromName = b.Definition.NameCn; FromBoss = b.Definition.Id; FromMob = -1; }
        public static void Hurt(string name, int boss, int mob) { HurtName = name; HurtBoss = boss; HurtMob = mob; }
        public static void Hurt() => Hurt(FromName, FromBoss, FromMob);
        /// <summary>这一趟凯旋解锁的墨色，收场时亮出来。</summary>
        public static List<int> NewInks = new List<int>();

        public static void Clear() { FromName = HurtName = ""; FromBoss = FromMob = HurtBoss = HurtMob = -1; }

        public static void Keep(GameManager gm, bool won)
        {
            if (gm.TestRun) return;
            GunPairs.Pair pair = null;
            if (PlayerController.Instance != null)
                foreach (WeaponRuntimeInstance a in PlayerController.Instance.Arsenal)
                    foreach (WeaponRuntimeInstance b in PlayerController.Instance.Arsenal)
                        if (GunPairs.Mate(a.Def.Id) == b.Def.Id) pair = GunPairs.Of(a.Def.Id);
            gm.SaveData.Last = new RunRecord
            {
                Run = gm.SaveData.TotalRuns, Won = won, Stop = Mathf.Max(0, gm.RunRoute.Count - 1), Chamber = (int)gm.CurrentChamber,
                Killer = won || (HurtBoss < 0 && HurtMob < 0) ? "" : HurtName, // 踩火、烫伤不算谁的手笔，圣所里的人就换一句话说
                KillerBoss = won ? -1 : HurtBoss, KillerMob = won ? -1 : HurtMob,
                Coins = gm.CrucibleShards, Vows = Vows.Degree, Ending = won ? (int)CrucibleOfEchoes.Ending.Picked : 0, Pair = pair != null ? pair.NameCn : ""
            };
        }

        // ------------------------------------------------------------ 圣所里的人怎么说
        private class Talk { public string[] Win, Boss, Mob, Early, Deep, Pair, Coins, Lose, Vows, Fire, Door; }

        private static readonly Dictionary<string, Talk> Lines = new Dictionary<string, Talk>
        {
            ["npc_blacksmith"] = new Talk
            {
                Win = new[] { "走到底又走回来。这才叫活儿干完了。来，枪给我，擦亮了再还你。" },
                Fire = new[] { "火是旺了。……那十二把锁，也是我打的。今晚的活儿，婆婆不想干了。", "灯都亮着，你倒低着头。坐，茶是热的。" },
                Door = new[] { "炉门开了？……婆婆眼睛进灰了。我打的那把钥匙，到底用上了。", "徒弟瘦了。骂他两句，他还笑。……谢谢你。" },
                Boss = new[] { "栽在{k}手里？它左边有条缝，当年我没焊严。往那儿打。", "{k}脾气硬，得熬着打。你一急，它就赢了。" },
                Mob = new[] { "让{k}给放倒了？别跟外人说枪是我打的。", "{k}啊。铁会累，人也会。先坐下。" },
                Early = new[] { "这么快就回来了？茶还是烫的。" },
                Deep = new[] { "枪管都打蓝了，走得够远。坐，歇口气。" },
                Pair = new[] { "你背回来那两把是一炉出来的，叫“{p}”。把它们分开卖的人，良心让狗吃了。" }
            },
            ["npc_chronicler"] = new Talk
            {
                Win = new[] { "这一页我来回摸了三遍。上面写着：回来了。", "名册上划掉的名字，今晚少了一个。" },
                Fire = new[] { "三千六百一十二个名字，我又抄了一遍。抄一遍，他们就多睡一晚。", "史官只记事，不评对错。……今天这一页，我空着。" },
                Door = new[] { "名册轻了。名字自己走了出去，我一个都没拦。", "名册后头又多出一页，墨还没干。底下，还有人在等。" },
                Boss = new[] { "今日记：止于{f}，因{k}。字我刻得浅，你还能改。" },
                Mob = new[] { "“为{k}所伤。”……要不要我写成“力战群敌”？" },
                Early = new[] { "刚提笔，你就写完了。" },
                Deep = new[] { "{f}。上一个走到那里的人，他的名字我念了二十年。" },
                Pair = new[] { "“{p}”……这名字上一次出现，是在封炉之前的卷子里。" }
            },
            ["npc_merchant"] = new Talk
            {
                Win = new[] { "客官活着回来了！那……押你回不来的那笔，我可亏大了。", "恭喜恭喜！凯旋酒一杯，记你账上。" },
                Fire = new[] { "灯油降价，大喜！……门里那份干粮，我照旧送。别问，亏本买卖。", "生意好得很。就是夜里，老觉得有人在门那头叠包袱皮。" },
                Door = new[] { "客官！一下来了三千多口人，干粮全卖光了！……不收钱。今天不收钱。", "他们把包袱皮都还我了。叠得整整齐齐，三千张。" },
                Boss = new[] { "听说{k}又赚了一条命。它怎么不上我这儿进货？" },
                Mob = new[] { "{k}？那玩意儿我论斤收的呀，客官。" },
                Early = new[] { "刚出门就回来，鞋底都没磨着，划算。" },
                Deep = new[] { "走到{f}还能回来，你这身行头得涨价。" },
                Coins = new[] { "揣着{c}枚铸币就倒下了？心疼。我说的是铸币。", "钱花在下面，才叫钱。留到最后的，都叫遗产。" },
                Pair = new[] { "“{p}”？早知道是一对，我当初就该一起卖，还能收两份钱。" }
            },
            ["npc_priestess"] = new Talk
            {
                Win = new[] { "路走通了。还想再深一点，就来盖一枚印，我替你看着。", "今晚，花和叶碰上了。只有一会儿。" },
                Fire = new[] { "火很暖。妹妹的心跳还在里面，一下，一下。她没有怪你。", "我又替她添了一夜的灯。你也睡吧。" },
                Door = new[] { "紫焰灭了。因为她就站在我身后。……花和叶，碰上了。", "妹妹问，是谁开的门。我说，是个走路很急的人。" },
                Boss = new[] { "{k}念了你的名字，念错了一个字。它还不认识你。" },
                Mob = new[] { "连{k}都碰了你。夜里我给你留一盏灯。" },
                Early = new[] { "酒还没倒满。不急，再来。" },
                Deep = new[] { "你身上有{f}的味道。别急着洗，让它记得你。" },
                Vows = new[] { "你背着{v}度的誓下去的。疼的时候，它们替你数着。", "{v}度。花知道，叶子也知道。" }
            },
            ["npc_veteran"] = new Talk
            {
                Win = new[] { "我守了这么多年的门，头一回看见有人走到底又走回来。" },
                Fire = new[] { "门又关上了。那十一个人，还在里头应门。我接着守。", "火暖和。……可站岗的人，不该觉得暖和。" },
                Door = new[] { "点名！……十一个，到了十一个。好样的。都是好样的。", "守了这么多年的门，头一回看见有人从里面走出来。" },
                Boss = new[] { "{k}那一招我也挨过。看它抬手，就往它怀里滚，别往外跑。", "输给{k}，不丢人。我那队人，一个照面都没撑过去。" },
                Mob = new[] { "让{k}摸到身后了吧？队里教的头一条：别背对着门。" },
                Early = new[] { "第一层就躺下，不丢人。我当年是在门口摔的。" },
                Deep = new[] { "{f}……我的队伍就停在那儿。你比我们走得远。" }
            },
            ["npc_tinker"] = new Talk
            {
                Win = new[] { "叮！到站！……哎呀，头一回有人坐回程！", "俺就说这梯子稳吧！上来下去都稳！" },
                Fire = new[] { "俺梯子又空着上来了，还是多一个人的分量。你说……是谁在坐？", "灯亮堂了，俺修梯子不用举火把了。……可俺还是想举着。" },
                Door = new[] { "满员！俺这梯子头一回满员！一趟一趟拉，拉到天亮！", "三千多人坐俺的梯子，没一个嫌它响！" },
                Boss = new[] { "{k}是吧？俺把梯子调快点，下回你早点去找它算账。" },
                Mob = new[] { "{k}干的？俺拿油枪滋它！" },
                Early = new[] { "俺梯子还没停稳呢，你就上来了。" },
                Deep = new[] { "{f}？那截钢缆，俺都没敢去看过！" }
            },
            ["hero_0"] = new Talk { Win = new[] { "炉子那头……师父说什么没有？" }, Fire = new[] { "火接着烧，师父接着敲。……三轻一重，我听得见。" }, Door = new[] { "师父出来了。头一句话，是骂我锤子拿反了。" }, Lose = new[] { "{k}？下回我去，顺手拆了它。", "胳膊借你？算了，焊死了，拆不下来。" } },
            ["hero_1"] = new Talk { Win = new[] { "今晚多了一颗星。我数了两遍。" }, Fire = new[] { "星图上那个数字没变。还是：全部。" }, Door = new[] { "天上多了三千六百一十二盏灯。我数了两遍。" }, Lose = new[] { "我算到你会碰上{k}。没算到你不躲。" } },
            ["hero_2"] = new Talk { Win = new[] { "这一曲，收得漂亮。" }, Fire = new[] { "这一曲收得漂亮。漂亮得我有点睡不着。" }, Door = new[] { "听见没有？这回没人喊疼。是在唱歌。" }, Lose = new[] { "你倒下那一拍，正好踩在{k}的鼓点上。先练耳朵吧。" } },
            ["hero_4"] = new Talk { Win = new[] { "把手给我。……脉是稳的。真好。" }, Fire = new[] { "他们还在睡。我每天去门口，把一次脉。" }, Door = new[] { "病人全醒了。药不够，手也不够。……真好。" }, Lose = new[] { "{k}留的伤，得用冷的敷。坐下。" } },
            ["hero_5"] = new Talk { Win = new[] { "记录：你回来了。花状态：开了一朵。" }, Fire = new[] { "指令未更改。本机在门口加放了一盆花。" }, Door = new[] { "记录：访客三千六百一十二名。花不够分。正在种。" }, Lose = new[] { "分析对象：{k}。建议：不要站在它前面。" } }
        };

        /// <summary>这个人对上一趟还没说过的那句话；说过了或没什么可说就返回 null。</summary>
        public static string Remark(string key, bool take)
        {
            RunRecord r = GameManager.Instance != null ? GameManager.Instance.SaveData.Last : null;
            if (r == null || r.Run <= 0 || key == null || r.Heard.Contains(key) || !Lines.TryGetValue(key, out Talk t)) return null;
            string[] pick = null;
            bool named = !string.IsNullOrEmpty(r.Killer);
            if (r.Won && r.Ending == 2 && t.Door != null) pick = t.Door; // 选了哪条路，比什么都要紧
            else if (r.Won && r.Ending == 1 && t.Fire != null) pick = t.Fire;
            else if (t.Vows != null && r.Vows > 0) pick = t.Vows;
            else if (r.Won) pick = t.Pair != null && r.Pair != "" && r.Run % 2 == 0 ? t.Pair : t.Win;
            else if (t.Lose != null) pick = named ? t.Lose : null;
            else if (t.Coins != null && r.Coins >= 150) pick = t.Coins;
            else if (t.Pair != null && r.Pair != "") pick = t.Pair;
            else if (r.Stop == 0 && r.KillerBoss < 0) pick = t.Early;
            else if (r.Stop >= 4 && (r.Run + key.Length) % 2 == 0) pick = t.Deep;
            else if (named) pick = r.KillerBoss >= 0 ? t.Boss : t.Mob;
            else if (r.Stop >= 4) pick = t.Deep;
            if (pick == null) return null;
            if (take) { r.Heard.Add(key); GameManager.Instance.SaveProgress(); }
            string floor = LoreAndClassesDatabase.GetChamberNameCn((ChamberId)r.Chamber);
            int dot = floor.IndexOf('·');
            return pick[r.Run % pick.Length].Replace("{k}", r.Killer).Replace("{p}", r.Pair).Replace("{c}", r.Coins.ToString()).Replace("{v}", r.Vows.ToString()).Replace("{f}", dot >= 0 ? floor.Substring(dot + 1).Trim() : floor);
        }

        // ------------------------------------------------------------ 首领记得你
        private static readonly string[] Grudge =
        {
            "又来了？上回你的灰，还在我炉底没扫。", "上回你倒在第二段。这回，让我唱完。", "你的名字，老夫写过一遍了。笔画不多。", "又是那个抢拍的！上回第几拍倒的，自己记得吧？",
            "目标已存档。上次用时：很短。", "我说过，它很小，很暗。你怎么又亮了。", "你走以后，你的影子在我这儿发了芽。", "老客！上回你火候差点，这回多炖会儿！",
            "上回你掉的铸币，本大王一枚没花，全供着呢！", "旧案未销。上次判的是死，你怎么还敢到场。", "上一次，你倒在这个时刻。正好，又到了。", "又是你。名单上，我给你留了一行。"
        };
        private static readonly string[] Beaten =
        {
            "你拆过我一回。拼回来的时候，少了一颗钉。", "上次你打断了我的歌。没关系，我从头唱。", "上回让你涂了老夫的卷子。今日，重写！", "上次你赢在弱拍上。不算！重来！",
            "检索到败绩。已打补丁。", "我没看见那个结局。……你是怎么藏起来的？", "你把我踩碎了。碎了的，都长成了新的。", "上回掀我锅的就是你！今天拿你下锅！",
            "还钱！上回你抢走的，本大王有账！", "你推翻过一次判决。此案，重审。", "我把表拨回去了。你赢的那次，没有发生过。", "你开过一次门。门，自己又关上了。"
        };
        private static readonly Dictionary<int, (string Lost, string Won)> Again = new Dictionary<int, (string, string)>
        {
            [0] = ("上回欠的，连本带利。", "那就再拆一回。"), [1] = ("这次，我重新算过了。", "你的星位，还是没变。"), [2] = ("上一曲没弹完。接着来。", "那我就再弹一遍。"),
            [4] = ("放心，这回药带够了。", "你还疼吗？我看看。"), [5] = ("已学习。请再来一次。", "本机也打了补丁。")
        };

        /// <summary>首领上一趟杀过你，或者你以前赢过它：换一句认得你的话，主角也换一句回它。</summary>
        public static bool Greet(int boss, int hero, out string line, out string reply)
        {
            PersistentSaveData sd = GameManager.Instance.SaveData;
            line = reply = null;
            bool lost = sd.Last != null && sd.Last.Run > 0 && !sd.Last.Won && LastBoss.Root(sd.Last.KillerBoss) == boss, won = sd.BossesBeaten.Contains(boss);
            if (!lost && !(won && sd.TotalRuns % 2 == 0)) return false; // 赢过的，隔一趟提一次
            line = lost ? Grudge[boss] : Beaten[boss];
            if (Again.TryGetValue(hero, out var a)) reply = lost ? a.Lost : a.Won;
            return true;
        }
    }
}
