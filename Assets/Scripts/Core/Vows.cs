using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    public enum Vow { Wind, Crowd, Frail, Famine, Dear, Hollow, King, Heavy, Blind, Curse, Bounty, Slow }

    /// <summary>
    /// 誓约：在神官那里自己给自己加难。每一条有几度，度数越高带回的星烬越多；赢下来的最高度数按主角分别记着。
    /// 出发时定下来，这一趟里不能改。
    /// </summary>
    public static class Vows
    {
        public class Def { public Vow Id; public int Weight; public string NameCn, Text; }

        private static Def D(Vow v, int w, string name, string text) => new Def { Id = v, Weight = w, NameCn = name, Text = text };

        public static readonly Def[] All =
        {
            D(Vow.Wind, 2, "烈风", "敌人的子弹快两成"),
            D(Vow.Crowd, 2, "人海", "每一波多来两只"),
            D(Vow.Frail, 1, "薄命", "心的上限少一颗；零号改成少两片护甲"),
            D(Vow.Famine, 2, "断粮", "清完房间不再掉红心"),
            D(Vow.Dear, 1, "黑市", "货架上的东西贵一倍"),
            D(Vow.Hollow, 1, "空匣", "捡来的枪，备弹少一半"),
            D(Vow.King, 2, "王威", "首领的血厚三成五"),
            D(Vow.Heavy, 1, "沉足", "两次翻滚之间要多等四成"),
            D(Vow.Blind, 1, "蒙眼", "灵火只给两张炉印，也不能换"),
            D(Vow.Curse, 1, "熵潮", "一出发就背着三层熵咒"),
            D(Vow.Bounty, 2, "悬赏", "每一波里都有一只精英"),
            D(Vow.Slow, 1, "枯泉", "法器充能慢一半")
        };

        private static readonly HashSet<Vow> Now = new HashSet<Vow>();

        /// <summary>这一趟背着的誓约。</summary>
        public static bool On(Vow v) => Now.Contains(v);
        public static int Count => Now.Count;
        public static IEnumerable<Def> Carried { get { foreach (Def d in All) if (Now.Contains(d.Id)) yield return d; } }

        public static int Degree { get { int n = 0; foreach (Def d in Carried) n += d.Weight; return n; } }

        /// <summary>立在祭坛上、下一趟才生效的。</summary>
        private static List<int> Chosen => GameManager.Instance.SaveData.Vows;
        public static bool Sworn(Vow v) => Chosen.Contains((int)v);
        public static int SwornDegree { get { int n = 0; foreach (Def d in All) if (Sworn(d.Id)) n += d.Weight; return n; } }
        public static void Toggle(Vow v) { if (!Chosen.Remove((int)v)) Chosen.Add((int)v); }
        public static void Renounce() => Chosen.Clear();

        public static float Bonus(int degree) => 1f + 0.12f * degree;
        public static float Reward => Bonus(Degree);

        public static void SetOut()
        {
            Carry(Chosen);
        }

        public static void Clear() => Now.Clear();

        /// <summary>接着打上一趟：背的是那一趟出发时的誓约，不是祭坛上现在立着的。</summary>
        public static void Carry(List<int> vows)
        {
            Now.Clear();
            foreach (int v in vows) if (v >= 0 && v < All.Length) Now.Add((Vow)v);
        }

        /// <summary>测试用：直接背上这几条，不写进存档。</summary>
        public static void Try(params Vow[] vs) { Now.Clear(); foreach (Vow v in vs) Now.Add(v); }

        public static int Best(int hero) { List<int> b = GameManager.Instance.SaveData.BestVows; return hero >= 0 && hero < b.Count ? b[hero] : -1; }

        /// <summary>凯旋：记下这位主角赢过的最高度数。</summary>
        public static void Triumph(int hero)
        {
            List<int> b = GameManager.Instance.SaveData.BestVows;
            while (b.Count <= hero) b.Add(-1);
            b[hero] = Mathf.Max(b[hero], Degree);
        }

        public static Sprite Seal(Vow v, bool on) => Resources.Load<Sprite>("UI/vow_" + (int)v + (on ? "" : "_off"));
    }
}
