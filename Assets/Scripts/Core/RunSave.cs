using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 走到一半的远征。每下一层存一次，存的是刚踏进这一层时的样子，读回来就从这一层的入口接着打。
    /// 地图的种子也在里面，所以退出再进来还是同一张图。倒下、凯旋、放弃之后，这份档就没有了。
    /// </summary>
    [Serializable]
    public class RunSave
    {
        private const string Key = "CrucibleOfEchoes_Run_v1";
        private const int Version = 1;

        public int V, Hero, Chamber, Seed;
        public int Coins, Keys, Curse, Kills, Cinders, DryRooms;
        public float Seconds;
        public List<int> Route = new List<int>(), BossStops = new List<int>(), BossIds = new List<int>(), BossesMet = new List<int>();
        public List<int> Vows = new List<int>(), Marks = new List<int>(), Camps = new List<int>();
        public PlayerController.Pack Body = new PlayerController.Pack();

        private static RunSave _now;
        private static bool _read;
        private static int _seed;
        private static List<int> _camps = new List<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _now = null; _read = false; }

        /// <summary>没打完的那一趟；没有就是 null。</summary>
        public static RunSave Now
        {
            get
            {
                if (_read) return _now;
                _read = true;
                _now = Parse(PlayerPrefs.GetString(Key, ""));
                return _now;
            }
        }

        /// <summary>坏掉的、旧格式的都当作没有，不能让一份坏档挡住开新的一趟。</summary>
        private static RunSave Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                RunSave s = JsonUtility.FromJson<RunSave>(json);
                return s != null && s.V == Version && s.Sound() ? s : null;
            }
            catch (Exception) { return null; }
        }

        private bool Sound()
        {
            if (Hero < 0 || Hero >= LoreAndClassesDatabase.Classes.Count || !Enum.IsDefined(typeof(ChamberId), Chamber)) return false;
            if (Route.Count == 0 || Route[Route.Count - 1] != Chamber || BossStops.Count != BossIds.Count) return false;
            return Body != null && Body.Sound();
        }

        /// <summary>生成一层之前叫一次：定下这一层的种子，记住进门前见过谁。</summary>
        public static void BeforeFloor()
        {
            _seed = UnityEngine.Random.Range(1, int.MaxValue);
            _camps = Camp.Seen;
            UnityEngine.Random.InitState(_seed);
        }

        /// <summary>人已经站在这一层的入口：存下来。写进硬盘由调用的人负责，和总进度一起落盘。</summary>
        public static void Keep(GameManager gm)
        {
            if (gm.TestRun || PlayerController.Instance == null) return;
            var s = new RunSave
            {
                V = Version, Hero = gm.SelectedClassIndex, Chamber = (int)gm.CurrentChamber, Seed = _seed,
                Coins = gm.CrucibleShards, Keys = gm.AstralKeys, Curse = gm.EntropyCurse, Kills = gm.RunKills, Cinders = gm.RunCinders,
                DryRooms = RoomController.DryRooms, Seconds = gm.RunElapsedSeconds,
                Camps = _camps, Body = PlayerController.Instance.PackUp()
            };
            foreach (ChamberId c in gm.RunRoute) s.Route.Add((int)c);
            foreach (var b in gm.RunBosses) { s.BossStops.Add(b.Stop); s.BossIds.Add(b.Id); }
            s.BossesMet.AddRange(gm.BossesMet);
            foreach (Vows.Def d in CrucibleOfEchoes.Vows.Carried) s.Vows.Add((int)d.Id);
            foreach (MarkDefinition m in CrucibleOfEchoes.Marks.Owned) s.Marks.Add((int)m.Id);
            _now = s;
            _read = true;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(s));
        }

        /// <summary>把这一趟的账和主角身上的东西都放回去，再把随机数拨到生成这一层之前。</summary>
        public void Restore(GameManager gm)
        {
            gm.CrucibleShards = Coins;
            gm.AstralKeys = Keys;
            gm.EntropyCurse = Curse;
            gm.RunKills = Kills;
            gm.RunCinders = Cinders;
            gm.RunElapsedSeconds = Seconds;
            gm.RunRoute.Clear();
            foreach (int c in Route) gm.RunRoute.Add((ChamberId)c);
            for (int i = 0; i < BossIds.Count; i++) gm.RunBosses.Add((BossStops[i], BossIds[i]));
            foreach (int b in BossesMet) gm.BossesMet.Add(b);
            RoomController.DryRooms = DryRooms;
            CrucibleOfEchoes.Vows.Carry(Vows);
            CrucibleOfEchoes.Marks.Recall(Marks);
            Camp.Recall(Camps);
            PlayerController.Instance.Unpack(Body);
            UnityEngine.Random.InitState(Seed);
        }

        /// <summary>这一趟结束了，档也就没有了。</summary>
        public static void Clear()
        {
            _now = null;
            _read = true;
            PlayerPrefs.DeleteKey(Key);
        }
    }
}
