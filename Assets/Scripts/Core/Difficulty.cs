using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 难度分三档，随时能在设置里换。
    /// 轻松就是 1.0 版的数值；标准把主角的伤害降到三分之一；噩梦在标准之上，敌人更快、更多、更耐打。
    /// </summary>
    public static class Difficulty
    {
        public const int Easy = 0, Normal = 1, Hard = 2;
        public static readonly string[] Names = { "轻松", "标准", "噩梦" };
        private const string Key = "cos.difficulty";
        private static int _level = -1;

        /// <summary>玩家有没有自己选过。</summary>
        public static bool Chosen => PlayerPrefs.HasKey(Key);

        public static int Level
        {
            get
            {
                if (_level < 0) _level = Mathf.Clamp(PlayerPrefs.GetInt(Key, Normal), Easy, Hard);
                return _level;
            }
            set
            {
                _level = Mathf.Clamp(value, Easy, Hard);
                PlayerPrefs.SetInt(Key, _level);
            }
        }

        /// <summary>测试用：只改这一次运行，不写进玩家的设置。</summary>
        public static void Try(int level) => _level = level;

        /// <summary>主角造成的伤害。</summary>
        public static float Damage => Level == Easy ? 1f : Level == Normal ? 1f / 3f : 0.27f;

        /// <summary>仗打得更久，备弹跟着多带一些，但仍然要省着用。</summary>
        public static float Ammo => Level == Easy ? 1f : Level == Normal ? 1.7f : 1.9f;

        /// <summary>清房掉红心的机会。</summary>
        public static float Hearts => Level == Easy ? 1f : Level == Normal ? 0.85f : 0.45f;

        /// <summary>敌人出招和子弹的快慢。</summary>
        public static float FoeSpeed => Level == Hard ? 1.2f : 1f;

        /// <summary>每波多来几只。</summary>
        public static int ExtraFoes => Level == Hard ? 2 : 0;

        /// <summary>带回圣所的星烬。</summary>
        public static float Reward => Level == Easy ? 1f : Level == Normal ? 1.25f : 1.75f;
    }
}
