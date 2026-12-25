using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>顿帧、慢动作与帧率设置。顿帧有配额：连射武器不会把游戏拖成慢放。</summary>
    public class GameFeel : MonoBehaviour
    {
        private static GameFeel _instance;
        private static Material _solid;

        private const float StopScale = 0.03f;
        private const float BudgetMax = 0.16f;
        private const float BudgetPerSecond = 0.22f;

        private float _stop, _budget = BudgetMax;
        private float _slow, _slowScale = 1f;

        /// <summary>不受顿帧影响的帧间隔；逐帧录像时跟随录像步长。</summary>
        public static float RealDt => Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        public static bool Frozen => _instance != null && _instance._stop > 0f;

        /// <summary>单色材质：把精灵涂成纯白或残影色。</summary>
        public static Material Solid
        {
            get
            {
                if (_solid == null) _solid = new Material(Resources.Load<Shader>("Shaders/SolidSprite2D"));
                return _solid;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            QualitySettings.vSyncCount = 1;      // 跟随屏幕刷新率，避免画面撕裂
            Application.targetFrameRate = 120;   // 关闭垂直同步时的上限
            var go = new GameObject("GameFeel");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GameFeel>();
        }

        /// <summary>普通命中用；受配额限制。</summary>
        public static void HitStop(float seconds)
        {
            if (_instance == null) return;
            float grant = Mathf.Min(seconds, _instance._budget);
            if (grant < 0.012f) return;
            _instance._budget -= grant;
            _instance._stop = Mathf.Max(_instance._stop, grant);
        }

        /// <summary>击破首领、玩家受伤这类少见的大事件；不占配额。</summary>
        public static void HeavyStop(float stop, float slowScale = 1f, float slowSeconds = 0f)
        {
            if (_instance == null) return;
            _instance._stop = Mathf.Max(_instance._stop, stop);
            if (slowSeconds <= 0f) return;
            _instance._slowScale = slowScale;
            _instance._slow = slowSeconds;
        }

        private void Update()
        {
            if (PauseMenu.IsOpen) { Time.timeScale = 0f; return; }
            float dt = Mathf.Min(RealDt, 0.05f);
            _budget = Mathf.Min(BudgetMax, _budget + BudgetPerSecond * dt);
            if (_stop > 0f)
            {
                _stop -= dt;
                Time.timeScale = _stop > 0f ? StopScale : 1f;
                return;
            }
            if (_slow > 0f)
            {
                _slow -= dt;
                Time.timeScale = _slow > 0f ? Mathf.Lerp(1f, _slowScale, Mathf.Clamp01(_slow / 0.25f)) : 1f;
                return;
            }
            if (Time.timeScale != 1f) Time.timeScale = 1f;
        }

        private void OnDestroy() => Time.timeScale = 1f;
    }

    /// <summary>与帧率无关的平滑与弹簧。</summary>
    public struct Spring
    {
        public float X, V;

        public float Step(float target, float stiffness, float damping, float dt)
        {
            // 大步长拆成小步，低帧率时弹簧也不会发散
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 8);
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                V += ((target - X) * stiffness - V * damping) * h;
                X += V * h;
            }
            return X;
        }

        public static float Damp(float a, float b, float rate, float dt) => Mathf.Lerp(b, a, Mathf.Exp(-rate * dt));
        public static Vector2 Damp(Vector2 a, Vector2 b, float rate, float dt) => Vector2.Lerp(b, a, Mathf.Exp(-rate * dt));
        public static Vector3 Damp(Vector3 a, Vector3 b, float rate, float dt) => Vector3.Lerp(b, a, Mathf.Exp(-rate * dt));
    }
}
