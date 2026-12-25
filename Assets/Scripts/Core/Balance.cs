using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 战斗节奏的数值都在这里。目标：普通房间 15–25 秒，精英房 30 秒，双王 60–80 秒，一趟 30 分钟左右。
    /// 参照：实际输出大约是枪械面板的 3 倍（圣物、射速、额外弹丸、连锁会互相叠加），真人命中率按四成算。
    /// </summary>
    public static class Balance
    {
        /// <summary>怪物血量倍率。图鉴数值已经带一份随层成长，这里补足到跟得上玩家的成长。</summary>
        public static float MobHp(ChamberId ch) => 2.3f * (1f + (int)ch * 0.12f);

        /// <summary>首领血量倍率，depth 是楼层序号 0–9。后几层靠招式变难，不靠把血堆厚。</summary>
        public static float BossHp(int depth) => (depth == 0 ? 4.6f : 7.8f * (0.74f + depth * 0.36f)) * (Vows.On(Vow.King) ? 1.35f : 1f);

        /// <summary>圣物、炉印、共鸣、熵咒的加成全是相乘的，后期会滚到四五倍；超过 1.8 倍的部分打对折再少一点，免得最后几层没人站得住。</summary>
        public static float Soften(float mult) => mult <= 1.8f ? mult : 1.8f + (mult - 1.8f) * 0.45f;

        /// <summary>盾兵的盾能替它挡下自己血量的几成，挡满就碎。</summary>
        public const float ShieldShare = 0.45f;

        /// <summary>每波怪物数量。</summary>
        public static int WaveSize(ChamberId ch) => Mathf.Clamp(4 + (int)ch / 2 + Random.Range(0, 3), 4, 9) + Difficulty.ExtraFoes + (Vows.On(Vow.Crowd) ? 2 : 0);

        public static int Waves(bool elite)
        {
            if (elite) return 3;
            float r = Random.value;
            return r < 0.20f ? 1 : (r < 0.75f ? 2 : 3);
        }

        /// <summary>清房后掉红心的机会：伤得越重、越久没捡到，机会越大。</summary>
        public static float HeartChance(int hp, int max, int dry) => hp >= max || Vows.On(Vow.Famine) ? 0f : Difficulty.Hearts * Mathf.Clamp01(0.10f + (1f - hp / (float)Mathf.Max(1, max)) * 0.45f + dry * 0.14f);

        /// <summary>子弹、小怪和地牢里的主角画多大，1 是最早那一版。判定跟着一起缩。首领不缩。</summary>
        public const float ShotSize = 0.78f, FoeShotSize = 0.80f, MobSize = 0.86f, HeroSize = 0.86f;

        /// <summary>备弹倍率：怪更结实，弹药跟着多带。</summary>
        public static float Ammo => 2f * Difficulty.Ammo * (Vows.On(Vow.Hollow) ? 0.5f : 1f);
    }
}
