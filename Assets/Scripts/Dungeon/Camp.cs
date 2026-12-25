using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 营地：路上会碰到别的主角在生火歇脚。没有怪，坐着的人帮你一次，帮什么看他是谁。
    /// 一趟里先把没见过的人见完，再见第二次；到了最后一层，说的话不一样。
    /// </summary>
    public class Camp : MonoBehaviour
    {
        private class Lines
        {
            public Dictionary<int, string> Hi;   // 见到不同主角
            public string[] Give, Bye;           // 帮忙时，帮完以后
            public string Last;                  // 最后一层
            public string Gift, Icons;           // 帮什么：一句话，一排图标
        }

        private static readonly Dictionary<int, Lines> Book = new Dictionary<int, Lines>
        {
            [0] = new Lines
            {
                Gift = "请他校一校手里的枪", Icons = "key_e arrow gun+25%",
                Hi = new Dictionary<int, string>
                {
                    [1] = "璇玑？你走路都不看脚下。来，烤烤火。", [2] = "你那顶帽子，隔三间屋我就看见了。坐。",
                    [4] = "白芷，先说好，这条胳膊不用包，它是铜的。", [5] = "零号！膝盖又响了吧？过来，我带了油。"
                },
                Give = new[] { "枪给我。……好了，准星正了，劲儿也足了。", "簧片换了根新的。别谢，回头请我喝茶。" },
                Bye = new[] { "前面几间有动静，个头不小。当心点。", "走吧，火我看着。" },
                Last = "前头就是司炉长。他要是问起我这条胳膊，你就说，好使得很。"
            },
            [1] = new Lines
            {
                Gift = "请她照一份本层的星图", Icons = "key_e arrow map",
                Hi = new Dictionary<int, string>
                {
                    [0] = "你比我算的迟了四步。汤还热着。", [2] = "你的脚步是三拍子。我数着数着，你就到了。",
                    [4] = "药箱先放下。今晚的星位说，没有人会受伤。", [5] = "你肩上那朵花朝着北边开。路也在北边。"
                },
                Give = new[] { "这层有几间屋子，星图上都有。照一份给你。", "没亮灯的房间，我也替你数过一遍了。" },
                Bye = new[] { "往最暗的那间走，首领都在那儿。", "再坐一会儿也行。星星不急。" },
                Last = "他头顶没有星星，一颗都没有。去吧，我在这儿替你数。"
            },
            [2] = new Lines
            {
                Gift = "请他把弹链排好", Icons = "key_e arrow ammo",
                Hi = new Dictionary<int, string>
                {
                    [0] = "听这脚步，咣当咣当的，准是你。", [1] = "嘘，别数了。歇一拍，后面才好听。",
                    [4] = "大夫，我嗓子好着呢。就是想喝口热的。", [5] = "你走路的拍子，是我听过最准的。"
                },
                Give = new[] { "弹链按拍子排好了。一格不多，一格不少。", "给你满上了。省着点打，别把曲子弹断了。" },
                Bye = new[] { "去吧，别抢拍。", "要是听见有人弹琴，那是我在给你壮胆。" },
                Last = "听见没有？门里有人在哼我那支曲子。就差你了。"
            },
            [4] = new Lines
            {
                Gift = "请他看看伤", Icons = "key_e arrow heart_full+1",
                Hi = new Dictionary<int, string>
                {
                    [0] = "左手伸出来。右手不用，我知道它没有脉。", [1] = "眼睛都熬红了。先喝药，再看星星。",
                    [2] = "弦割的口子？坐下，先别说俏皮话。", [5] = "你的花缺水了。你也缺。"
                },
                Give = new[] { "别动，有点凉。……好，血止住了。", "这瓶现在喝。那瓶别闻。" },
                Bye = new[] { "慢一点走，没人催你。", "下次见面，希望你一处伤也没有。" },
                Last = "他也是病人。可是这一个，我不治了。"
            },
            [5] = new Lines
            {
                Gift = "收下本机的两块装甲", Icons = "key_e arrow armor+2",
                Hi = new Dictionary<int, string>
                {
                    [0] = "检测到同伴。右臂型号：自制。评分：优秀。", [1] = "前方天花板没有星星。本机已替你确认。",
                    [2] = "请勿演奏催眠曲。本机会关机。", [4] = "本机储存绷带十二卷。用途：给你。"
                },
                Give = new[] { "拆下本机装甲两块。本机还有很多块。", "防护已加装。请不要拿它挡门。" },
                Bye = new[] { "本机在此警戒。篝火状态：良好。", "祝你好运。好运已调到最大。" },
                Last = "前方：司炉长。当年的指令是他签的。请代本机转告：已拒绝。"
            }
        };

        private static readonly List<int> Met = new List<int>(); // 这一趟见过谁，按先后
        public static void Forget() => Met.Clear();
        public static int MetCount => Met.Count;
        public static List<int> Seen => new List<int>(Met);
        public static void Recall(List<int> met) { Met.Clear(); Met.AddRange(met); }

        /// <summary>这回轮到谁：不会是你自己；先挑见得最少的。</summary>
        private static int Who()
        {
            int me = PlayerController.Instance != null ? PlayerController.Instance.ClassDef.Id : 0;
            var bag = new List<int>();
            int low = 99;
            foreach (int id in Book.Keys)
            {
                if (id == me) continue;
                int n = Met.FindAll(m => m == id).Count;
                if (n < low) { low = n; bag.Clear(); }
                if (n == low) bag.Add(id);
            }
            int who = bag[Random.Range(0, bag.Count)];
            Met.Add(who);
            return who;
        }

        /// <summary>搭营地：中间一堆火，左后方一顶帐篷，右边坐着人。</summary>
        public static InteractableProp Build(RoomController room)
        {
            Vector3 mid = room.WorldCenter;
            SpriteLoop.Put(room.transform, "campfire", mid, SortingOrders.Prop, 9f);
            AtmosphereController.AddFire(room.transform, mid + Vector3.up * 0.4f, new Color(1f, 0.62f, 0.28f), 7.2f, 1.25f);
            Still(room, "camptent", mid + new Vector3(-4.1f, 1.9f, 0f), 2.4f, 0.95f);
            Still(room, "camppack", mid + new Vector3(-2.35f, 1.25f, 0f), 0.9f, 0.36f);
            Still(room, "camplog", mid + new Vector3(-2.1f, -0.75f, 0f), 1.6f, 0.26f);
            Still(room, "camplog", mid + new Vector3(2.55f, -0.38f, 0f), 1.6f, 0.26f);
            room.Block(mid + new Vector3(0f, -0.2f, 0f));
            for (int i = 0; i < 2; i++) room.Block(mid + new Vector3(-4.6f + i, 1.4f, 0f));
            int who = Who();
            InteractableProp p = InteractableProp.CreateCamper(room, mid + new Vector3(2.5f, 0f, 0f), who, Book[who].Gift);
            Camp c = p.gameObject.AddComponent<Camp>();
            c._who = who;
            c._again = Met.FindAll(m => m == who).Count > 1;
            c._last = room.Chamber == ChamberId.MyriadCrucibleCore;
            c._room = room;
            c.Sit(p);
            return p;
        }

        private static void Still(RoomController room, string key, Vector3 at, float shade, float foot)
        {
            var go = new GameObject(key);
            go.transform.SetParent(room.transform, false);
            go.transform.position = at;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ShotArt.Get(key)[0];
            sr.sortingOrder = SortingOrders.Prop;
            RoomDecor.Shadow(room.transform, (Vector2)at + new Vector2(0f, -foot), shade);
        }

        public static string IconsOf(int who) => Book.TryGetValue(who, out Lines l) ? l.Icons : "key_e";

        // ---------------------------------------------------------------- 坐着的人
        private int _who;
        private bool _again, _last, _greeted, _given, _warm;
        private float _wait, _sit;
        private RoomController _room;
        private ActorRig _rig;
        private SpeechBubble _bubble;
        private SpriteRenderer _mark;

        private void Sit(InteractableProp p)
        {
            _rig = ActorRig.Create(transform, "hero_" + _who, SortingOrders.ActorBase);
            if (_rig == null) return;
            _rig.FaceInstant(-1);
            _bubble = SpeechBubble.Create(transform, _rig.Top - 0.5f + 0.06f);
            _mark = new GameObject("Mark").AddComponent<SpriteRenderer>();
            _mark.transform.SetParent(transform, false);
            _mark.transform.localPosition = new Vector3(0f, _rig.Top - 0.16f, 0f);
            _mark.sprite = ShotArt.Get("mark1")[0];
            _mark.sortingOrder = SortingOrders.FloatingText - 4;
        }

        private void Update()
        {
            PlayerController p = PlayerController.Instance;
            if (p == null || _rig == null) return;
            Warm(p);
            _rig.LookTarget = p.transform;
            _rig.Talking = _bubble.Typing;
            _mark.enabled = !_given && !_bubble.Showing;
            _mark.transform.localPosition = new Vector3(0f, _rig.Top - 0.16f + Mathf.Sin(Time.time * 3f) * 0.04f, 0f);
            if (_greeted || (_wait += Time.deltaTime) < 0.35f || Vector2.Distance(p.transform.position, transform.position) > 5.5f) return;
            _greeted = true;
            _rig.Hop(2.2f);
            _bubble.Say(Hello(p.ClassDef.Id), 0f, true);
        }

        /// <summary>伤着的人在火边坐一会儿，缓回一颗心。每堆火只管一回。</summary>
        private void Warm(PlayerController p)
        {
            if (_warm || p.CurrentHalfHearts >= p.MaxHalfHearts || p.CurrentHalfHearts <= 0) { _sit = 0f; return; }
            Vector2 fire = _room.WorldCenter, at = p.transform.position;
            if ((at - fire).sqrMagnitude > 2.5f * 2.5f) { _sit = 0f; return; }
            float was = _sit;
            _sit += Time.deltaTime;
            if ((int)(was * 9f) != (int)(_sit * 9f)) ParticleField.Sparks(Vector2.Lerp(fire, at, Mathf.Clamp01(_sit / 1.3f)), at - fire, 2, 40f, 1.6f, new Color(1f, 0.72f, 0.36f), 0.06f, 0.4f);
            if (_sit < 1.3f) return;
            _warm = true;
            p.HealHalfHearts(2);
            p.Rig?.White(0.08f);
            ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.7f, 0.8f);
            ParticleField.Sparks(at, Vector2.up, 16, 90f, 4f, new Color(1f, 0.52f, 0.44f), 0.07f, 0.6f);
            AtmosphereController.Flash(at, new Color(1f, 0.62f, 0.34f), 3f, 0.9f, 0.4f);
        }

        private string Hello(int hero)
        {
            Lines l = Book[_who];
            if (_last) return l.Last;
            if (_again) return "又碰上了。火还没灭，坐。";
            return l.Hi.TryGetValue(hero, out string s) ? s : l.Bye[1];
        }

        /// <summary>按 E：没帮过就帮一次，帮过了就再聊一句。用不上（满血、弹药满）时先留着。</summary>
        public void Help(PlayerController p)
        {
            Lines l = Book[_who];
            _greeted = true;
            if (_given) { _bubble.Say(l.Bye[Random.Range(0, l.Bye.Length)], 0f, true); return; }
            if (_who == 4 && p.CurrentHalfHearts >= p.MaxHalfHearts) { _bubble.Say("气色不错，暂时用不着我。疼了再来。", 0f, true); return; }
            if (_who == 2 && !p.WantsAmmo) { _bubble.Say("弹链还满着呢。打空了再来找我。", 0f, true); return; }
            _given = true;
            Color c = new Color(1f, 0.80f, 0.42f);
            switch (_who)
            {
                case 0: p.UpgradeCurrentWeaponAtAnvil(); break;
                case 1:
                    foreach (RoomController r in DungeonGenerator.Instance.Rooms.Values) if (r.Type != RoomType.SecretRoom) r.Charted = true;
                    GameHUD.Instance.WideMap = true;
                    c = new Color(0.60f, 0.86f, 1f);
                    break;
                case 2: p.RefillAllWeaponsAmmo(); VfxManager.Instance?.SpawnFloatingText(p.transform.position, "全部弹药补满", Color.green, 1f, icon: "ammo"); c = new Color(0.55f, 1f, 0.62f); break;
                case 4: p.HealHalfHearts(2); c = new Color(1f, 0.46f, 0.54f); break;
                default: p.AddArmor(2); c = new Color(0.45f, 0.88f, 1f); break;
            }
            _bubble.Say(l.Give[_again ? 1 : 0], 0f, true);
            _rig.Hop(2.6f);
            p.Rig?.White(0.10f);
            ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.8f);
            VfxManager.Instance?.SpawnShockwave(p.transform.position, 0.2f, 2.2f, c, 0.34f, 0.10f);
            ParticleField.Sparks(p.transform.position, Vector2.up, 18, 80f, 6f, c, 0.07f, 0.5f);
            AtmosphereController.Flash(p.transform.position, c, 3.6f, 1.1f, 0.35f);
        }

        public bool Given => _given;
        public int Hero => _who;
    }
}
