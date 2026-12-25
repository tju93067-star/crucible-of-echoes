using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 全自动运行时启动引导器：在Unity中打开任意场景直接点击Play，即刻自动装配全部核心管理器与2D相机！
    /// </summary>
    public class GameBootstrapper : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapOnPlay()
        {
            EnsureCoreSystems();
        }

        private void Awake()
        {
            EnsureCoreSystems();
        }

        public static void EnsureCoreSystems()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            if (cam.GetComponent<CameraRig2D>() == null)
                cam.gameObject.AddComponent<CameraRig2D>();

            if (AtmosphereController.Instance == null)
                new GameObject("AtmosphereController").AddComponent<AtmosphereController>();

            if (FindAnyObjectByType<MusicDirector>() == null)
                DontDestroyOnLoad(new GameObject("MusicDirector", typeof(MusicDirector)));

            if (ProceduralAudioManager.Instance == null)
                new GameObject("ProceduralAudioManager").AddComponent<ProceduralAudioManager>();

            if (VfxManager.Instance == null)
                new GameObject("VfxManager").AddComponent<VfxManager>();

            if (ProjectileManager.Instance == null)
                new GameObject("ProjectileManager").AddComponent<ProjectileManager>();

            if (DungeonGenerator.Instance == null)
                new GameObject("DungeonGenerator").AddComponent<DungeonGenerator>();

            if (SanctuaryHubController.Instance == null)
                new GameObject("SanctuaryHubController").AddComponent<SanctuaryHubController>();

            if (GameHUD.Instance == null)
                new GameObject("GameHUD").AddComponent<GameHUD>();

            if (GameManager.Instance == null)
                new GameObject("GameManager").AddComponent<GameManager>();
        }
    }
}
