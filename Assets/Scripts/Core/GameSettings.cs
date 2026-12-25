using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>玩家设置。音量和震动分 0–10 档，7 档是默认手感。</summary>
    public static class GameSettings
    {
        public const int Max = 10, Default = 7;
        private static readonly int[] Levels = { -1, -1, -1 };
        private static readonly string[] Keys = { "cos.music", "cos.sfx", "cos.shake" };

        private static int Get(int i)
        {
            if (Levels[i] < 0) Levels[i] = Mathf.Clamp(PlayerPrefs.GetInt(Keys[i], Default), 0, Max);
            return Levels[i];
        }

        private static void Set(int i, int v)
        {
            Levels[i] = Mathf.Clamp(v, 0, Max);
            PlayerPrefs.SetInt(Keys[i], Levels[i]);
        }

        public static int Music { get => Get(0); set => Set(0, value); }
        public static int Sfx { get => Get(1); set => Set(1, value); }
        public static int Shake { get => Get(2); set => Set(2, value); }

        public static float MusicGain => Music / (float)Default;
        public static float SfxGain => Sfx / (float)Default;
        public static float ShakeGain => Shake / (float)Default;

        public static bool Fullscreen
        {
            get => Screen.fullScreen;
            set
            {
                if (value) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
                else Screen.SetResolution(Display.main.systemWidth * 3 / 4, Display.main.systemHeight * 3 / 4, FullScreenMode.Windowed);
            }
        }
    }
}
