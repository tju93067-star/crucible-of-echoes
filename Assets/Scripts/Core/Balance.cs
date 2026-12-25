using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 战斗节奏的数值都在这里。目标：普通房间 15–25 秒，精英房 30 秒，首领 60–80 秒，一趟 60 分钟左右。
    /// 参照：实际输出大约是枪械面板的 3 倍（圣物、射速、额外弹丸、连锁会互相叠加），真人命中率按四成算。
    /// </summary>
    public static class Balance
    {
        /// <summary>怪物血量倍率。图鉴数值已经带一份随层成长，这里补足到跟得上玩家的成长。</summary>
        public static float MobHp(ChamberId ch) => 2.3f * (1f + (int)ch * 0.12f);

        /// <summary>首领血量倍率，depth 是楼层序号 0–9。后几层靠招式变难，不靠把血堆厚。</summary>
        public static float BossHp(int depth) => (depth == 0 ? 5.0f : 7.8f * (0.74f + depth * 0.36f)) * (Vows.On(Vow.King) ? 1.35f : 1f);

        /// <summary>圣物、炉印、共鸣、熵咒的加成全是相乘的，后期会滚到四五倍；超过 1.8 倍的部分打对折再少一点，免得最后几层没人站得住。</summary>
        public static float Soften(float mult) => mult <= 1.8f ? mult : 1.8f + (mult - 1.8f) * 0.45f;

        /// <summary>盾兵的盾能替它挡下自己血量的几成，挡满就碎。</summary>
        public const float ShieldShare = 0.45f;

        /// <summary>每波怪物数量。</summary>
        public static int WaveSize(ChamberId ch) => Mathf.Clamp(4 + (int)ch / 2 + Random.Range(0, 3), 4, 9) + Difficulty.ExtraFoes + (Vows.On(Vow.Crowd) ? 2 : 0);

        /// <summary>一间打几波。1.5 起每层房间是原来的三倍，单间就打得短一些。</summary>
        public static int Waves(bool elite, ChamberId ch)
        {
            if (elite) return (int)ch >= 6 ? 3 : 2;
            float r = Random.value;
            return r < 0.46f ? 1 : (r < 0.90f ? 2 : 3);
        }

        // ---- 掉落。房间多了三倍，单间给的压低，整层加起来也比 1.4 少。
        /// <summary>普通房清完掉一件补给的机会；清誉高的多一点。</summary>
        public static float SupplyChance(int cool) => Mathf.Clamp(0.09f + cool * 0.015f, 0.05f, 0.26f);

        /// <summary>一只怪掉几枚铸币。精英一定掉，普通的五只里大约一只。越深怪越多、精英越多，单只就给得少一点。前几层攒下来一百出头，够在商店里挑两三样，买不下全部。</summary>
        public static int MobCoins(bool elite, bool mini, ChamberId ch) => elite ? Random.Range(2, 4) - ((int)ch >= 5 ? 1 : 0) : mini ? 0 : Random.value < 0.22f - (int)ch * 0.01f ? 1 : 0;

        /// <summary>商店和炉台越往下越贵，跟着收入走。</summary>
        public static float Price(ChamberId ch) => 1f + (int)ch * 0.10f;

        /// <summary>罐子里有铸币的机会；一间没挨打的奖励。</summary>
        public const float UrnCoin = 0.09f;
        public const int CleanCoins = 1;

        /// <summary>一个弹药箱补几成备弹。</summary>
        public const float BoxShare = 0.35f;

        /// <summary>清房后掉红心的机会：伤得越重、越久没捡到，机会越大。</summary>
        public static float HeartChance(int hp, int max, int dry) => hp >= max || Vows.On(Vow.Famine) ? 0f : Difficulty.Hearts * Mathf.Clamp01(0.03f + (1f - hp / (float)Mathf.Max(1, max)) * 0.26f + dry * 0.045f);

        /// <summary>子弹、小怪和地牢里的主角画多大，1 是最早那一版。判定跟着一起缩。首领不缩。</summary>
        public const float ShotSize = 0.78f, FoeShotSize = 0.80f, MobSize = 0.86f, HeroSize = 0.86f;

        /// <summary>备弹倍率。1.5 从 2 降到 1.15：子弹得省着打，换着枪打。</summary>
        public static float Ammo => 1.15f * Difficulty.Ammo * (Vows.On(Vow.Hollow) ? 0.5f : 1f);
    }
}
