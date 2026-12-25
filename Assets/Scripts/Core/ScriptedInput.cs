using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>脚本操控：演示和自动测试时代替键盘鼠标，平时关闭。</summary>
    public static class ScriptedInput
    {
        public static bool On;
        /// <summary>自动检查用：跳过标题画面，直接进选角。</summary>
        public static bool SkipTitle;
        public static Vector2 Move;
        public static Vector2 Aim = Vector2.right;
        public static bool Fire, Dash, Reload;

        public static bool Take(ref bool pressed)
        {
            bool p = pressed;
            pressed = false;
            return p;
        }
    }
}
