#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CrucibleOfEchoes.Editor
{
    /// <summary>
    /// 打包成能双击运行的游戏：Mac 通用版（Intel 和 Apple 芯片都能跑）和 Windows 64 位版。
    /// 成品放在工程目录的 Builds 文件夹里，不进版本库。
    /// </summary>
    public static class BuildGame
    {
        private const string AppId = "com.myriadforgestudios.crucibleofechoes";

        [MenuItem("万象熔炉 (Crucible)/4. 打包 Mac 版")]
        public static void Mac()
        {
            // Intel 和 Apple 芯片打在同一个包里
            EditorUserBuildSettings.SetPlatformSettings("OSXUniversal", "Architecture", "x64ARM64");
            Make(BuildTarget.StandaloneOSX, "Assets/Icon/icon_mac.png", "Builds/Mac/万象熔炉.app");
        }

        [MenuItem("万象熔炉 (Crucible)/5. 打包 Windows 版")]
        public static void Windows() => Make(BuildTarget.StandaloneWindows64, "Assets/Icon/icon_win.png", "Builds/Windows/CrucibleOfEchoes/CrucibleOfEchoes.exe");

        private static void Make(BuildTarget target, string icon, string path)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                throw new Exception($"这台电脑的 Unity 没装 {target} 的打包模块，请在 Unity Hub 里给 {Application.unityVersion} 添加。");

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(icon);
            int n = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any).Length;
            var set = new Texture2D[n];
            for (int i = 0; i < n; i++) set[i] = tex;
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, set, IconKind.Any);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, AppId);
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;

            string dir = Path.GetDirectoryName(path);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            BuildReport r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                locationPathName = path,
                options = BuildOptions.CompressWithLz4HC
            });
            Debug.Log($"[打包] {target} {r.summary.result} 错误 {r.summary.totalErrors} 大小 {r.summary.totalSize / 1048576} MB 用时 {r.summary.totalTime.TotalSeconds:0} 秒 -> {path}");
            if (r.summary.result != BuildResult.Succeeded) throw new Exception("打包失败：" + r.summary.result);
            Tidy(dir, target == BuildTarget.StandaloneOSX ? path : null);
        }

        /// <summary>编译器会把这台电脑的文件夹路径写进成品。发给别人之前换成等长的占位，再删掉只给开发者用的调试文件夹。</summary>
        private static void Tidy(string dir, string app)
        {
            foreach (string d in Directory.GetDirectories(dir, "*_ButDontShipItWithYourGame")) Directory.Delete(d, true);
            byte[] home = System.Text.Encoding.UTF8.GetBytes(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            int files = 0;
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                byte[] all = File.ReadAllBytes(f);
                bool hit = false;
                for (int i = Array.IndexOf(all, home[0]); i >= 0 && i <= all.Length - home.Length; i = Array.IndexOf(all, home[0], i + 1))
                {
                    int k = 1;
                    while (k < home.Length && all[i + k] == home[k]) k++;
                    if (k < home.Length) continue;
                    for (k = 1; k < home.Length; k++) all[i + k] = (byte)'x';
                    hit = true;
                }
                if (!hit) continue;
                File.WriteAllBytes(f, all);
                files++;
            }
            Debug.Log($"[打包] 抹掉了 {files} 个文件里的本机路径");
            if (app == null) return;

            // 内容改过，要重新签一次名，不然系统会说“已损坏”
            var sign = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/codesign", $"--force --deep --sign - \"{app}\"") { UseShellExecute = false });
            sign.WaitForExit();
            if (sign.ExitCode != 0) throw new Exception("重新签名失败");
        }
    }
}
#endif
