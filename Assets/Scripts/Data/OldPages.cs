namespace CrucibleOfEchoes
{
    /// <summary>残页：炉里的人留下的纸条，每层两张；最后两层是司炉长自己的手记。按楼层排，第 n 层是第 2n 和 2n+1 张。</summary>
    public static class OldPages
    {
        public class Page
        {
            public string Title, Text, Sign;
            public Page(string title, string text, string sign) { Title = title; Text = text; Sign = sign; }
        }

        private const string Inside = "炉里的人";
        private const string Chief = "司炉长手记";

        public static readonly Page[] All =
        {
            // 灰烬锻坊
            new Page("三轻一重", "炉壁我天天敲，三下轻的，一下重的。\n要是徒弟还在外头，他听得懂。\n他那条胳膊，是我没拉住。不怪他松手。", "一个打铁的"),
            new Page("锅和盖子", "今天轮到老周讲笑话，讲的是一口锅和它的盖子。\n大家笑得很小声，怕吵醒刚睡着的孩子。\n笑完了，老周说，明天该谁了？", Inside),
            // 沉渣暗渠
            new Page("一人一碗", "水从脚底下渗上来，是温的，能喝。\n每人一碗，先给走不动的。\n今天没有人走不动，所以大家让了很久。", Inside),
            new Page("输了的讲天", "有人在渣子里捡到一枚铸币。没处花，拿它当棋子。\n输的人，要讲外面的天是什么颜色。\n赢的人都想输。", Inside),
            // 墨染书阁
            new Page("墙上的名字", "我本来是抄书的。没有纸，就把名字抄在墙上。\n抄到三千六百一十二，墙刚好用完。\n我把自己的写在最小的那个角上。", "一个抄书的"),
            new Page("反着看", "外头有位先生，写了四个字：炉中有灾。\n从里面看，字是反的，成了“灾有中炉”。\n不通。他要是绕到这边来看看，也会说不通。", Inside),
            // 禁断碑林
            new Page("门缝里的暖", "妹妹说，姐姐每晚都来添灯。\n我们看不见灯。可每到那个时候，门缝就暖一点。\n大家轮流去靠一会儿。", Inside),
            new Page("叫错的名字", "立碑的人，把我们的名字刻错了三个。\n改不了，我们就互相叫那个错的。\n叫惯了，倒也亲热。", Inside),
            // 共鸣钟楼
            new Page("打拍子", "我扫了一辈子地，只会打拍子。\n外头那支曲子停了以后，我就自己接着打。\n有人夸我打得准。其实是他弹得准。", "一个扫地的"),
            new Page("轮流当钟", "钟响一次，就算过了一天。\n后来钟坏了，我们就轮流当钟。\n今天轮到我。——当。", Inside),
            // 发条鼠王窟
            new Page("三千张包袱皮", "收到干粮三千份，包得很齐整。\n包袱皮都洗干净，叠好了。\n等哪天门开了，要还给人家的。", Inside),
            new Page("一颗螺丝一粒米", "有只小铁老鼠钻得进来。\n每回叼走一颗螺丝，留下一粒米。\n我们都觉得，这买卖很公道。", Inside),
            // 霜菌温室
            new Page("糖", "三号床今天说，不疼了。\n我们都知道这是什么意思，又都装作不知道。\n她给每个人分了一颗糖。", Inside),
            new Page("桂花", "大夫配的药有股桂花味。\n没人告诉她，桂花是我们闹着玩，塞进药柜里的。\n她一直没有把它拿走。", Inside),
            // 磁暴星台
            new Page("没有数错", "我从前在星台看门。\n有个七岁的小姑娘，数星星从没数错过。\n主簿说她错了。我听见了，没有替她说话。", "一个看门的"),
            new Page("提灯的人", "从炉底往上看，有一个亮点。\n有人说是星星，有人说是谁提着灯，站在门口。\n大家投了票。提灯的赢了。", Inside),
            // 虚空星砧
            new Page("第一年", "算过了。点着它，上面的人能过一百个冬天。\n要用的数目，也算出来了。\n那张纸，我折好，放进左边的口袋。", Chief),
            new Page("第三十一年", "听见敲门声。\n我同守门的机兵说：是故障。\n它信了。我也很想信。", Chief),
            // 万象母炉核
            new Page("第七十年", "炉火弱了。他们不肯烧，他们在里头唱歌。\n我把右手放了进去。\n火又旺了一阵。", Chief),
            new Page("第一百零七年", "能放的，都放进去了。如今炉子就是我，我就是炉子。\n谁要开这扇门，先从我身上过去。\n别怪我。……不，还是怪我吧。", Chief)
        };

        /// <summary>这一层先给没读过的那张；两张都读过就随便给一张。</summary>
        public static int Pick(ChamberId c)
        {
            int a = (int)c * 2, b = a + 1;
            bool la = Codex.Lit(Shelf.Page, a), lb = Codex.Lit(Shelf.Page, b);
            if (la != lb) return la ? b : a;
            return la ? (UnityEngine.Random.value < 0.5f ? a : b) : a;
        }
    }
}
